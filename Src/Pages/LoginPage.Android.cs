using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android locators for the Login screen.</summary>
public sealed class LoginPageAndroid : LoginPage
{
    public LoginPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By AppLogo => AppiumBy.XPath(
        "//android.widget.ImageView[@content-desc='Kantar Logo' or @content-desc='login_image_logo' or @resource-id='login_image_logo']");

    // 14.0.0 (1798455111): "Welcome back!" with test id login_text_title; older builds: "Welcome Back!".
    protected override By WelcomeTitle => AppiumBy.XPath(
        "//android.widget.TextView[@text='Welcome Back!' or @resource-id='login_text_title' or @content-desc='login_text_title']");

    protected override By Subtitle => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'Submit receipts') and contains(@text, 'earn rewards')]");

    protected override By EmailInput => AppiumBy.XPath("//android.widget.EditText[1]");

    protected override By PasswordInput => AppiumBy.XPath("//android.widget.EditText[2]");

    protected override By PasswordToggle => AppiumBy.XPath("//android.widget.EditText[2]//android.widget.Button");

    protected override By LoginText => AppiumBy.XPath("//android.widget.TextView[@text='Login']");

    protected override By LoginContainer => AppiumBy.XPath(
        "//android.widget.TextView[@text='Login']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By WelcomeLoginCta => AppiumBy.XPath(
        "//android.widget.TextView[@text='Login as existing User' or @text='Login as existing user']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By AlertTitle => AppiumBy.XPath("//android.widget.TextView[@text='Sorry']");

    protected override By AlertOk => AppiumBy.XPath("//android.widget.TextView[@text='OK']");

    protected override By EmailPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter your email']");

    protected override By PasswordPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter your password']");

    protected override By EmailLabel => AppiumBy.XPath("//android.widget.TextView[@text='Email']");

    protected override By PasswordLabel => AppiumBy.XPath("//android.widget.TextView[@text='Password']");

    protected override By ForgotPassword => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Forgot Password')]");

    protected override By ForgotPasswordHeading => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Forgot your password')]");

    protected override By ForgotPasswordDescription => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'send you a link to reset your password')]");

    protected override By BackButton => AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back' or contains(@content-desc, '_button_back')]");

    protected override By SocialLoginText => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'or login with')]");

    protected override By FacebookLogin => AppiumBy.XPath(
        "//android.widget.ImageView[@content-desc='Connect with Facebook' or @content-desc='Register with Facebook' or @content-desc='login_button_facebook' or @resource-id='login_button_facebook']");

    protected override By SignUpLink => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Sign up')]");

    protected override By SignUpCta => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'Sign up')]/ancestor::android.view.View[@clickable='true'][1]");

    protected override By EmailRequiredError => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Please enter an email')]");

    protected override By PasswordRequiredError => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Please enter a password')]");

    protected override By InvalidEmailError => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'valid email') or contains(@text, 'Invalid')]");

    protected override By OopsOk => AppiumBy.XPath("//android.widget.TextView[@text='OK']");
}
