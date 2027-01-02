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

    // App 13.1.0 gives each element an id as its name (welcome_button_login, ...); the text stays in the label.
    // Matching the label works on both builds.
    private static By Labelled(string text) => new ByIosNSPredicate($"label == {PredicateLiteral(text)}");

    private static By TextContaining(params string[] parts) => new ByIosNSPredicate(
        "type == 'XCUIElementTypeStaticText' AND " + string.Join(" AND ", parts.Select(p => $"label CONTAINS {PredicateLiteral(p)}")));

    protected override By Heading => TextContaining("get started");

    protected override By Subtitle => TextContaining("Submit receipts", "earn rewards");

    protected override By LoginExistingUserText => Labelled("Login as existing user");

    protected override By LoginExistingUserCta => Labelled("Login as existing user");

    protected override By OrRegisterText => Labelled("or register with:");

    protected override By AppleIcon => Labelled("Sign up with Apple");

    protected override By FacebookIcon => Labelled("Sign up with Facebook");

    protected override By EmailIcon => Labelled("Sign up with email");

    protected override By FooterVersion => TextContaining("Shoppix", "Stage");

    protected override By FooterStage => TextContaining("Stage");

    // 13.1.0 (261224124644): name welcome_image_logo, label shoppix_logo_auth (older builds: name shoppix_logo_auth).
    protected override By KantarLogo => AppiumBy.XPath("//XCUIElementTypeImage[@name='shoppix_logo_auth' or @label='shoppix_logo_auth' or @name='welcome_image_logo']");

    protected override By OopsTitle => AppiumBy.XPath("//XCUIElementTypeStaticText[@name='Oops']");

    protected override By OopsOkCta => AppiumBy.XPath("//XCUIElementTypeButton[@name='OK']");

    protected override By OopsOkButton => AppiumBy.XPath("//XCUIElementTypeButton[@name='OK']");
}
