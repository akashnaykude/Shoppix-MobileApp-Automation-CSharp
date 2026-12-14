using System.Text;
using System.Text.Json;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>
/// Bulk Load page of Manage Shoppix: Incentives (add tokens) and Notifications. Same calls as the website: get a SAS
/// token, PUT the CSV to the bulk upload blob container as &lt;guid&gt;.csv, then POST the form fields with that file name.
/// </summary>
public sealed class BulkLoadApi
{
    public static readonly string[] AppScreens =
    [
        "active_submission", "faq", "home", "invite_screen", "my_account", "my_vouchers", "receipts_list", "see_vouchers",
        "shoppix_online", "step_tutorials", "surveys_list", "points_list", "tutorials", "video_tutorials",
    ];

    private static readonly HttpClient Blob = new() { Timeout = TimeSpan.FromSeconds(60) };
    private readonly ManageShoppixClient _client;

    public BulkLoadApi(ManageShoppixClient client) => _client = client;

    /// <summary>For tests: tokens for each user (email or app user id). No MFA wait (fails with the command to run).</summary>
    public static Task<IncentiveResult> AddTokensAsync(IEnumerable<string> emailsOrAppIds, long tokens,
        string reason = "Lottery By Akash", string description = "Token Bonus By Akash", Action<string>? log = null) =>
        WithClientAsync(log, async c => await c.BulkLoad.AddTokensAsync(
            (await AppUserLookup.ResolveAsync(emailsOrAppIds, c.Log)).Select(id => (id, tokens)).ToList(), reason, description));

    /// <summary>For tests: one notification per screen for each user (email or app user id); push on by default.</summary>
    public static Task<IReadOnlyList<NotificationResult>> SendNotificationsAsync(IEnumerable<string> emailsOrAppIds,
        string heading, string message, IEnumerable<string>? appScreens = null, bool push = true, Action<string>? log = null) =>
        WithClientAsync(log, async c => await c.BulkLoad.SendNotificationsAsync(
            await AppUserLookup.ResolveAsync(emailsOrAppIds, c.Log), appScreens ?? ["home"], heading, message, push));

    private static async Task<T> WithClientAsync<T>(Action<string>? log, Func<ManageShoppixClient, Task<T>> action)
    {
        var settings = ManageShoppixSettings.FromEnvironment(
            ManageShoppixSettings.FindRepoRoot(AppContext.BaseDirectory), allowMfa: false);
        using var client = new ManageShoppixClient(settings, log ?? (m => Console.WriteLine($"[ManageShoppix] {m}")));
        return await action(client);
    }

    /// <summary>
    /// One notification per screen, at most 4 at a time (each is ~2-3 s, sometimes 15-30 s of server time, so in a row
    /// 14 screens took 99 s). {screen} and {n} in the heading / message are replaced per notification.
    /// </summary>
    public async Task<IReadOnlyList<NotificationResult>> SendNotificationsAsync(IReadOnlyCollection<string> appUserIds,
        IEnumerable<string> appScreens, string heading, string message, bool push = true)
    {
        var screens = appScreens.Distinct().ToList();
        var unknown = screens.Where(s => !AppScreens.Contains(s)).ToList();
        if (unknown.Count > 0)
        {
            throw new ArgumentException($"Unknown app screen(s) {string.Join(", ", unknown)}; use: {string.Join(", ", AppScreens)}.");
        }

        await _client.LoginAsync(force: false); // once, before the parallel calls
        using var gate = new SemaphoreSlim(4);
        var results = await Task.WhenAll(screens.Select(async (screen, i) =>
        {
            await gate.WaitAsync();
            try
            {
                string Fill(string text) => text.Replace("{screen}", screen).Replace("{n}", (i + 1).ToString());
                return await SendNotificationAsync(appUserIds, Fill(heading), Fill(message), screen, push);
            }
            finally
            {
                gate.Release();
            }
        }));
        return results;
    }

    /// <summary>Gives each app user the tokens (Incentives bulk load). The app shows them as reason / description.</summary>
    public async Task<IncentiveResult> AddTokensAsync(IReadOnlyCollection<(string AppUserId, long Tokens)> rows,
        string reason, string description)
    {
        if (rows.Count == 0 || rows.Any(r => r.Tokens <= 0 || !Guid.TryParse(r.AppUserId, out _)))
        {
            throw new ArgumentException("Tokens need GUID app user ids and a token value above 0.");
        }

        Check(reason, "reason", 200);
        Check(description, "description", 400);
        var csv = new StringBuilder("AppUserId,TransactionValue\n");
        foreach (var (id, tokens) in rows)
        {
            csv.Append(id).Append(',').Append(tokens).Append('\n');
        }

        var fileName = await UploadAsync("/admins/me/incentive/sas_token/bulkuploadcontainer", csv.ToString());
        var (ok, text) = await PostAsync("/admins/me/bulk_incentives", new Dictionary<string, string>
        {
            ["transactionReason"] = reason,
            ["transactionDescription"] = description,
            ["fileName"] = fileName,
        });

        // On failed rows the API answers with an error status but the same result body (the website shows it as a result).
        var result = TryRead<IncentiveResult>(text)
                     ?? throw new HttpRequestException($"Bulk incentives failed ({(ok ? "unreadable answer" : "error")}): {text}");
        _client.Log($"Incentives: {result.SuccessfulUserCount} users got tokens, {result.FailedRecordCount} rows failed." +
                    string.Concat(result.Failures?.Select(f => $" [line {f.LineNumber}: {f.ErrorMessage}]") ?? Enumerable.Empty<string>()));
        return result;
    }

    /// <summary>Sends an in-app notification (and an OS push one when <paramref name="push"/>) to the app users.</summary>
    public async Task<NotificationResult> SendNotificationAsync(IReadOnlyCollection<string> appUserIds, string heading,
        string message, string appScreen = "home", bool push = true)
    {
        if (appUserIds.Count == 0 || appUserIds.Any(id => !Guid.TryParse(id, out _)))
        {
            throw new ArgumentException("Notifications need GUID app user ids.");
        }

        Check(heading, "heading", 100);
        Check(message, "message", 400);
        if (!AppScreens.Contains(appScreen))
        {
            throw new ArgumentException($"App screen must be one of: {string.Join(", ", AppScreens)}.");
        }

        var fileName = await UploadAsync("/admins/me/notification/bulkfileupload/sastoken",
            string.Concat(appUserIds.Select(id => id + "\n")));
        var (ok, text) = await PostAsync("/admins/me/bulk_notifications", new Dictionary<string, string>
        {
            ["notificationHeading"] = heading,
            ["notificationMessage"] = message,
            ["linkToAppScreen"] = appScreen,
            ["osLevel"] = push ? "true" : "false",
            ["fileName"] = fileName,
        });

        var result = (ok ? TryRead<NotificationResult>(text) : null)
                     ?? throw new HttpRequestException($"Bulk notifications failed: {text}");
        _client.Log($"Notification \"{heading}\" ({appScreen}{(push ? ", push" : "")}): sent to {result.SuccessfulUserCount} users" +
                    (result.FailedUsers is { Count: > 0 } failed ? $", invalid app user ids: {string.Join(", ", failed)}." : "."));
        return result;
    }

    private async Task<string> UploadAsync(string sasPath, string csv)
    {
        var sas = await _client.SendAsync<SasInfo>(HttpMethod.Get, sasPath);
        var fileName = Guid.NewGuid() + ".csv";
        using var request = new HttpRequestMessage(HttpMethod.Put, $"{sas.ContainerUrl}/{fileName}{sas.SasToken}")
        {
            Content = new StringContent(csv, Encoding.UTF8, "text/csv"),
        };
        request.Headers.Add("x-ms-blob-type", "BlockBlob");
        using var response = await Blob.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Uploading the bulk load file failed: {(int)response.StatusCode} " +
                                           await response.Content.ReadAsStringAsync());
        }

        return fileName;
    }

    private async Task<(bool Ok, string Text)> PostAsync(string path, Dictionary<string, string> body)
    {
        using var response = await _client.SendRawAsync(HttpMethod.Post, path, body);
        return (response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static T? TryRead<T>(string text) where T : class
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) ? null : JsonSerializer.Deserialize<T>(text, ManageShoppixClient.Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void Check(string value, string name, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max)
        {
            throw new ArgumentException($"The {name} is required (max {max} characters).");
        }
    }

    private sealed record SasInfo(string ContainerUrl, string SasToken);
}

public sealed record IncentiveResult(int SuccessfulUserCount, int FailedRecordCount, IReadOnlyList<IncentiveFailure>? Failures);

public sealed record IncentiveFailure(int LineNumber, string? ErrorMessage);

public sealed record NotificationResult(int SuccessfulUserCount, IReadOnlyList<string>? FailedUsers);
