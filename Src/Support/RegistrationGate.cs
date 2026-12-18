namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Stage registration limit: 3 registration requests per IP every 5 minutes (user, 16/12/2026), kept by
/// <see cref="RequestBudget.Registration"/>. Over it the app shows "Too many requests. Please try again later." (no time
/// given). Every answered request counts, also "Invalid registration" and "already registered"; refused (limited) ones
/// do not.
/// </summary>
public static class RegistrationGate
{
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(60);

    /// <summary>Records a registration request the backend answered (anything but a limit or no answer).</summary>
    public static void NoteAnswered(string result)
    {
        if (result is "throttled" or "rate_limited" or "unknown" or "relaunched" or "referral_not_found")
        {
            return;
        }

        RequestBudget.Registration.Note();
    }

    /// <summary>Waits until the window has room for <paramref name="requests"/> more registration requests.</summary>
    public static void WaitUntilOpen(string what, int requests = 1) => RequestBudget.Registration.WaitForRoom(what, requests);

    /// <summary>
    /// Wait after a "Too many requests" answer: until the recorded window has room, at least <see cref="Retry"/> (requests
    /// from elsewhere on the same IP, e.g. a probe, are not recorded).
    /// </summary>
    public static void WaitAfterThrottled()
    {
        var wait = RequestBudget.Registration.WaitNeeded();
        if (wait < Retry)
        {
            wait = Retry;
        }

        Console.WriteLine($"Registration throttled by the stage backend: retrying in {wait.TotalSeconds:0}s");
        RateLimit.KeepAliveSleep(wait);
    }
}
