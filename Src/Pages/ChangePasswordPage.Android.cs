using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Android Change password screen (artifacts/discovery/android/05_change_password.*). The three
/// EditTexts each hold an unlabeled visibility-toggle Button; the submit button is a clickable View.
/// </summary>
public sealed class ChangePasswordPageAndroid : ChangePasswordPage
{
    public ChangePasswordPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By Title => AppiumBy.XPath("//android.widget.TextView[@text='Change password']");

    protected override By BackButton => AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back']");

    protected override By SubmitButton => AppiumBy.XPath(
        "//android.view.View[@clickable='true'][android.widget.TextView[@text='Change password']]");

    protected override By AlertOk => AppiumBy.XPath("//android.widget.TextView[@text='OK']");

    protected override By AnyAlert => AlertOk;

    protected override string[] PlaceholderTexts =>
        new[] { "Enter your old password", "Enter your new password", "Confirm your new password" };

    protected override By FieldLocator(PasswordField field) =>
        AppiumBy.XPath($"(//android.widget.EditText)[{(int)field + 1}]");

    protected override By ToggleLocator(PasswordField field) =>
        AppiumBy.XPath($"(//android.widget.EditText)[{(int)field + 1}]/android.widget.Button");

    public override bool IsMasked(PasswordField field)
    {
        try
        {
            return (Attr(Find(FieldLocator(field), 4), "password") ?? "").Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
