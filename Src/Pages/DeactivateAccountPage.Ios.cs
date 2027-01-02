using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS Deactivate account screens (artifacts/discovery/ios/08_deactivate*, ios2/i09-i13). The password is a
/// SecureTextField that turns into a TextField when shown; Continue sits below the keyboard.
/// </summary>
public sealed class DeactivateAccountPageIos : DeactivateAccountPage
{
    private static readonly Regex VisibleStaticText = new("<XCUIElementTypeStaticText\\b[^>]*>", RegexOptions.Compiled);
    private static readonly Regex Label = new("\\blabel=\"([^\"]*)\"", RegexOptions.Compiled);

    public DeactivateAccountPageIos(AppiumDriver driver, AccountAction action = AccountAction.Deactivate) : base(driver, action)
    {
    }

    private static By Button(string name) => new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND name == '{name}'");

    protected override By Title => new ByIosNSPredicate($"type == 'XCUIElementTypeStaticText' AND name == '{ScreenTitle}'");

    protected override By BackButton => new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND (name == 'chevron.left' OR label == 'Back' OR name == 'Back')");

    // Native predicates instead of XPath: XPath serialises the whole tree on every lookup (slow on BrowserStack, and
    // run da_ios_bs_run1 hung right after such a lookup following the show-password tap).
    protected override By PasswordField => new ByIosNSPredicate("type IN {'XCUIElementTypeSecureTextField', 'XCUIElementTypeTextField'}");

    protected override By PasswordToggle => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND name BEGINSWITH 'eye'");

    protected override By ContinueButton => Button("Continue");

    protected override By CancelButton => Button("Cancel");

    protected override By DeactivateMyAccountButton => Button(ConfirmButtonText);

    protected override By AlertDeactivateButton => Button(AlertConfirmText);

    protected override By AlertOk => Button("OK");

    // iOS 13.1.0 (261224124644) renamed them (run rr4_I_sanity S12: reactivation_checkbox_terms, reactivation_button_reactivate).
    protected override By TermsCheckbox => MobileBy.IosNSPredicate(
        "type == 'XCUIElementTypeButton' AND name IN {'reactivation_terms_checkbox', 'reactivation_checkbox_terms'}");

    protected override By ReactivateButton => MobileBy.IosNSPredicate(
        "type == 'XCUIElementTypeButton' AND name IN {'reactivation_button_done', 'reactivation_button_reactivate'}");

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

    public override bool? IsHeroImageVisible() => IsVisible(new ByIosNSPredicate(
        $"type == 'XCUIElementTypeImage' AND name == '{(Action == AccountAction.Delete ? "delete" : "deactivate")}_account_hero'"), 3);

    // Unticked the checkbox is labelled "Square" (SF symbol); ticked shows a checkmark variant.
    public override bool IsTermsChecked()
    {
        try
        {
            var box = Find(TermsCheckbox, 4);
            var label = Attr(box, "label") ?? "";
            Console.WriteLine($"Reactivate terms checkbox label={label} value={Attr(box, "value")} selected={Attr(box, "selected")}");
            return label.Contains("check", StringComparison.OrdinalIgnoreCase) ||
                   Attr(box, "value") == "1" ||
                   (Attr(box, "selected") ?? "").Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    protected override string ShownText(string pageSource) => Normalize(string.Join("\n", VisibleStaticText.Matches(pageSource)
        .Select(m => m.Value)
        .Where(v => v.Contains("visible=\"true\""))
        .Select(v => System.Net.WebUtility.HtmlDecode(Label.Match(v).Groups[1].Value))));
}
