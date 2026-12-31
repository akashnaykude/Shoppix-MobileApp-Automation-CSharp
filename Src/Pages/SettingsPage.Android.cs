using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android Settings screen (artifacts/discovery/android/03_settings.*). No Apple option on Android.</summary>
public sealed class SettingsPageAndroid : SettingsPage
{
    // Facebook: "Continue with Facebook" on 14.0.0 (1798455111) (as on iOS); "Connect with Facebook" before (21/12/2026).
    private static readonly Dictionary<SettingsOption, string[]> OptionText = new()
    {
        [SettingsOption.ChangeEmail] = new[] { "Change email" },
        [SettingsOption.ChangePassword] = new[] { "Change password" },
        [SettingsOption.Facebook] = new[] { "Continue with Facebook", "Connect with Facebook" },
        [SettingsOption.Deactivate] = new[] { "Deactivate my account" },
        [SettingsOption.Delete] = new[] { "Delete account" },
    };

    // Rows only some accounts have (not part of the standard screen content).
    private static readonly Dictionary<SettingsOption, string[]> AccountOptionText = new()
    {
        [SettingsOption.ContinueWithEmail] = new[] { "Continue with email", "Connect with email" },
        [SettingsOption.EmailForNotifications] = new[] { "Email for notifications" },
    };

    private static string TextIs(string[] texts) => string.Join(" or ", texts.Select(t => $"@text='{t}'"));

    public SettingsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    // UiAutomator2's XPath engine throws on the following:: axis, so the options are matched from the document root.
    // A Facebook-only account has no Change password row: Deactivate is on every account's settings.
    protected override By ScreenMarker => AppiumBy.XPath(
        "//android.widget.TextView[@text='Settings'][//android.widget.TextView[@text='Deactivate my account']]");

    public override List<string>? OptionTexts()
    {
        var known = OptionText.Values.Concat(AccountOptionText.Values).SelectMany(t => t).ToHashSet();
        return PageTexts().Where(known.Contains).ToList();
    }

    public override bool TapOption(SettingsOption option)
    {
        if (!OptionText.TryGetValue(option, out var texts) && !AccountOptionText.TryGetValue(option, out texts))
        {
            return false;
        }

        var text = TextIs(texts);
        var row = AppiumBy.XPath(
            $"//android.widget.TextView[{text}]/ancestor::android.view.View[@clickable='true'][1]");
        if (Present(row))
        {
            FindClickable(row, 8).Click();
        }
        else
        {
            FindClickable(AppiumBy.XPath($"//android.widget.TextView[{text}]"), 8).Click();
        }

        return true;
    }

    public override void TapBack() => FindClickable(AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back' or contains(@content-desc, '_button_back')]"), 8).Click();

    public override List<string>? MissingScreenContent()
    {
        var missing = new List<string>();
        if (!Present(AppiumBy.XPath("//android.widget.TextView[@text='Settings']")))
        {
            missing.Add("title 'Settings'");
        }

        if (!Present(AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back' or contains(@content-desc, '_button_back')]")))
        {
            missing.Add("back button");
        }

        missing.AddRange(OptionText.Values
            .Where(texts => !Present(AppiumBy.XPath($"//android.widget.TextView[{TextIs(texts)}]")))
            .Select(texts => $"option '{texts[0]}'"));
        return missing;
    }

    public override bool HasAppleOption() => PageSourceLower().Contains("apple");

    /// <summary>
    /// Facebook app ("Continue as ... / Cancel"): taps Cancel, never "Continue". Chrome custom tab: "Close tab". Then
    /// goes back until Shoppix is in front.
    /// </summary>
    public override void CancelFacebook()
    {
        var facebookAppCancel = AppiumBy.XPath(
            "//*[@package='com.facebook.katana' and (@text='Cancel' or @content-desc='Cancel')]");
        var close = AppiumBy.XPath("//android.widget.ImageButton[@content-desc='Close tab']");
        if (Present(facebookAppCancel))
        {
            FindClickable(facebookAppCancel, 4).Click();
            Thread.Sleep(1000);
        }
        else if (Present(close))
        {
            FindClickable(close, 4).Click();
        }

        // The tab takes up to ~2 s to close; a back pressed meanwhile lands on Shoppix and leaves its screen
        // (run regression_auth_rerun5_1215: Close tab at 15:51:06.6, back at 07.2, registration -> welcome).
        bool AppInFront() => PageSource().Contains($"package=\"{TestHost.AppPackage}\"");
        if (WaitForCondition(AppInFront, 5))
        {
            return;
        }

        for (var i = 0; i < 3 && !AppInFront(); i++)
        {
            SafeBack();
            WaitForCondition(AppInFront, 3);
        }

        if (!AppInFront())
        {
            StepHelpers.ActivateApp();
        }
    }
}
