using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android locators for the Forgot Password screen.</summary>
public sealed class ForgotPasswordPageAndroid : ForgotPasswordPage
{
    public ForgotPasswordPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By Heading => AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Forgot your password')]");

    protected override By Description => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'send you a link') or contains(@text, 'reset your password')]");

    protected override By EmailLabel => AppiumBy.XPath("//android.widget.TextView[@text='Email']");

    protected override By EmailInput => AppiumBy.XPath("//android.widget.EditText[1]");

    protected override By EmailPlaceholder => AppiumBy.XPath("//android.widget.TextView[@text='Enter your email']");

    protected override By SendText => AppiumBy.XPath("//android.widget.TextView[@text='Send']");

    protected override By SendContainer => AppiumBy.XPath(
        "//android.widget.TextView[@text='Send']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By BackButton => AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back' or contains(@content-desc, '_button_back')]");

    protected override By ConfirmationMessage => AppiumBy.XPath(
        "//android.widget.TextView[contains(@text, 'you will receive an email shortly') "
        + "or contains(@text, 'associated with an account')]");

    protected override By GoToLoginText => AppiumBy.XPath("//android.widget.TextView[@text='Go to login']");

    protected override By GoToLoginContainer => AppiumBy.XPath(
        "//android.widget.TextView[@text='Go to login']/ancestor::android.view.View[@clickable='true'][1]");
}
