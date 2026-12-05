using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Android Change email screen (artifacts/discovery/android/04_change_email.*, 04c_change_email_invalid_typed.*).
/// EditTexts: 1 = current email, 2 = new email, 3 = confirm password (holds the visibility-toggle Button);
/// the title and the submit button both read "Change email", the button is the clickable View around it.
/// </summary>
public sealed class ChangeEmailPageAndroid : ChangeEmailPage
{
    public ChangeEmailPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By Title => AppiumBy.XPath("(//android.widget.TextView[@text='Change email'])[1]");

    protected override By BackButton => AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back']");

    protected override By SubmitButton => AppiumBy.XPath(
        "//android.view.View[@clickable='true'][android.widget.TextView[@text='Change email']]");

    private static By CurrentEmailField => AppiumBy.XPath("(//android.widget.EditText)[1]");

    protected override By NewEmailField => AppiumBy.XPath("(//android.widget.EditText)[2]");

    protected override By PasswordField => AppiumBy.XPath("(//android.widget.EditText)[3]");

    protected override By PasswordToggle => AppiumBy.XPath("(//android.widget.EditText)[3]/android.widget.Button");

    protected override By AlertOk => AppiumBy.XPath("//android.widget.TextView[@text='OK']");

    public override string[] PlaceholderTexts => new[] { "Your new email address", "Enter current Shoppix password" };

    public override string CurrentEmail()
    {
        try
        {
            return Attr(Find(CurrentEmailField, 4), "text") ?? "";
        }
        catch
        {
            return "";
        }
    }

    /// <summary>Types into the current-email field; returns what it holds afterwards (unchanged = read-only).</summary>
    public string TryTypeIntoCurrentEmail(string text)
    {
        try
        {
            Find(CurrentEmailField, 4).SendKeys(text);
        }
        catch
        {
            // not editable
        }

        DismissKeyboardIfNeeded();
        return CurrentEmail();
    }

    public override bool IsPasswordMasked()
    {
        try
        {
            return (Attr(Find(PasswordField, 4), "password") ?? "").Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
