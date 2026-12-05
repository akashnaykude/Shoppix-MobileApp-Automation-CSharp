using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Android Deactivate account screens (artifacts/discovery/android/08_deactivate*, local/r07-r13). Buttons are
/// clickable Views around their TextView (disabled: enabled="false"); the single EditText holds the toggle Button.
/// </summary>
public sealed class DeactivateAccountPageAndroid : DeactivateAccountPage
{
    public DeactivateAccountPageAndroid(AppiumDriver driver, AccountAction action = AccountAction.Deactivate) : base(driver, action)
    {
    }

    private static By Button(string text) =>
        AppiumBy.XPath($"//android.widget.TextView[@text='{text}']/ancestor::android.view.View[@clickable='true'][1]");

    protected override By Title => AppiumBy.XPath($"(//android.widget.TextView[@text='{ScreenTitle}'])[1]");

    protected override By BackButton => AppiumBy.XPath("//android.widget.ImageView[@content-desc='Back']");

    protected override By PasswordField => AppiumBy.XPath("//android.widget.EditText");

    protected override By PasswordToggle => AppiumBy.XPath("//android.widget.EditText/android.widget.Button");

    protected override By ContinueButton => Button("Continue");

    protected override By CancelButton => Button("Cancel");

    protected override By DeactivateMyAccountButton => Button(ConfirmButtonText);

    protected override By AlertDeactivateButton => Button(AlertConfirmText);

    protected override By AlertOk => AppiumBy.XPath("//android.widget.TextView[@text='OK']");

    protected override By TermsCheckbox => AppiumBy.XPath("//android.widget.CheckBox");

    protected override By ReactivateButton => Button("Reactivate");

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

    public override bool? IsHeroImageVisible() => null;

    public override bool IsTermsChecked()
    {
        try
        {
            return (Attr(Find(TermsCheckbox, 4), "checked") ?? "").Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
