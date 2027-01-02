using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android "Email for notifications" (artifacts/discovery/cwe c56-c63): email TextViews next to RadioButtons.</summary>
public sealed class EmailForNotificationsPageAndroid : EmailForNotificationsPage
{
    public EmailForNotificationsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    public override bool IsDisplayed(double timeout = 8) => IsVisible(
        AppiumBy.XPath($"//android.widget.TextView[@text='{Description}']"), timeout);

    public override List<string> MissingContent()
    {
        var source = PageSource();
        var texts = PageTexts(source);
        var missing = new List<string>();
        if (texts.Count(t => t == "Email for notifications") < 2)
        {
            missing.Add("title and heading 'Email for notifications'");
        }

        missing.AddRange(new[] { Description, "Continue" }.Where(t => !texts.Contains(t)).Select(t => $"'{t}'"));
        if (!source.Contains("content-desc=\"Back\""))
        {
            missing.Add("back button");
        }

        return missing;
    }

    public override List<Option> Options()
    {
        var source = PageSource();
        var emails = PageTexts(source).Where(t => t.Contains('@') && !t.Contains(' ')).ToList();
        var radios = System.Text.RegularExpressions.Regex.Matches(source, "<android.widget.RadioButton[^>]*checked=\"(\\w+)\"")
            .Select(m => m.Groups[1].Value == "true").ToList();
        return emails.Select((e, i) => new Option(e, i < radios.Count && radios[i])).ToList();
    }

    public override void Choose(string email) => Find(AppiumBy.XPath($"//android.widget.TextView[@text='{email}']"), 6).Click();

    public override void TapContinue() => Find(AppiumBy.XPath("//android.widget.TextView[@text='Continue']"), 6).Click();

    public override List<string> WaitForConfirmation(double timeout = 6) =>
        IsVisible(AppiumBy.XPath("//android.widget.TextView[@text='OK']"), timeout) ? PageTexts() : new List<string>();

    public override void Confirm(bool yes)
    {
        var button = AppiumBy.XPath($"//android.widget.TextView[@text='{(yes ? "OK" : "Cancel")}']");
        Find(button, 6).Click();
        WaitForCondition(() => !Present(button), 6);
    }

    public override void TapBack() => Find(AppiumBy.XPath("(//*[@content-desc='Back' or contains(@content-desc,'_button_back')])[1]"), 6).Click();
}
