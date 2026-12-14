using System.Diagnostics;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>
/// Gives app users N surveys at once (survey 5465): deactivates 5465 in Manage Shoppix, replaces all Tivian 5465
/// participants with N per app user, then adds / refreshes / launches 5465. Used by the manage-shoppix tool and by tests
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

    public async Task<SurveyAssignment> AssignAsync(IReadOnlyCollection<string> emails, IReadOnlyCollection<string> appIds,
        int countPerUser, int tokens = 10, int expiryDays = 3, bool sendPush = true, string? inAppName = null)
    {
        if (countPerUser is < 1 or > 50 || emails.Count + appIds.Count == 0 || appIds.Any(id => !Guid.TryParse(id, out _)))
        {
            throw new ArgumentException("Survey assignment needs at least one email / GUID app user id and a count of 1-50.");
        }

        var total = Stopwatch.StartNew();
        await using var gate = await AcquireLockAsync();

        // Emails become app user ids (Profile DB, read-only) before anything is changed, so an unknown email stops the run.
        var ids = appIds.Select(id => id.ToUpperInvariant()).ToList();
        foreach (var email in emails)
        {
            var id = await AppUserLookup.AppUserIdAsync(email);
            _client.Log($"App user {email} = {id}.");
            ids.Add(id);
        }

        ids = ids.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        const int qb = TivianParticipants.AllowedProjectId;

        // Tivian login runs while Manage Shoppix deactivates 5465; Tivian changes start only after both are done.
        await using (var tivian = new TivianParticipants(_settings, _client.Log))
        {
            await Task.WhenAll(tivian.LoginAsync(), _client.Surveys.DeactivateActiveAsync(qb));
            await tivian.ReplaceAllAsync(ids, countPerUser);
        }

        var survey = await _client.Surveys.AssignAsync(new AssignSurveyOptions
        {
            QuestbackSurveyId = qb,
            InAppName = inAppName ?? InAppName,
            Tokens = tokens,
            Expiry = DateTime.Now.AddDays(expiryDays),
            SendPushNotifications = sendPush,
            DeactivateActive = true,
        });

        return new SurveyAssignment(ids, countPerUser, survey, total.Elapsed);
    }

    private async Task<FileStream> AcquireLockAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_settings.SurveyAssignLockPath)!);
        var deadline = DateTime.UtcNow.AddMinutes(5);
        var waiting = false;
        while (true)
        {
            try
            {
                return new FileStream(_settings.SurveyAssignLockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite,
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
