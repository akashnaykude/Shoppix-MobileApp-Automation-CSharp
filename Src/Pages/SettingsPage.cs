using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

public enum SettingsOption
{
    ChangeEmail,
    ChangePassword,
    Facebook,
    Apple,
    Deactivate,
    Delete,
    /// <summary>Facebook / Apple-only account: adds an email login ("Connect with email" on Android 14.0.0 (1798614205)).</summary>
    ContinueWithEmail,
    /// <summary>Account with two verified emails: which one gets the email notifications.</summary>
    EmailForNotifications,
}

/// <summary>Menu -> Settings screen (account options list).</summary>
public abstract class SettingsPage : BasePage
{
    protected SettingsPage(AppiumDriver driver) : base(driver)
    {
    }

    protected virtual By ScreenMarker => Pending(nameof(ScreenMarker));

    public virtual bool IsDisplayed(double timeout = 8) => IsVisible(ScreenMarker, timeout);

    /// <summary>Opens a settings option. Returns false when the option does not exist on this platform.</summary>
    public abstract bool TapOption(SettingsOption option);

    public abstract void TapBack();

    /// <summary>
    /// Expected title, back button and option texts not shown; null when the platform does not expose the visible
    /// list to automation (iOS: only a hidden legacy table is in the XCUITest tree).
    /// </summary>
    public abstract List<string>? MissingScreenContent();

    /// <summary>True when the screen offers an Apple login option.</summary>
    public abstract bool HasAppleOption();

    /// <summary>
    /// The option rows shown, top to bottom (one page-source read); null on iOS, where the visible list is not in the
    /// XCUITest tree.
    /// </summary>
    public abstract List<string>? OptionTexts();

    /// <summary>
    /// The Facebook login started by the Facebook option: Android opens m.facebook.com in a Chrome custom tab (or the
    /// Facebook app), iOS shows the system "... Wants to Use "limited.facebook.com" to Sign In" alert.
    /// </summary>
    public bool IsFacebookFlowShown(double timeout = 15)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            var source = PageSourceLower();
            // Android may open the Facebook app (com.facebook.katana: "Continue as ... / Cancel") instead of a Chrome tab.
            if (source.Contains("facebook.com") || source.Contains("log in to facebook") || source.Contains("com.facebook.katana"))
            {
                return true;
            }

            Thread.Sleep(500);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return false;
    }

    /// <summary>Leaves the Facebook login without signing in.</summary>
    public abstract void CancelFacebook();
}
