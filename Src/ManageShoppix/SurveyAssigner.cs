using System.Diagnostics;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>
/// Gives app users N surveys at once (survey 5465 by default, or another of the user's own surveys 5495 / 5498):
/// deactivates it in Manage Shoppix, replaces all its Tivian participants with N per app user, then adds / refreshes /
/// launches it. Used by the manage-shoppix tool and by tests
/// (e.g. to get scratchcards). One assignment at a time per machine (file lock), because each run deletes all
/// participants of the previous one.
/// </summary>
public sealed class SurveyAssigner
{
    public const string InAppName = "Shoppix Naykude Dummy Survey";

    private readonly ManageShoppixSettings _settings;
    private readonly ManageShoppixClient _client;

    public SurveyAssigner(ManageShoppixSettings settings, ManageShoppixClient client)
    {
        _settings = settings;
        _client = client;
    }

    /// <summary>
    /// For tests: <paramref name="count"/> surveys for each user (email or app user id). MFA is not waited for; when the
    /// saved login has expired it fails with the command to run by hand.
    /// </summary>
    public static async Task<SurveyAssignment> AssignAsync(IEnumerable<string> emailsOrAppIds, int count,
        Action<string>? log = null)
    {
        var settings = ManageShoppixSettings.FromEnvironment(
            ManageShoppixSettings.FindRepoRoot(AppContext.BaseDirectory), allowMfa: false);
        using var client = new ManageShoppixClient(settings, log ?? (m => Console.WriteLine($"[ManageShoppix] {m}")));
        var users = emailsOrAppIds.ToList();
        return await new SurveyAssigner(settings, client).AssignAsync(
            users.Where(u => u.Contains('@')).ToList(), users.Where(u => !u.Contains('@')).ToList(), count);
    }

    /// <summary>
    /// For tests: <paramref name="count"/> surveys of <paramref name="qb"/> (5465 by default) for each user with the given
    /// values (tokens, survey minutes, Duration = the time each user gets, in-app name). Replaces the previous copy of that
    /// survey like every assignment.
    /// </summary>
    public static async Task<SurveyAssignment> AssignAsync(IEnumerable<string> emailsOrAppIds, int count, SurveyValues values,
        Action<string>? log = null, int qb = TivianParticipants.DefaultProjectId)
    {
        var settings = ManageShoppixSettings.FromEnvironment(
            ManageShoppixSettings.FindRepoRoot(AppContext.BaseDirectory), allowMfa: false);
        using var client = new ManageShoppixClient(settings, log ?? (m => Console.WriteLine($"[ManageShoppix] {m}")));
        var users = emailsOrAppIds.ToList();
        return await new SurveyAssigner(settings, client).AssignAsync(
            users.Where(u => u.Contains('@')).ToList(), users.Where(u => !u.Contains('@')).ToList(), count, values.Tokens,
            values.ExpiryDays, inAppName: values.Name, qb: qb, surveyMinutes: values.Minutes, durationDays: values.DurationDays,
            durationHours: values.DurationHours);
    }

    public async Task<SurveyAssignment> AssignAsync(IReadOnlyCollection<string> emails, IReadOnlyCollection<string> appIds,
        int countPerUser, int tokens = 10, int expiryDays = 3, bool sendPush = true, string? inAppName = null,
        int qb = TivianParticipants.DefaultProjectId, int surveyMinutes = 1, int durationDays = 1, int durationHours = 1,
        int? expiryMinutes = null)
    {
        if (countPerUser is < 1 or > 50 || emails.Count + appIds.Count == 0 || appIds.Any(id => !Guid.TryParse(id, out _)))
        {
            throw new ArgumentException("Survey assignment needs at least one email / GUID app user id and a count of 1-50.");
        }

        if (!TivianParticipants.AllowedProjectIds.Contains(qb))
        {
            throw new ArgumentException($"Survey {qb} is not ours: only {string.Join(", ", TivianParticipants.AllowedProjectIds)} may be used.");
        }

        var total = Stopwatch.StartNew();
        await using var gate = await AcquireLockAsync(qb);

        // Emails become app user ids (Profile DB, read-only) before anything is changed, so an unknown email stops the run.
        var ids = appIds.Select(id => id.ToUpperInvariant()).ToList();
        foreach (var email in emails)
        {
            var id = await AppUserLookup.AppUserIdAsync(email);
            _client.Log($"App user {email} = {id}.");
            ids.Add(id);
        }

        ids = ids.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // Tivian login runs while Manage Shoppix deactivates the survey; Tivian changes start only after both are done. All
        // surveys share one Tivian Chrome profile, which Chrome opens only once: one Tivian browser at a time.
        await using (var browserGate = await AcquireLockFileAsync(
                         Path.ChangeExtension(_settings.SurveyAssignLockPath, null) + "_tivian_browser.lock"))
        await using (var tivian = new TivianParticipants(_settings, _client.Log, qb))
        {
            await Task.WhenAll(tivian.LoginAsync(), _client.Surveys.DeactivateActiveAsync(qb));
            await tivian.ReplaceAllAsync(ids, countPerUser);
        }

        var survey = await _client.Surveys.AssignAsync(new AssignSurveyOptions
        {
            QuestbackSurveyId = qb,
            InAppName = inAppName ?? InAppName,
            Tokens = tokens,
            // Manage Shoppix keeps survey times in UTC (launch / created dates come back in UTC).
            Expiry = expiryMinutes is { } m ? DateTime.UtcNow.AddMinutes(m) : DateTime.UtcNow.AddDays(expiryDays),
            SurveyMinutes = surveyMinutes,
            DurationDays = durationDays,
            DurationHours = durationHours,
            SendPushNotifications = sendPush,
            DeactivateActive = true,
        });

        return new SurveyAssignment(ids, countPerUser, survey, total.Elapsed);
    }

    private Task<FileStream> AcquireLockAsync(int qb) =>
        // One lock per survey: each run replaces all participants of its own survey only.
        AcquireLockFileAsync(qb == TivianParticipants.DefaultProjectId
            ? _settings.SurveyAssignLockPath
            : Path.ChangeExtension(_settings.SurveyAssignLockPath, null) + $"_{qb}.lock");

    private async Task<FileStream> AcquireLockFileAsync(string lockPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(lockPath)!);
        var deadline = DateTime.UtcNow.AddMinutes(5);
        var waiting = false;
        while (true)
        {
            try
            {
                return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite,
                    FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException && DateTime.UtcNow < deadline)
            {
                if (!waiting)
                {
                    _client.Log("Another survey assignment is running on this machine; waiting for it (max 5 min)...");
                    waiting = true;
                }

                await Task.Delay(1000);
            }
        }
    }
}

public sealed record SurveyAssignment(IReadOnlyList<string> AppIds, int CountPerUser, Survey Survey, TimeSpan Elapsed);

/// <summary>Values of a survey copy (Manage Shoppix): Duration = how long each user has it ("N days left" in the app).</summary>
public sealed record SurveyValues(int Tokens = 10, int Minutes = 1, int DurationDays = 1, int DurationHours = 1,
    string? Name = null, int ExpiryDays = 3);
