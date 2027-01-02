using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Android "Continue with email" (14.0.0 (1798614205), artifacts/discovery/cwe c23-c45): Compose fields without ids; an
/// empty field is a placeholder TextView until tapped. Toggles are the first two Buttons; Done is a TextView.
/// </summary>
public sealed class ContinueWithEmailPageAndroid : ContinueWithEmailPage
{
    private static readonly string[] Placeholders = { "Enter your email address", "Enter your password", "Confirm your password" };

    private static readonly By Title = AppiumBy.XPath("//android.widget.TextView[@text='Continue with email']");

    private static readonly By Done = AppiumBy.XPath("//android.widget.TextView[@text='Done']");

    private static readonly By Ok = AppiumBy.XPath("//android.widget.TextView[@text='OK']");

    public ContinueWithEmailPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    public override bool IsDisplayed(double timeout = 8) =>
        IsVisible(AppiumBy.XPath("//android.widget.TextView[@text='Continue with email'][//android.widget.TextView[@text='Confirm password']]"), timeout);

    public override List<string> MissingContent()
    {
        var source = PageSource();
        var texts = PageTexts(source);
        var expected = new[] { "Continue with email", "Email", "Enter your email address", "Password", "Enter your password",
            "Confirm password", "Confirm your password", "Done" };
        var missing = expected.Where(t => !texts.Contains(t)).Select(t => $"'{t}'").ToList();
        if (!source.Contains("content-desc=\"Back\""))
        {
            missing.Add("back button");
        }

        if (FindAll(AppiumBy.XPath("//android.widget.Button")).Count < 2)
        {
            missing.Add("show password toggles");
        }

        return missing;
    }

    /// <summary>Which fields still show their placeholder (one page-source read).</summary>
    private bool[] Empty()
    {
        var texts = PageTexts();
        return Placeholders.Select(texts.Contains).ToArray();
    }

    private AppiumElement Field(int index)
    {
        var empty = Empty();
        if (!empty[index])
        {
            // Filled fields are EditTexts in screen order; empty ones are TextViews.
            var position = Enumerable.Range(0, index).Count(i => !empty[i]);
            return FindAll(AppiumBy.XPath("//android.widget.EditText"))[position];
        }

        Find(AppiumBy.XPath($"//android.widget.TextView[@text='{Placeholders[index]}']"), 6).Click();
        return Find(AppiumBy.XPath("//android.widget.EditText[@focused='true']"), 4);
    }

    public override void Fill(string email, string password, string confirm)
    {
        Type(EmailField, email);
        Type(PasswordField, password);
        Type(ConfirmField, confirm);
        DismissKeyboardIfNeeded();
    }

    public override void Type(int field, string text, bool closeKeyboard = true)
    {
        if (text.Length == 0 && Empty()[field])
        {
            return;
        }

        var element = Field(field);
        element.Clear();
        if (text.Length > 0)
        {
            element.SendKeys(text);
        }
    }

    public override void Submit()
    {
        DismissKeyboardIfNeeded();
        Find(Done, 6).Click();
    }

    public override bool IsSubmitEnabled() => true;

    public override List<string> WaitForAlert(double timeout)
    {
        return IsVisible(Ok, timeout) ? PageTexts() : new List<string>();
    }

    public override void DismissAlert()
    {
        Find(Ok, 6).Click();
        WaitForCondition(() => !Present(Ok), 4);
    }

    public override void ToggleVisibility(int field) =>
        FindAll(AppiumBy.XPath("//android.widget.Button"))[field - 1].Click();

    public override bool IsShowing(int field, string expected) => IsPasswordFieldShowing(Field(field), expected);

    public override bool IsMasked(int field) => IsPasswordFieldMasked(Field(field));

    public override List<string> Values()
    {
        var empty = Empty();
        var fields = FindAll(AppiumBy.XPath("//android.widget.EditText"));
        var next = 0;
        return empty.Select(e => e ? "" : Attr(fields.ElementAtOrDefault(next++)!, "text") ?? "").ToList();
    }

    public override void TapBack()
    {
        DismissKeyboardIfNeeded();
        Find(AppiumBy.XPath("(//*[@content-desc='Back' or contains(@content-desc,'_button_back')])[1]"), 6).Click();
    }
}
