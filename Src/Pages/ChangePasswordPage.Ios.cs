using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS Change password screen (artifacts/discovery/ios/05_change_password.*, fix/f05_change_pwd.*).
/// Masked fields are SecureTextFields; "Show password" (name 'eye') turns them into TextFields,
/// so fields are located by position across both types.
/// </summary>
public sealed class ChangePasswordPageIos : ChangePasswordPage
{
    public ChangePasswordPageIos(AppiumDriver driver) : base(driver)
    {
    }

    // Case-sensitive: the hidden Settings legacy table holds a "Change Password" cell.
    protected override By Title => new ByIosNSPredicate(
        "type == 'XCUIElementTypeStaticText' AND name == 'Change password'");

    protected override By BackButton => new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND (name == 'chevron.left' OR label == 'Back')");

    protected override By SubmitButton => new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND name == 'Change password'");

    protected override By AlertOk => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND name == 'OK'");

    protected override By AnyAlert => AlertOk;

    protected override string[] PlaceholderTexts => new[] { "Enter your old password", "New password", "Confirm password" };

    protected override By FieldLocator(PasswordField field) => AppiumBy.XPath(
        $"(//XCUIElementTypeSecureTextField | //XCUIElementTypeTextField)[{(int)field + 1}]");

    protected override By ToggleLocator(PasswordField field) => AppiumBy.XPath(
        $"(//XCUIElementTypeButton[starts-with(@name,'eye')])[{(int)field + 1}]");

    public override bool IsMasked(PasswordField field)
    {
        try
        {
            return Attr(Find(FieldLocator(field), 4), "type") == "XCUIElementTypeSecureTextField";
        }
        catch
        {
            return false;
        }
    }

    // iOS page sources keep hidden copies of earlier messages; only count the visible one.
    protected override bool IsInlineMessageVisible(string text) =>
        Present(AppiumBy.XPath($"//XCUIElementTypeStaticText[@visible='true' and contains(@label,\"{text}\")]"));
}
