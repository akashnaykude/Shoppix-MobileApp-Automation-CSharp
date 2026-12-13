using System.Text.Json;
using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// The My Profile test account of the run target (artifacts/state/demographics_account.&lt;RUN_PROFILE&gt;.json, gitignored):
/// one account per target so Android and iOS runs can change My Profile answers at the same time. Never the .env account.
/// </summary>
public static class ProfileAccount
{
    private sealed record Entry(string Email, string Password);

    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    public static string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"demographics_account.{Profile}.json");

    /// <summary>
    /// The saved answers of a section that scenarios put back (artifacts/state/demographics_&lt;section&gt;.&lt;RUN_PROFILE&gt;.json):
    /// kept between runs so a run that could not put them back is repaired by the next one.
    /// </summary>
    public static string BaselinePath(string section) =>
        Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"demographics_{section}.{Profile}.json");

    public static T? LoadBaseline<T>(string section) where T : class
    {
        var path = BaselinePath(section);
        return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path).TrimStart('\uFEFF')) : null;
    }

    public static void SaveBaseline<T>(string section, T value) =>
        File.WriteAllText(BaselinePath(section), JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));

    /// <summary>Email and password of the account; fails the scenario when the file is missing or empty.</summary>
    public static (string Email, string Password) Load()
    {
        Assert.That(File.Exists(FilePath), Is.True,
            $"My Profile test account missing: create {FilePath} with {{\"Email\": \"...\", \"Password\": \"...\"}}");
        var json = File.ReadAllText(FilePath).TrimStart('\uFEFF');
        var entry = JsonSerializer.Deserialize<Entry>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.That(entry is not null && entry.Email.Length > 0 && entry.Password.Length > 0, Is.True,
            $"My Profile test account file {FilePath} has no Email / Password");
        return (entry!.Email, entry.Password);
    }
}
