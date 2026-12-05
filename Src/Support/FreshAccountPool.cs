using System.Text.Json;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Keeps the shared fresh account between runs (artifacts/state, gitignored) so a run does not have to register:
/// the stage backend allows about one registration every few minutes ("Too many requests"), which skipped the
/// fresh-account scenarios of back-to-back runs. One account per run profile, so parallel runs on different
/// targets never share an account. Set FRESH_ACCOUNT_DELETE=true to delete the account at the end of the run instead.
/// </summary>
public static class FreshAccountPool
{
    private sealed record Entry(string Email, string Password, DateTime SavedAtUtc);

    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    private static string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"fresh_account.{Profile}.json");

    public static bool DeleteAtEnd =>
        string.Equals(Environment.GetEnvironmentVariable("FRESH_ACCOUNT_DELETE"), "true", StringComparison.OrdinalIgnoreCase);

    public static FreshAccount? Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            var entry = JsonSerializer.Deserialize<Entry>(File.ReadAllText(FilePath));
            return entry is null || string.IsNullOrWhiteSpace(entry.Email) ? null : new FreshAccount(entry.Email, entry.Password);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"WARNING: fresh account pool could not be read ({ex.Message})");
            return null;
        }
    }

    /// <summary>Stores the account's current email and password (called whenever a scenario ends).</summary>
    public static void Save(FreshAccount account)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new Entry(account.Email, account.Password, DateTime.UtcNow)));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"WARNING: fresh account pool could not be written ({ex.Message})");
        }
    }

    public static void Clear()
    {
        try
        {
            File.Delete(FilePath);
        }
        catch
        {
            // best-effort
        }
    }
}
