using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS locators for the Welcome screen, authored from
/// artifacts/ios-pagesource/01_welcome.xml. Apple and Facebook sign-up buttons
/// are separate locators (iOS exposes both; Android has no Apple button).
/// </summary>
public sealed class WelcomePageIos : WelcomePage
{
    public WelcomePageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override By Heading => AppiumBy.XPath("//XCUIElementTypeStaticText[contains(@name,'get started')]");

    protected override By Subtitle => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[contains(@name,'Submit receipts') and contains(@name,'earn rewards')]");

    protected override By LoginExistingUserText => AppiumBy.AccessibilityId("Login as existing user");

    protected override By LoginExistingUserCta => AppiumBy.AccessibilityId("Login as existing user");

    protected override By OrRegisterText => AppiumBy.AccessibilityId("or register with:");

    protected override By AppleIcon => AppiumBy.AccessibilityId("Sign up with Apple");

    protected override By FacebookIcon => AppiumBy.AccessibilityId("Sign up with Facebook");

    protected override By EmailIcon => AppiumBy.AccessibilityId("Sign up with email");

    protected override By FooterVersion => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[contains(@name,'Shoppix') and contains(@name,'Stage')]");

    protected override By FooterStage => AppiumBy.XPath("//XCUIElementTypeStaticText[contains(@name,'Stage')]");

    protected override By KantarLogo => AppiumBy.AccessibilityId("shoppix_logo_auth");

    protected override By OopsTitle => AppiumBy.XPath("//XCUIElementTypeStaticText[@name='Oops']");

    protected override By OopsOkCta => AppiumBy.XPath("//XCUIElementTypeButton[@name='OK']");

    protected override By OopsOkButton => AppiumBy.XPath("//XCUIElementTypeButton[@name='OK']");
}
