using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Android;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Port of src/pages/welcome_page.py.</summary>
public abstract class WelcomePage : BasePage
{
    protected WelcomePage(AppiumDriver driver) : base(driver)
    {
    }

    protected virtual By Heading => Pending(nameof(Heading));
    protected virtual By Subtitle => Pending(nameof(Subtitle));
    protected virtual By LoginExistingUserText => Pending(nameof(LoginExistingUserText));
    protected virtual By LoginExistingUserCta => Pending(nameof(LoginExistingUserCta));
    protected virtual By OrRegisterText => Pending(nameof(OrRegisterText));
    protected virtual By AppleIcon => Pending(nameof(AppleIcon));
    protected virtual By FacebookIcon => Pending(nameof(FacebookIcon));
    protected virtual By EmailIcon => Pending(nameof(EmailIcon));
    protected virtual By FooterVersion => Pending(nameof(FooterVersion));
    protected virtual By FooterStage => Pending(nameof(FooterStage));
    protected virtual By KantarLogo => Pending(nameof(KantarLogo));
    protected virtual By OopsTitle => Pending(nameof(OopsTitle));
    protected virtual By OopsOkCta => Pending(nameof(OopsOkCta));
    protected virtual By OopsOkButton => Pending(nameof(OopsOkButton));

    public bool IsWelcomeVisible(double timeout = 10) => IsVisible(Heading, timeout);

    public void TapLoginAsExistingUser() => FindClickable(LoginExistingUserCta, 12).Click();

    /// <summary>Two taps on "Login as existing user" as fast as the driver allows (the second may hit a leaving screen).</summary>
    public void DoubleTapLoginAsExistingUser()
    {
        var cta = FindClickable(LoginExistingUserCta, 12);
        cta.Click();
        try
        {
            cta.Click();
        }
        catch (WebDriverException)
        {
            // the screen already changed: only one tap landed
        }
    }

    /// <summary>An Apple sign up option on screen (iOS: "Sign up with Apple"; Android: any "apple" text or description).</summary>
    public bool HasAppleSignUp() =>
        TestHost.Platform == MobilePlatform.Ios ? Present(AppleIcon) : PageSourceLower().Contains("apple");

    public void TapFacebookRegistrationIcon() => FindClickable(FacebookIcon, 12).Click();

    public void TapEmailRegistrationIcon() => FindClickable(EmailIcon, 12).Click();

    public bool IsLogoVisible() => IsVisible(KantarLogo, 8);

    public bool IsHeadingVisible() => IsVisible(Heading, 8);

    public bool IsSubtitleVisible() => IsVisible(Subtitle, 8);

    public bool IsLoginCtaVisible() => IsVisible(LoginExistingUserText, 8);

    public bool IsOrRegisterTextVisible() => IsVisible(OrRegisterText, 8);

    public bool IsFacebookIconVisible() => IsVisible(FacebookIcon, 8);

    public bool IsEmailIconVisible() => IsVisible(EmailIcon, 8);

    public bool IsFooterVersionVisible() => IsVisible(FooterVersion, 8);

    public bool IsFooterStageVisible() => IsVisible(FooterStage, 8);

    public bool IsCoreWelcomeContentVisible() =>
        IsLogoVisible()
        && IsHeadingVisible()
        && IsSubtitleVisible()
        && IsLoginCtaVisible()
        && IsOrRegisterTextVisible();
}
