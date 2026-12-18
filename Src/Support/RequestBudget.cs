using System.Globalization;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Stage per-IP rate limit of one backend endpoint: 3 requests per IP every 5 minutes (user, 16/12/2026; live on
/// registration and waiting list unsubscribe, coming to forgot password, waiting list join and Facebook/Apple sign-up).
/// The times of the requests the backend answered are kept per run profile (artifacts/state; each target runs from its
/// own IP) so a test only waits when the window is really full, also across back-to-back runs. Refused (limited)
/// requests are not recorded.
/// </summary>
public sealed class RequestBudget
{
    public const int Limit = 3;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    // Clock and window edge differences between us and the backend.
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(10);

    public static readonly RequestBudget Registration = new("registration");
    public static readonly RequestBudget ForgotPassword = new("forgot_password");
    public static readonly RequestBudget Waitlist = new("waitlist");
    public static readonly RequestBudget Unsubscribe = new("waitlist_unsubscribe");

    private readonly string _name;
    private List<DateTime>? _requests;

    private RequestBudget(string name) => _name = name;

    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    private string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"requests_{_name}.{Profile}.txt");

    private List<DateTime> Requests
    {
        get
        {
            if (_requests is null)
            {
                _requests = new List<DateTime>();
                if (File.Exists(FilePath))
                {
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        if (DateTime.TryParse(line.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at))
                        {
                            _requests.Add(at);
                        }
                    }
                }
            }

            _requests.RemoveAll(at => DateTime.UtcNow - at > Window + Margin);
            return _requests;
        }
    }

    /// <summary>Requests answered inside the current window.</summary>
    public int Used => Requests.Count;

    /// <summary>Time until one more request is allowed (zero when the window has room).</summary>
    public TimeSpan WaitNeeded(int requests = 1)
    {
        var list = Requests.OrderBy(at => at).ToList();
        var over = list.Count + requests - Limit;
        if (over <= 0)
        {
            return TimeSpan.Zero;
        }

        var remaining = list[Math.Min(over, list.Count) - 1] + Window + Margin - DateTime.UtcNow;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    /// <summary>Waits until <paramref name="requests"/> more requests fit in the window (no wait when they do).</summary>
    public void WaitForRoom(string what, int requests = 1)
    {
        var wait = WaitNeeded(requests);
        if (wait <= TimeSpan.Zero)
        {
            return;
        }

        Console.WriteLine($"Stage {_name} rate limit ({Limit} per {Window.TotalMinutes:0} min): {Used} used; " +
                          $"waiting {wait.TotalSeconds:0}s before {what}");
        RateLimit.KeepAliveSleep(wait);
    }

    /// <summary>Records a request the backend answered.</summary>
    public void Note()
    {
        Requests.Add(DateTime.UtcNow);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllLines(FilePath, Requests.Select(at => at.ToString("o", CultureInfo.InvariantCulture)));
        }
        catch
        {
            // best-effort
        }
    }
}
