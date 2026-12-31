using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS Settings screen. The visible option list is not exposed in the XCUITest tree (only a hidden
/// legacy table is), so options are opened by tapping their fixed positions, measured on a
/// 402x874 pt screen and scaled to the current window (artifacts/discovery/ios/03_settings.*).
/// </summary>
public sealed class SettingsPageIos : SettingsPage
{
    private static readonly Dictionary<SettingsOption, int> OptionY = new()
    {
        [SettingsOption.ChangeEmail] = 185,
        [SettingsOption.ChangePassword] = 248,
        [SettingsOption.Facebook] = 311,
        [SettingsOption.Apple] = 374,
        [SettingsOption.Deactivate] = 437,
        [SettingsOption.Delete] = 497,
    };

    private static readonly By AnyInputField = new ByIosNSPredicate(
        "type IN {'XCUIElementTypeSecureTextField', 'XCUIElementTypeTextField'}");

    public SettingsPageIos(AppiumDriver driver) : base(driver)
    {
    }

    // The hidden legacy table still carries the option names ("Connect with Email" for a Facebook-only account); no input
    // field means we are not on a sub-screen.
    protected override By ScreenMarker => new ByIosNSPredicate(
        "name ==[c] 'Change email' OR label ==[c] 'Change email' OR name ==[c] 'Connect with Email' OR label ==[c] 'Connect with Email'");

    public override bool IsDisplayed(double timeout = 8)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            if (Present(ScreenMarker) && !Present(AnyInputField))
            {
                return true;
            }

            Thread.Sleep(300);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return false;
    }

    public override bool TapOption(SettingsOption option)
    {
        if (!OptionY.TryGetValue(option, out var y))
        {
            return false;
        }

        var size = Driver.Manage().Window.Size;
        TapXy(size.Width / 2, size.Height * y / 874);
        return true;
    }

    /// <summary>
    /// Taps the <paramref name="index"/>-th row (0 = top) of a Facebook-only account's settings, whose rows differ from the
    /// standard list: Continue with email, Continue with Apple, Deactivate, Delete; after the email is connected Continue
    /// with Apple, Email for notifications, Deactivate, Delete (artifacts/discovery/cwi i25, i34: row centres 182 + 61.5 pt
    /// each on a 874 pt high screen).
    /// </summary>
    public void TapRow(int index)
    {
        var size = Driver.Manage().Window.Size;
        TapXy(size.Width / 2, (int)(size.Height * (182 + 61.5 * index) / 874));
    }

    public override List<string>? OptionTexts() => null;

    public override void TapBack() => IosTapNavBack();

    // The visible option list is not in the XCUITest tree (class summary): its content cannot be read.
    public override List<string>? MissingScreenContent() => null;

    // Only the hidden legacy table is readable; it carries an Apple row ("Change to Apple login").
    public override bool HasAppleOption() => Present(new ByIosNSPredicate("label CONTAINS[c] 'Apple'"));

    /// <summary>"Cancel" on the system "... to Sign In" alert (mobile: alert dismiss when the button is not found).</summary>
    public override void CancelFacebook()
    {
        try
        {
            var cancel = Driver.FindElements(new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label == 'Cancel'"));
            if (cancel.Count > 0)
            {
                cancel[0].Click();
                Thread.Sleep(800);
                return;
            }
        }
        catch
        {
            // fall back to the alert API
        }

        try
        {
            Driver.ExecuteScript("mobile: alert", new Dictionary<string, object> { ["action"] = "dismiss" });
        }
        catch
        {
            // no alert
        }

        Thread.Sleep(800);
    }

    /// <summary>
    /// After tapping the Apple option: the Sign in with Apple sheet (texts of the system sheet), dismissed with its
    /// Cancel / Close button. False when no sheet showed within <paramref name="timeout"/>.
    /// </summary>
    public bool OpenAndCloseAppleSheet(double timeout = 6)
    {
        TapOption(SettingsOption.Apple);
        var sheet = new ByIosNSPredicate(
            "label CONTAINS[c] 'Sign in with Apple' OR label CONTAINS[c] 'Apple Account' OR label CONTAINS[c] 'Apple ID' " +
            "OR label CONTAINS[c] 'Continue with Password'");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var shown = false;
        while (sw.Elapsed.TotalSeconds < timeout && !(shown = Present(sheet)))
        {
            Thread.Sleep(500);
        }

        if (shown)
        {
            var close = Driver.FindElements(new ByIosNSPredicate(
                "type == 'XCUIElementTypeButton' AND (label == 'Cancel' OR label == 'Close' OR name == 'Close')"));
            if (close.Count > 0)
            {
                close[0].Click();
            }
            else
            {
                try
                {
                    Driver.ExecuteScript("mobile: alert", new Dictionary<string, object> { ["action"] = "dismiss" });
                }
                catch
                {
                    // nothing to dismiss
                }
            }

            Thread.Sleep(1000);
        }

        return shown;
    }
}
