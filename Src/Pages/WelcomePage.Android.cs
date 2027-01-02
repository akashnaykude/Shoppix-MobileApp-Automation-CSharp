using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android locators for the Welcome screen.</summary>
public sealed class WelcomePageAndroid : WelcomePage
{
    public WelcomePageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By Heading => AppiumBy.XPath(
        "//android.widget.TextView[@text=\"Let's get started\" or @text=\"Lets get started\" or @text=\"Let\u2019s get started\"]");

    protected override By Subtitle => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'Submit receipts') and contains(@text, 'earn rewards')]");

    protected override By LoginExistingUserText => AppiumBy.XPath("//android.widget.TextView[@text='Login as existing User' or @text='Login as existing user']");

    protected override By LoginExistingUserCta => AppiumBy.XPath(
        "//android.widget.TextView[@text='Login as existing User' or @text='Login as existing user']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By OrRegisterText => AppiumBy.XPath("//android.widget.TextView[@text='or register with:']");

    // Android 14.0.0 (1798445344) names the icons welcome_button_facebook / welcome_button_email (probe pb p01).
    protected override By FacebookIcon => AppiumBy.XPath(
        "//android.widget.ImageView[@content-desc='Register with Facebook' or @content-desc='welcome_button_facebook' or @resource-id='welcome_button_facebook']");

    protected override By EmailIcon => AppiumBy.XPath(
        "//android.widget.ImageView[@content-desc='Register with Email' or @content-desc='welcome_button_email' or @resource-id='welcome_button_email']");

    protected override By FooterVersion => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Shoppix:')]");

    protected override By FooterStage => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Stage')]");

    // 14.0.0 (1798614205) names the logo by test id (welcome_image_logo); older builds "Kantar Logo".
    protected override By KantarLogo => AppiumBy.XPath(
        "//android.widget.ImageView[@content-desc='Kantar Logo' or @content-desc='welcome_image_logo' or @resource-id='welcome_image_logo']");

    protected override By OopsTitle => AppiumBy.XPath("//android.widget.TextView[@text='Oops']");

    protected override By OopsOkCta => AppiumBy.XPath(
        "//android.widget.TextView[@text='OK']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By OopsOkButton => AppiumBy.XPath("//android.widget.Button[ancestor::*[@pane-title='Dialogue']]");
}
