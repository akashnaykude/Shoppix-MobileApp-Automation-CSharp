using System.Text.Json;
using NUnit.Framework;
using Shoppix.MobileApp.Automation.ManageShoppix;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// The Notifications test account of the run target (artifacts/state/notifications_account.&lt;RUN_PROFILE&gt;.json,
/// gitignored): {"Email": "...", "Password": "...", "AppUserId": "..."}. Scenarios send it notifications through Manage
/// Shoppix by its app user id, so no Profile DB lookup is needed (the DB firewall only allows known IPs). A missing
/// AppUserId is looked up once by email and saved. One account per target so Android and iOS runs do not read each
/// other's notifications. The empty account (notifications_empty_account.&lt;RUN_PROFILE&gt;.json) never gets a
/// notification: it shows the empty list. A cards account (notifications_cards_account.&lt;RUN_PROFILE&gt;.json) replaces
/// the Rewards account in the card buttons scenario when the Rewards account of a target has no cards.
/// </summary>
public static class NotificationsAccount
{
    public sealed record Entry(string Email, string Password, string? AppUserId);

    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    public static string FilePath(bool empty = false, bool cards = false) =>
        Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state",
            $"notifications{(empty ? "_empty" : cards ? "_cards" : "")}_account.{Profile}.json");

    public static bool Exists(bool empty = false, bool cards = false) => File.Exists(FilePath(empty, cards));

    public static Entry Load(bool empty = false, bool cards = false)
    {
        var path = FilePath(empty, cards);
        Assert.That(File.Exists(path), Is.True,
            $"Notifications test account missing: create {path} with {{\"Email\": \"...\", \"Password\": \"...\", \"AppUserId\": \"...\"}}");
        var entry = JsonSerializer.Deserialize<Entry>(File.ReadAllText(path).TrimStart('\uFEFF'),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.That(entry is { Email.Length: > 0, Password.Length: > 0 }, Is.True, $"{path} has no Email / Password");
        if (!empty && !cards && entry!.AppUserId is not { Length: > 0 })
        {
            entry = entry with { AppUserId = AppUserLookup.AppUserIdAsync(entry.Email).GetAwaiter().GetResult() };
            Save(entry);
        }

        return entry;
    }

    public static void Save(Entry entry, bool empty = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath(empty))!);
        File.WriteAllText(FilePath(empty), JsonSerializer.Serialize(entry, new JsonSerializerOptions { WriteIndented = true }));
    }
}
