using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS Change email screen (artifacts/discovery/ios/04_change_email.*, 04c_change_email_invalid_typed.*).
/// The current email is a StaticText under "Current email"; New email is a TextField and Confirm password a
/// SecureTextField that turns into a TextField when shown, so inputs are located by position.
/// </summary>
public sealed class ChangeEmailPageIos : ChangeEmailPage
{
    private static readonly Regex VisibleStaticText = new(
        "<XCUIElementTypeStaticText\\b[^>]*>", RegexOptions.Compiled);

    private static readonly Regex Label = new("\\blabel=\"([^\"]*)\"", RegexOptions.Compiled);

    public ChangeEmailPageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override By Title => new ByIosNSPredicate("type == 'XCUIElementTypeStaticText' AND name == 'Change email'");

    protected override By BackButton => new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND (name == 'chevron.left' OR label == 'Back' OR name == 'Back')");

    protected override By SubmitButton => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND name == 'Change email'");

    protected override By NewEmailField => AppiumBy.XPath("(//XCUIElementTypeSecureTextField | //XCUIElementTypeTextField)[1]");

    protected override By PasswordField => AppiumBy.XPath("(//XCUIElementTypeSecureTextField | //XCUIElementTypeTextField)[2]");

    protected override By PasswordToggle => AppiumBy.XPath("//XCUIElementTypeButton[starts-with(@name,'eye')]");

    protected override By AlertOk => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND name == 'OK'");

    public override string[] PlaceholderTexts => new[] { "Your new email address", "Confirm password" };

    public override string CurrentEmail()
    {
        try
        {
            return Attr(Find(AppiumBy.XPath(
                "//XCUIElementTypeStaticText[@name='Current email']/following::XCUIElementTypeStaticText[1]"), 4), "label") ?? "";
        }
        catch
        {
            return "";
        }
    }

    public override bool IsPasswordMasked()
    {
        try
        {
            return Attr(Find(PasswordField, 4), "type") == "XCUIElementTypeSecureTextField";
        }
        catch
        {
            return false;
        }
    }

    protected override string ShownText(string pageSource) => string.Join("\n", VisibleStaticText.Matches(pageSource)
        .Select(m => m.Value)
        .Where(v => v.Contains("visible=\"true\""))
        .Select(v => System.Net.WebUtility.HtmlDecode(Label.Match(v).Groups[1].Value).ToLowerInvariant()));
}
