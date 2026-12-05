using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android Settings screen (artifacts/discovery/android/03_settings.*). No Apple option on Android.</summary>
public sealed class SettingsPageAndroid : SettingsPage
{
    private static readonly Dictionary<SettingsOption, string> OptionText = new()
    {
        [SettingsOption.ChangeEmail] = "Change email",
        [SettingsOption.ChangePassword] = "Change password",
        [SettingsOption.Facebook] = "Connect with Facebook",
        [SettingsOption.Deactivate] = "Deactivate my account",
        [SettingsOption.Delete] = "Delete account",
    };

    public SettingsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    // UiAutomator2's XPath engine throws on the following:: axis, so the options are matched from the document root.
    protected override By ScreenMarker => AppiumBy.XPath(
        "//android.widget.TextView[@text='Settings']" +
        "[//android.widget.TextView[@text='Change password'] and //android.widget.TextView[@text='Deactivate my account']]");

    public override bool TapOption(SettingsOption option)
    {
        if (!OptionText.TryGetValue(option, out var text))
        {
            return false;
        }

        var row = AppiumBy.XPath(
            $"//android.widget.TextView[@text='{text}']/ancestor::android.view.View[@clickable='true'][1]");
        if (Present(row))
        {
            FindClickable(row, 8).Click();
        }
        else
        {
            FindClickable(AppiumBy.XPath($"//android.widget.TextView[@text='{text}']"), 8).Click();
        }

        return true;
    }

    public override void TapBack() => FindClickable(AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back']"), 8).Click();

    public override List<string>? MissingScreenContent()
    {
        var missing = new List<string>();
        if (!Present(AppiumBy.XPath("//android.widget.TextView[@text='Settings']")))
        {
            missing.Add("title 'Settings'");
        }

        if (!Present(AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back']")))
        {
            missing.Add("back button");
        }

        missing.AddRange(OptionText.Values
            .Where(text => !Present(AppiumBy.XPath($"//android.widget.TextView[@text='{text}']")))
            .Select(text => $"option '{text}'"));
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

        for (var i = 0; i < 3 && !PageSource().Contains($"package=\"{TestHost.AppPackage}\""); i++)
        {
            SafeBack();
            Thread.Sleep(800);
        }

        if (!PageSource().Contains($"package=\"{TestHost.AppPackage}\""))
        {
            StepHelpers.ActivateApp();
        }
    }
}
