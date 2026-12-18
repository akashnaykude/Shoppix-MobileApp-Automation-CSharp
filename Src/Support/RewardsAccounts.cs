using System.Text.Json;
using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>The kinds of account the Rewards scenarios use.</summary>
public enum RewardsAccountKind
{
    /// <summary>Confirmed email, completed profile and plenty of tokens: it can redeem.</summary>
    Rewards,

    /// <summary>Confirmed email, profile never completed, no scratchcards or vouchers, 3,200-11,500 tokens.</summary>
    Empty,

    /// <summary>
    /// An account whose email is never confirmed (a Gmail alias whose confirmation email nobody opens), registered once per
    /// run target by the test and kept in the state file; registered again when it cannot log in or got confirmed.
    /// </summary>
    Unconfirmed,

    /// <summary>
    /// Tokens history (read only): confirmed, profile completed, credited and redeemed entries but a short list. Its own
    /// entry "History" in the state file; the rewards account when there is none. iOS BrowserStack uses akashtesting@test.com
    /// (24 entries, 18/12/2026): the rewards account's 84 entries took ~9 of its 32 minutes to read.
    /// </summary>
    History,
}

/// <summary>
/// Rewards test accounts of the run target (artifacts/state/rewards_accounts.&lt;RUN_PROFILE&gt;.json, gitignored):
/// {"Rewards": {"Email": "...", "Password": "..."}, "Empty": {...}, "Unconfirmed": {...}, "History": {...}}. One set per target so Android
/// and iOS runs can scratch cards and redeem at the same time. The test writes the Unconfirmed entry itself.
/// </summary>
public static class RewardsAccounts
{
    private sealed record Entry(string Email, string Password);

    private sealed record FileContent(Entry? Rewards, Entry? Empty, Entry? Unconfirmed, Entry? History = null);

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };

    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    public static string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"rewards_accounts.{Profile}.json");

    private static FileContent? Read() => File.Exists(FilePath)
        ? JsonSerializer.Deserialize<FileContent>(File.ReadAllText(FilePath).TrimStart('\uFEFF'), Options)
        : null;

    /// <summary>The account of <paramref name="kind"/>; for Unconfirmed empty strings when none is stored yet.</summary>
    public static (string Email, string Password) Load(RewardsAccountKind kind)
    {
        if (kind == RewardsAccountKind.Unconfirmed)
        {
            return Read()?.Unconfirmed is { Email.Length: > 0, Password.Length: > 0 } stored ? (stored.Email, stored.Password) : ("", "");
        }

        Assert.That(File.Exists(FilePath), Is.True,
            $"Rewards test accounts missing: create {FilePath} with {{\"Rewards\": {{\"Email\": \"...\", \"Password\": \"...\"}}, \"Empty\": {{...}}}}");
        var content = Read();
        var entry = kind switch
        {
            RewardsAccountKind.Empty => content?.Empty,
            RewardsAccountKind.History when content?.History is { Email.Length: > 0, Password.Length: > 0 } history => history,
            _ => content?.Rewards,
        };
        Assert.That(entry is { Email.Length: > 0, Password.Length: > 0 }, Is.True, $"{FilePath} has no {kind} Email / Password");
        return (entry!.Email, entry.Password);
    }

    /// <summary>Stores the unconfirmed-email account (null forgets it, so the next run registers a new one).</summary>
    public static void SaveUnconfirmed(string? email, string? password)
    {
        var content = Read() ?? new FileContent(null, null, null);
        content = content with { Unconfirmed = email is null ? null : new Entry(email, password!) };
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(content, Options));
    }
}
