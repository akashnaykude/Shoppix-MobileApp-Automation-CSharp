using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Interactions;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// The My Profile update reminder popup on Home ("Have you updated your profile", stage-shoppix-d-db dbo.UserTriggers;
/// Docs/Demographics/user_trigger_discovery.md). Shown at an app start ~1 s after Home and on a pull-to-refresh of Home
/// when the account's reminder is on and was last dismissed 48+ hours ago (or never); not on a resume. Modal: phone back
/// and a tap outside keep it. "Remind me later" is offered until it was used 5 times.
/// </summary>
public abstract class UpdateReminderPopup : BasePage
{
    public const string Title = "Have you updated your profile";
    public const string LetsCheck = "Let\u2019s check!";
    public const string RemindLater = "Remind me later";

    public static string Text(int tokens) =>
        $"Take a quick moment to make sure your profile is up-to-date and get {tokens} bonus tokens as a thank you!";

    /// <summary>What the popup shows (one page read): texts, button labels in order and whether its picture is shown (null: not in the tree).</summary>
    public sealed record Shown(string Title, string Text, IReadOnlyList<string> Buttons, bool? HasPicture);

    protected UpdateReminderPopup(AppiumDriver driver) : base(driver)
    {
    }

    /// <summary>The popup as shown now; null when it is not shown.</summary>
    public Shown? Read() => ReadFrom(PageSource());

    /// <summary>The popup in a page source already read; null when it is not shown.</summary>
    public abstract Shown? ReadFrom(string source);

    /// <summary>One read: whether Home itself is shown (not covered by a section screen) and the popup, if shown.</summary>
    public (bool Home, Shown? Popup) HomeState()
    {
        var source = PageSource();
        return (IsHomeShown(source), ReadFrom(source));
    }

    protected abstract bool IsHomeShown(string source);

    protected abstract void TapButton(string label);

    public Shown? WaitShown(double timeout)
    {
        Shown? shown = null;
        WaitForCondition(() => (shown = Read()) is not null, timeout);
        return shown;
    }

    /// <summary>True when the popup does not show for <paramref name="seconds"/> (called once Home is shown).</summary>
    public bool StaysAway(double seconds) => !WaitForCondition(() => Read() is not null, seconds);

    /// <summary>Taps a popup button and waits until the popup is gone (true) .</summary>
    public bool Tap(string label)
    {
        TapButton(label);
        return WaitForCondition(() => Read() is null, 5);
    }

    /// <summary>Taps the dimmed Home above the popup.</summary>
    public void TapOutside()
    {
        var (x, y, width, height) = WindowRect(Driver);
        TapXy(x + width / 2, y + height * 15 / 100);
    }

    /// <summary>
    /// Pull-to-refresh of Home (top of the list): the popup also shows on it (user, 29/12/2026; probe r01-r03: ~2 s after
    /// the drag, ~3 s in total instead of ~7.5 s for an app start).
    /// </summary>
    public void RefreshHome()
    {
        var (x, y, width, height) = WindowRect(Driver);
        var finger = new PointerInputDevice(PointerKind.Touch, "finger");
        var pull = new ActionSequence(finger, 0);
        pull.AddAction(finger.CreatePointerMove(CoordinateOrigin.Viewport, x + width / 2, y + height * 19 / 100, TimeSpan.Zero));
        pull.AddAction(finger.CreatePointerDown(MouseButton.Left));
        pull.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(100)));
        pull.AddAction(finger.CreatePointerMove(CoordinateOrigin.Viewport, x + width / 2, y + height * 72 / 100, TimeSpan.FromMilliseconds(600)));
        pull.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(200)));
        pull.AddAction(finger.CreatePointerUp(MouseButton.Left));
        Driver.PerformActions(new List<ActionSequence> { pull });
    }

    /// <summary>Android phone back; false on iOS (no back button).</summary>
    public bool TapPhoneBack() => TestHost.Platform == MobilePlatform.Android && SafeBack();

    /// <summary>
    /// After an app start: waits until Home or the popup on it shows (one read a loop). Without the idle wait a read during
    /// the start can still show the launcher, which the generic "return to Home" treats as "outside the app" (run ut_and3).
    /// </summary>
    public bool WaitForHomeOrPopup(double timeout) => WaitForCondition(() => IsHomeOrPopup(PageSource()), timeout);

    protected abstract bool IsHomeOrPopup(string source);

    /// <summary>
    /// Android: page reads without UiAutomator2's wait for an idle app (default up to 10 s; a Home read after an app start
    /// took 3.4 s, run ut_and2). The update reminder steps wait for their own conditions; false puts the default back.
    /// </summary>
    public void FastReads(bool on)
    {
        if (Driver is not OpenQA.Selenium.Appium.Android.AndroidDriver android)
        {
            return;
        }

        try
        {
            android.SetSetting("waitForIdleTimeout", on ? 0 : 10000);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"waitForIdleTimeout not set: {ex.Message.Split('\n')[0]}");
        }
    }
}
