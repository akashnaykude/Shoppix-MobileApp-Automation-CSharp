using System.Text.Json;
using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// The Surveys test account of the run target (artifacts/state/surveys_accounts.&lt;RUN_PROFILE&gt;.json, gitignored):
/// {"Surveys": {"Email": "...", "Password": "..."}} (the discovery file's "Fresh" entry is read too). One per RUN_PROFILE.
/// When the file has none, a new account is registered (waiting list + SHOPTEST) and saved.
/// </summary>
public static class SurveysAccounts
{
    private sealed record Entry(string? Email, string? Password);

    private sealed record FileContent(Entry? Surveys, Entry? Fresh);

    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    public static string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"surveys_accounts.{Profile}.json");

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static (string Email, string Password)? TryLoad()
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        var content = JsonSerializer.Deserialize<FileContent>(File.ReadAllText(FilePath).TrimStart('\uFEFF'), Options);
        var entry = content?.Surveys ?? content?.Fresh;
        return entry is { Email.Length: > 0, Password.Length: > 0 } && !entry.Password!.StartsWith("ENV:", StringComparison.Ordinal)
            ? (entry.Email!, entry.Password!)
            : null;
    }

    /// <summary>The surveys account, else a newly registered one (left logged in on Home).</summary>
    public static (string Email, string Password) LoadOrRegister()
    {
        if (TryLoad() is { } saved)
        {
            return saved;
        }

        var account = AccountFlows.RegisterFreshAccount("sv", "Survey*Pass1", a => Save(a.Email, a.Password));
        return (account.Email, account.Password);
    }

    /// <summary>
    /// Another account that only logs in before the surveys account, so the Surveys tutorial shows (it shows after another
    /// account was logged in on the phone, not after a relogin of the same account; probe 28/12/2026): the file's "Old"
    /// entry, its password may be "ENV:&lt;variable&gt;" (.env).
    /// </summary>
    public static (string Email, string Password) LoadOther()
    {
        Assert.That(File.Exists(FilePath), Is.True, $"{FilePath} is missing");
        var other = JsonSerializer.Deserialize<OtherContent>(File.ReadAllText(FilePath).TrimStart('\uFEFF'), Options)?.Old;
        var password = other?.Password is { } p && p.StartsWith("ENV:", StringComparison.Ordinal)
            ? Environment.GetEnvironmentVariable(p[4..])
            : other?.Password;
        Assert.That(other?.Email is { Length: > 0 } && password is { Length: > 0 }, Is.True,
            $"{FilePath} needs an \"Old\" account (Email, Password or ENV:<variable>) for the tutorial check");
        return (other!.Email!, password!);
    }

    private sealed record OtherContent(Entry? Old);

    private static void Save(string email, string password)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new { Surveys = new { Email = email, Password = password } },
            new JsonSerializerOptions { WriteIndented = true }));
        Assert.That(TryLoad(), Is.Not.Null, $"The surveys account could not be saved in {FilePath}");
    }
}
