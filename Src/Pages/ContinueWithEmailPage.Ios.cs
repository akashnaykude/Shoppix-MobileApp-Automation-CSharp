using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS "Continue with Email" (13.1.0 (261224124644), artifacts/discovery/cwi i26-i33): labels "Email:", "Create password:",
/// "Confirm password:", a TextField and two SecureTextFields (a shown password becomes a TextField), "Show password"
/// toggles and a Continue button that is disabled while a field is empty. The keyboard's return key submits the form, so
/// the keyboard is closed by tapping the title.
/// </summary>
public sealed class ContinueWithEmailPageIos : ContinueWithEmailPage
{
    private static readonly By Fields = AppiumBy.XPath("//XCUIElementTypeTextField | //XCUIElementTypeSecureTextField");

    private static readonly By ContinueButton = AppiumBy.XPath("//XCUIElementTypeButton[@label='Continue']");

    private static readonly By Ok = AppiumBy.XPath("//XCUIElementTypeButton[@label='OK']");

    private static readonly By Toggles = AppiumBy.XPath("//XCUIElementTypeButton[contains(@label,'password')]");

    public ContinueWithEmailPageIos(AppiumDriver driver) : base(driver)
    {
    }

    public override bool IsDisplayed(double timeout = 8) =>
        IsVisible(AppiumBy.XPath("//XCUIElementTypeStaticText[@label='Continue with Email'][//XCUIElementTypeSecureTextField or //XCUIElementTypeTextField]"), timeout);

    public override List<string> MissingContent()
    {
        var source = PageSource();
        var missing = new[] { "Continue with Email", "Email:", "Create password:", "Confirm password:" }
            .Where(t => !source.Contains($"label=\"{t}\"")).Select(t => $"'{t}'").ToList();
        missing.AddRange(new[] { "Enter your email", "Create your password", "Confirm your password" }
            .Where(p => !source.Contains($"\"{p}\"")).Select(p => $"placeholder '{p}'"));
        if (!source.Contains("label=\"Back\""))
        {
            missing.Add("back button");
        }

        if (System.Text.RegularExpressions.Regex.Matches(source, "label=\"Show password\"").Count < 2)
        {
            missing.Add("two 'Show password' toggles");
        }

        if (!source.Contains("label=\"Continue\""))
        {
            missing.Add("'Continue' button");
        }

        return missing;
    }

    // Document order is the screen order (artifacts/discovery/cwi i26-i33): no rect call per field (each one is an internet
    // round trip on BrowserStack, run cwe_ios11: 32 rect calls in the toggles step alone).
    private List<AppiumElement> OrderedFields() => FindAll(Fields).ToList();

    private static readonly System.Text.RegularExpressions.Regex FieldNode = new(
        "<XCUIElementType(TextField|SecureTextField)\\b[^>]*>", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Type and value of the three fields in screen order, from one page-source read (a placeholder = empty).</summary>
    private List<(bool Secure, string Value)> FieldStates() => FieldNode.Matches(PageSource()).Select(m =>
    {
        string Attribute(string name)
        {
            var a = System.Text.RegularExpressions.Regex.Match(m.Value, $"\\b{name}=\"([^\"]*)\"");
            return a.Success ? System.Net.WebUtility.HtmlDecode(a.Groups[1].Value) : "";
        }

        var (value, placeholder) = (Attribute("value"), Attribute("placeholderValue"));
        return (m.Groups[1].Value == "SecureTextField", placeholder.Length > 0 && value == placeholder ? "" : value);
    }).ToList();

    public override void Fill(string email, string password, string confirm)
    {
        // One keyboard close at the end: each close is a toolbar lookup + tap + wait on BrowserStack (run cwe_ios3).
        Type(EmailField, email, false);
        Type(PasswordField, password, false);
        Type(ConfirmField, confirm);
    }

    public override void Type(int field, string text, bool closeKeyboard = true)
    {
        var element = OrderedFields()[field];
        element.Click();
        element.Clear();
        if (text.Length > 0)
        {
            element.SendKeys(text);
        }

        if (closeKeyboard)
        {
            CloseKeyboard();
        }
    }

    private void CloseKeyboard()
    {
        // The keyboard toolbar's Done ends editing (the confirm field validates then) without the return key's submit.
        var done = FindAll(AppiumBy.XPath("//XCUIElementTypeToolbar//XCUIElementTypeButton[@label='Done' or @name='Done']"));
        if (done.Count > 0)
        {
            done[0].Click();
            WaitForCondition(() => !KeyboardShown(), 2);
            return;
        }

        if (!KeyboardShown())
        {
            return;
        }

        var size = Driver.Manage().Window.Size;
        TapXy(size.Width / 2, size.Height * 92 / 874);
        WaitForCondition(() => !KeyboardShown(), 2);
    }

    public override void Submit()
    {
        CloseKeyboard();
        Find(ContinueButton, 6).Click();
    }

    public override bool IsSubmitEnabled() => Attr(Find(ContinueButton, 4), "enabled") == "true";

    public override List<string> WaitForAlert(double timeout) => IsVisible(Ok, timeout) ? PageTexts() : new List<string>();

    public override void DismissAlert()
    {
        Find(Ok, 6).Click();
        WaitForCondition(() => !Present(Ok), 4);
    }

    public override void ToggleVisibility(int field) => FindAll(Toggles).ElementAt(field - 1).Click();

    public override bool IsShowing(int field, string expected) => FieldStates() is var f && field < f.Count && !f[field].Secure && f[field].Value == expected;

    public override bool IsMasked(int field) => FieldStates() is var f && field < f.Count && f[field].Secure;

    public override List<string> Values() => FieldStates().Select(f => f.Value).ToList();

    public override void TapBack()
    {
        CloseKeyboard();
        IosTapNavBack();
    }
}
