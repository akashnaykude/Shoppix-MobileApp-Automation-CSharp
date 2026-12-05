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
}
