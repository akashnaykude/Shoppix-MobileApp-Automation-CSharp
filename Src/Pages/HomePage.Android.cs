using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android locators for the Home / post-login screens.</summary>
public sealed class HomePageAndroid : HomePage
{
    public HomePageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By HomeHeader => AppiumBy.Id("com.kantarworldpanel.shoppix:id/img_header");

    protected override By MenuSettings => AppiumBy.Id("com.kantarworldpanel.shoppix:id/menu_action_setting");

    protected override By TutorialSkip => AppiumBy.XPath("//android.widget.TextView[@text='Skip']");

    protected override By TutorialTitle => AppiumBy.XPath("//android.widget.TextView[@text='We are Shoppix!']");

    protected override By LoadingMessage => AppiumBy.Id("com.kantarworldpanel.shoppix:id/dialog_message");

    protected override By SettingsRow => AppiumBy.XPath(
        "//android.widget.TextView[@text='Settings']/ancestor::android.view.View[@clickable='true'][1]");

    // The ancestor XPath above takes ~630ms per lookup (run menu_android_local_run5); the first menu row ~150ms.
    protected override By MenuOpenMarker => AppiumBy.AndroidUIAutomator("new UiSelector().text(\"My Profile\")");

    protected override By DeleteAccountRow => AppiumBy.XPath(
        "//android.widget.TextView[contains(translate(@text,'ABCDEFGHIJKLMNOPQRSTUVWXYZ','abcdefghijklmnopqrstuvwxyz'),'delete') and contains(translate(@text,'ABCDEFGHIJKLMNOPQRSTUVWXYZ','abcdefghijklmnopqrstuvwxyz'),'account')]/ancestor::android.view.View[@clickable='true'][1]");

    protected override By DeleteAccountPasswordInput => AppiumBy.XPath("//android.widget.EditText");

    protected override By DeleteMyAccountCta => AppiumBy.XPath(
        "//android.widget.TextView[contains(translate(@text,'ABCDEFGHIJKLMNOPQRSTUVWXYZ','abcdefghijklmnopqrstuvwxyz'),'delete my account')]/ancestor::android.view.View[@clickable='true'][1]");

    protected override By DeleteConfirmCta => AppiumBy.XPath(
        "//android.widget.TextView[@text='Delete']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By DeletePasswordContinueCta => AppiumBy.XPath(
        "//android.widget.TextView[@text='Continue']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By OopsTitle => AppiumBy.XPath("//android.widget.TextView[@text='Oops']");

    protected override By OopsOk => AppiumBy.XPath("//android.widget.TextView[@text='OK']");

    protected override By TooManyRequests => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text,'Too many requests') and contains(@text,'Please try again later')]");

    protected override By SignOutRow => AppiumBy.XPath(
        "//android.widget.TextView[@text='Sign Out']/ancestor::android.view.View[@clickable='true'][1]");

    // 14.0.0 (1798455111) says "Are you sure you want to sign out?" (earlier builds: "... wish to sign out?").
    protected override By SignOutConfirmText => AppiumBy.XPath(
        "//android.widget.TextView[starts-with(@text,'Are you sure you') and contains(@text,'to sign out?')]");

    protected override By SignOutYes => AppiumBy.XPath("//android.widget.TextView[@text='Yes']");
}
