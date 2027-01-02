namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Gives a test account the Weekly challenge / Inbox connection in Statsig with Tools/Statsig/statsig_tool.py (adds only
/// the account's id to the overrides, user 01/01/2027). New accounts get neither by default, so a first-receipt or
/// first-banner check on a new account needs this before the app is opened again.
/// </summary>
public static class StatsigTool
{
    private static string Py => Path.Combine(Hooks.FindProjectRoot(), "Tools", "Statsig", "statsig_tool.py");

    /// <summary>Adds <paramref name="email"/> to <paramref name="gates"/> ("weekly", "inbox" or both); keeps the Appium
    /// session alive meanwhile (the console save takes about a minute). Returns the tool output.</summary>
    public static string Give(string email, string gates = "weekly")
    {
        var run = Task.Run(() => ReceiptFiles.Run("python", $"\"{Py}\" add --email {email} --gate {gates}", 300));
        var (code, output, error) = RateLimit.KeepAliveWhile(run);
        if (code != 0)
        {
            throw new InvalidOperationException($"statsig_tool.py add failed for {email}: {error.Trim()} {output.Trim()}".Trim());
        }

        Console.WriteLine($"Statsig: {email} added to {gates}: {output.Trim()}");
        return output;
    }

    /// <summary>What the stage app gets from Statsig for <paramref name="email"/> (read only, a few seconds), e.g.
    /// "Inbox_Connection=True"; the tool output, or the error when the check could not run.</summary>
    public static string Check(string email)
    {
        var (code, output, error) = ReceiptFiles.Run("python", $"\"{Py}\" check --email {email}", 120);
        return code == 0 ? output.Trim() : $"check failed: {error.Trim()} {output.Trim()}".Trim();
    }
}
