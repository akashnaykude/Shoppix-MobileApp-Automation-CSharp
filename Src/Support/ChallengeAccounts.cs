using System.Text.Json;
using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// The Home / Weekly challenge test account of the run target: an old account with Weekly challenge switched on (Statsig),
/// one per RUN_PROFILE so the targets can run in parallel (artifacts/state/challenge_accounts.&lt;RUN_PROFILE&gt;.json,
/// gitignored): {"Challenge": {"Email": "...", "Password": "..."}}.
/// </summary>
public static class ChallengeAccounts
{
    private sealed record Entry(string Email, string Password);

    private sealed record FileContent(Entry? Challenge);

    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    public static string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"challenge_accounts.{Profile}.json");

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static (string Email, string Password) Load()
    {
        Assert.That(File.Exists(FilePath), Is.True,
            $"Weekly challenge test account missing: create {FilePath} with {{\"Challenge\": {{\"Email\": \"...\", \"Password\": \"...\"}}}}");
        var entry = JsonSerializer.Deserialize<FileContent>(File.ReadAllText(FilePath).TrimStart('\uFEFF'), Options)?.Challenge;
        Assert.That(entry is { Email.Length: > 0, Password.Length: > 0 }, Is.True, $"{FilePath} has no Challenge Email / Password");
        return (entry!.Email, entry.Password);
    }
}
