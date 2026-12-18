using System.Text.RegularExpressions;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Stage backend throttling: after many auth calls in a short time the app shows
/// "429 / Rate limit is exceeded. Try again in N seconds." with an OK button.
/// </summary>
public static class RateLimit
{
    public const string Marker = "Rate limit is exceeded";

    private static readonly Regex RetryAfter = new(@"Try again in (\d+) seconds?", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsShown(string text) => text.Contains(Marker, StringComparison.OrdinalIgnoreCase);

    /// <summary>Sleeps for the advertised retry time (+2s, capped at 3 minutes). Call after dismissing the alert.</summary>
    public static void WaitOut(string text)
    {
        var match = RetryAfter.Match(text);
        var seconds = Math.Min(match.Success ? int.Parse(match.Groups[1].Value) : 60, 180) + 2;
        Console.WriteLine($"Backend rate limit (429): waiting {seconds}s before retrying");
        KeepAliveSleep(TimeSpan.FromSeconds(seconds));
    }

    /// <summary>
    /// Sleeps while sending a cheap command every 30s: BrowserStack ends a session after 90s without commands
    /// (run da_ios_bs_run11: a silent 154s wait ended it, "Session not started or terminated").
    /// </summary>
    public static void KeepAliveSleep(TimeSpan duration)
    {
        var end = DateTime.UtcNow + duration;
        while (DateTime.UtcNow < end)
        {
            var chunk = end - DateTime.UtcNow;
            Thread.Sleep(chunk < TimeSpan.FromSeconds(30) ? chunk : TimeSpan.FromSeconds(30));
            Ping();
        }
    }

    /// <summary>
    /// Waits for a long non-Appium task (Manage Shoppix, Tivian) while keeping the Appium session alive: run fr_and_rest
    /// (17/12/2026) lost its session after a 687 s survey assignment (newCommandTimeout 300 s).
    /// </summary>
    public static T KeepAliveWhile<T>(Task<T> task)
    {
        while (!task.Wait(TimeSpan.FromSeconds(30)))
        {
            Ping();
        }

        return task.GetAwaiter().GetResult();
    }

    private static void Ping()
    {
        try
        {
            if (TestHost.Driver is { } driver && !string.IsNullOrEmpty(TestHost.AppPackage))
            {
                driver.GetAppState(TestHost.AppPackage);
            }
        }
        catch
        {
            // keep-alive is best-effort
        }
    }
}
