using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS locators for the Forgot Password screen, authored from
/// artifacts/ios-pagesource/03_forgot_password.xml.
/// </summary>
public sealed class ForgotPasswordPageIos : ForgotPasswordPage
{
    public ForgotPasswordPageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override By Heading => AppiumBy.XPath("//XCUIElementTypeStaticText[(contains(@name,'Forgot your password') or contains(@label,'Forgot your password'))]");

    protected override By Description => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'send you a link') or contains(@label,'send you a link'))]");

    protected override By EmailLabel => AppiumBy.XPath("//XCUIElementTypeStaticText[(@name='Email' or @label='Email')]");

    protected override By EmailInput => AppiumBy.XPath("//XCUIElementTypeTextField");

    protected override By EmailPlaceholder => AppiumBy.XPath("//XCUIElementTypeTextField[@value='Enter your email']");

    protected override By SendText => AppiumBy.XPath("//XCUIElementTypeButton[(@name='Send' or @label='Send')]");

    protected override By SendContainer => AppiumBy.XPath("//XCUIElementTypeButton[(@name='Send' or @label='Send')]");

    protected override By BackButton => AppiumBy.XPath("//XCUIElementTypeButton[(@name='chevron.left' or @label='chevron.left') or @label='Back' or (@name='Back' or @label='Back')]");

    protected override By ConfirmationMessage => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'receive an email') or contains(@label,'receive an email')) or (contains(@name,'associated with an account') or contains(@label,'associated with an account')) or (contains(@name,'shortly') or contains(@label,'shortly'))]");

    protected override By GoToLoginText => AppiumBy.XPath(
        "//*[(contains(@name,'Go to Login') or contains(@label,'Go to Login')) or (contains(@name,'Go to login') or contains(@label,'Go to login')) or contains(@label,'Go to Login') or contains(@label,'Go to login')]");

    protected override By GoToLoginContainer => AppiumBy.XPath(
        "//*[(contains(@name,'Go to Login') or contains(@label,'Go to Login')) or (contains(@name,'Go to login') or contains(@label,'Go to login')) or contains(@label,'Go to Login') or contains(@label,'Go to login')]");

    public override string GetEmailValue()
    {
        try
        {
            return (Attr(Find(EmailInput, 5), "value") ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }

    private const string InvalidEmailMessage = "Please enter a valid email address.";

    private static readonly By InvalidEmailError = new ByIosNSPredicate(
        $"label == '{InvalidEmailMessage}' OR name == '{InvalidEmailMessage}'");

    private static readonly By ErrorOkButton = new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND (label ==[c] 'OK' OR name ==[c] 'OK')");

    // iOS app behaviour: Send is enabled for any non-empty text and the email format is
    // validated on tap. Rejected = the exact error message appears and no reset confirmation.
    public override bool IsInvalidEmailRejected(out string detail)
    {
        if (!TapSend())
        {
            detail = "Send button could not be tapped";
            return false;
        }

        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 10)
        {
            if (FindAll(ConfirmationMessage).Count > 0)
            {
                detail = "Reset confirmation was shown for an invalid email";
                return false;
            }

            if (FindAll(InvalidEmailError).Count > 0)
            {
                detail = "Error shown: " + InvalidEmailMessage;
                var ok = FindAll(ErrorOkButton);
                if (ok.Count > 0)
                {
                    ok[0].Click();
                }

                return true;
            }

            System.Threading.Thread.Sleep(300);
        }

        detail = $"Expected error '{InvalidEmailMessage}' was not shown after tapping Send";
        return false;
    }
}
