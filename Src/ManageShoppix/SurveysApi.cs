using System.Diagnostics;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>Survey List of Manage Shoppix: the same API calls the website makes (see the site's survey service).</summary>
public sealed class SurveysApi
{
    public const string UsersListRefreshed = "UsersListRefreshed";
    public const string Launched = "Launched";
    public const string Deactivated = "Deactivated";

    private readonly ManageShoppixClient _client;

    public SurveysApi(ManageShoppixClient client) => _client = client;

    public async Task<IReadOnlyList<Survey>> ListAsync() =>
        await _client.SendAsync<List<Survey>>(HttpMethod.Get,
            "/admins/me/surveys?direction=desc&numberOfItems=1000&offset=0&surveyInAppName=&surveyInternalName=");

    public Task<QuestbackInfo> ValidateAsync(int questbackSurveyId) =>
        _client.SendAsync<QuestbackInfo>(HttpMethod.Get, $"/admins/me/surveys/questback_survey/{questbackSurveyId}");

    public Task<object> CreateAsync(NewSurvey survey) =>
        _client.SendAsync<object>(HttpMethod.Post, "/admins/me/surveys", survey);

    public Task<object> DeactivateAsync(string id) =>
        _client.SendAsync<object>(HttpMethod.Put, $"/admins/me/surveys/{id}/status/deactivated", new { surveyId = id });

    public Task<object> RefreshUsersAsync(string id) =>
        _client.SendAsync<object>(HttpMethod.Put, $"/admins/me/surveys/{id}/users", new { surveyId = id });

    public Task<StatusMessage> LaunchAsync(string id) =>
        _client.SendAsync<StatusMessage>(HttpMethod.Put, $"/admins/me/surveys/{id}/status/launched", new { surveyId = id });

    /// <summary>Deactivates every copy of the survey that is not deactivated yet.</summary>
    public async Task DeactivateActiveAsync(int questbackSurveyId)
    {
        foreach (var active in (await ListAsync())
                     .Where(s => s.QuestbackSurveyId == questbackSurveyId && s.Status != Deactivated))
        {
            await DeactivateAsync(active.Id);
            _client.Log($"Deactivated {questbackSurveyId} ({active.Status}, created {active.DateCreated:yyyy-MM-dd HH:mm}).");
        }
    }

    /// <summary>
    /// The full "assign survey" flow: deactivate the active copy of the survey, add it again, refresh its users, wait
    /// until the user list is ready and launch it. After this the panelists see the survey in the app's Survey tab.
    /// </summary>
    public async Task<Survey> AssignAsync(AssignSurveyOptions options)
    {
        var log = _client.Log;
        var total = Stopwatch.StartNew();
        var qb = options.QuestbackSurveyId;

        foreach (var active in (await ListAsync()).Where(s => s.QuestbackSurveyId == qb && s.Status != Deactivated))
        {
            if (!options.DeactivateActive)
            {
                throw new InvalidOperationException(
                    $"Survey {qb} is already active ({active.Status}, {active.UserCount} users). Deactivate it first.");
            }

            await DeactivateAsync(active.Id);
            log($"Deactivated the active copy of {qb} ({active.Status}, created {active.DateCreated:yyyy-MM-dd HH:mm}).");
        }

        var info = await ValidateAsync(qb);
        if (info.IsError)
        {
            throw new InvalidOperationException($"Survey {qb} validation failed: {info.ErrorMessage}");
        }

        log($"Validated {qb}: \"{info.SurveyTitle}\".");

        var expiry = options.Expiry ?? DateTime.UtcNow.AddDays(3);
        var existingIds = (await ListAsync()).Select(s => s.Id).ToHashSet();
        await CreateAsync(new NewSurvey(
            AllowNotification: true,
            QuestbackSurveyId: qb.ToString(),
            SurveyDurationDays: options.DurationDays.ToString(),
            SurveyDurationHours: options.DurationHours.ToString(),
            SurveyExpiryDateTime: expiry.ToString("yyyy/MM/dd HH:mm"),
            SurveyInAppName: options.InAppName,
            SurveyInternalName: info.SurveyTitle ?? options.InAppName,
            SurveyTime: options.SurveyMinutes.ToString(),
            SurveyUrl: info.SurveyUrl,
            SendPushNotifications: options.SendPushNotifications,
            Token: $"{options.Tokens} tokens"));

        var survey = await WaitForAsync(qb, s => !existingIds.Contains(s.Id), "the new survey to appear",
            TimeSpan.FromSeconds(30));
        log($"Added {qb} (\"{survey.SurveyInAppName}\", {survey.Token}, expiry {survey.SurveyExpiryDateTime:yyyy-MM-dd HH:mm} UTC).");

        await RefreshUsersAsync(survey.Id);
        log("Refresh users started; waiting for the user list...");
        survey = await WaitForAsync(qb, s => s.Id == survey.Id && s.Status == UsersListRefreshed,
            "the user list to refresh", TimeSpan.FromMinutes(10));
        log($"Users refreshed: {survey.UserCount} users.");

        var launch = await LaunchAsync(survey.Id);
        log($"Launch: {launch.Message}");
        survey = await WaitForAsync(qb, s => s.Id == survey.Id && s.Status == Launched, "the launch",
            TimeSpan.FromMinutes(5));
        log($"Done in {total.Elapsed.TotalSeconds:0} s: survey {qb} is {survey.Status} for {survey.UserCount} users.");
        return survey;
    }

    private async Task<Survey> WaitForAsync(int qb, Func<Survey, bool> condition, string what, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        Survey? last = null;
        while (DateTime.UtcNow < deadline)
        {
            var surveys = (await ListAsync()).Where(s => s.QuestbackSurveyId == qb).ToList();
            last = surveys.FirstOrDefault(s => s.Status != Deactivated);
            var match = surveys.FirstOrDefault(condition);
            if (match is not null)
            {
                return match;
            }

            await Task.Delay(TimeSpan.FromSeconds(1));
        }

        throw new TimeoutException($"Timed out after {timeout.TotalSeconds:0} s waiting for {what} of survey {qb} " +
                                   $"(last status: {last?.Status ?? "none"}).");
    }
}

public sealed record Survey(
    string Id,
    int QuestbackSurveyId,
    string? SurveyInAppName,
    string? SurveyInternalName,
    string? Token,
    DateTime? SurveyExpiryDateTime,
    DateTime? SurveyLaunchDate,
    string? SurveyTime,
    string Status,
    bool? AllowNotification,
    DateTime DateCreated,
    int? UserCount,
    int? SurveyDurationDays,
    int? SurveyDurationHours,
    bool? SendPushNotifications);

public sealed record QuestbackInfo(string? SurveyTitle, string? SurveyUrl, string? ErrorMessage, bool IsError);

public sealed record StatusMessage(string? Message);

/// <summary>Body of "Add Survey"; text fields are sent as text, like the website form does.</summary>
public sealed record NewSurvey(
    bool AllowNotification,
    string QuestbackSurveyId,
    string SurveyDurationDays,
    string SurveyDurationHours,
    string SurveyExpiryDateTime,
    string SurveyInAppName,
    string SurveyInternalName,
    string SurveyTime,
    string? SurveyUrl,
    bool SendPushNotifications,
    string Token);

public sealed record AssignSurveyOptions
{
    public int QuestbackSurveyId { get; init; } = 5498;
    public string InAppName { get; init; } = "Survey for automation by AkashNaykude";
    public int Tokens { get; init; } = 10;
    public DateTime? Expiry { get; init; }
    public int DurationDays { get; init; } = 1;
    public int DurationHours { get; init; } = 1;
    public int SurveyMinutes { get; init; } = 1;
    public bool SendPushNotifications { get; init; } = true;
    public bool DeactivateActive { get; init; } = true;
}
