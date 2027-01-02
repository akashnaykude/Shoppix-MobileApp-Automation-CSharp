namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// "Today" as the app sees it. The app shows server dates (Tokens history, vouchers: UK date / UTC on every phone, also
/// the local IST phone - run rr2_L_sanity S03, 01/01/2027 04:50 IST showed 31/12/2026) and the backend checks the 18+ date
/// of birth on the UK date. Between 00:00 and 05:30 IST this differs from this PC's date.
/// </summary>
public static class DeviceClock
{
    private static readonly TimeZoneInfo Uk = FindUk();

    /// <summary>UK local time (GMT / BST).</summary>
    public static DateTime UkNow => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Uk);

    private static TimeZoneInfo FindUk()
    {
        foreach (var id in new[] { "Europe/London", "GMT Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
        }

        return TimeZoneInfo.Utc;
    }
}
