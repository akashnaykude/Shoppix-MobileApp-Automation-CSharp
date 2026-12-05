using System.Globalization;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Stage registration limit, measured on 2026-12-05 (artifacts/runs/probe_throttle*.log, dadl_android_local_run2-4):
/// every answered registration request arms a gate of about 5.5-7 minutes (successes seen after 5:23, 5:55, 6:05 and
/// ~7:00, refusals up to ~6:15). While it is armed, a request that would create
/// an account or registers a deactivated account's email gets "Too many requests"; "already registered" answers for
/// an active account are never limited. Throttled attempts do not re-arm the gate. The time of the last answered
/// request is kept per run profile (artifacts/state) so back-to-back runs wait exactly what is left instead of
/// retrying blindly.
/// </summary>
public static class RegistrationGate
{
    public static readonly TimeSpan Gate = TimeSpan.FromSeconds(390);

    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(30);

    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    private static string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"last_registration_request.{Profile}.txt");

    private static DateTime? _lastAnsweredUtc;

    private static DateTime? LastAnsweredUtc
    {
        get
        {
            if (_lastAnsweredUtc is null && File.Exists(FilePath) &&
                DateTime.TryParse(File.ReadAllText(FilePath).Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var saved))
            {
                _lastAnsweredUtc = saved;
            }

            return _lastAnsweredUtc;
        }
    }

    /// <summary>Records a registration request the backend answered (anything but a limit or no answer).</summary>
    public static void NoteAnswered(string result)
    {
        if (result is "throttled" or "rate_limited" or "unknown" or "relaunched")
        {
            return;
        }

        _lastAnsweredUtc = DateTime.UtcNow;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, _lastAnsweredUtc.Value.ToString("o", CultureInfo.InvariantCulture));
        }
        catch
        {
            // best-effort
        }
    }

    /// <summary>Waits until the gate armed by the last answered request has passed (no wait when it already has).</summary>
    public static void WaitUntilOpen(string what)
    {
        if (LastAnsweredUtc is not { } last)
        {
            return;
        }

        var remaining = last + Gate - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            return;
        }

        Console.WriteLine($"Stage registration limit: last answered registration request {DateTime.UtcNow - last:m\\:ss} ago; " +
                          $"waiting {remaining.TotalSeconds:0}s before {what}");
        RateLimit.KeepAliveSleep(remaining);
    }

    /// <summary>Wait after a "Too many requests" answer before trying again.</summary>
    public static void WaitAfterThrottled()
    {
        Console.WriteLine($"Registration throttled by the stage backend: retrying in {Retry.TotalSeconds:0}s");
        RateLimit.KeepAliveSleep(Retry);
    }
}
