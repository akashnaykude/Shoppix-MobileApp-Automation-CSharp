using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS "Email for notifications" (artifacts/discovery/cwi i35-i39): one Button per email (name = the email); the selected
/// one is only visible as a filled turquoise radio (no attribute), read from one screenshot. Confirmation "Please confirm"
/// with No / Yes.
/// </summary>
public sealed class EmailForNotificationsPageIos : EmailForNotificationsPage
{
    private static readonly By EmailButtons = AppiumBy.XPath("//XCUIElementTypeButton[contains(@label,'@')]");

    public EmailForNotificationsPageIos(AppiumDriver driver) : base(driver)
    {
    }

    public override bool IsDisplayed(double timeout = 8) => IsVisible(
        AppiumBy.XPath($"//XCUIElementTypeStaticText[@label='{Description}']"), timeout);

    public override List<string> MissingContent()
    {
        var source = PageSource();
        var missing = new List<string>();
        if (System.Text.RegularExpressions.Regex.Matches(source, "label=\"Email for notifications\"").Count < 2)
        {
            missing.Add("title and heading 'Email for notifications'");
        }

        missing.AddRange(new[] { Description, "Continue", "Back" }.Where(t => !source.Contains($"label=\"{t}\"")).Select(t => $"'{t}'"));
        return missing;
    }

    public override List<Option> Options()
    {
        var rows = FindAll(EmailButtons).OrderBy(e => e.Location.Y).ToList();
        if (rows.Count == 0)
        {
            return new List<Option>();
        }

        var image = PngImage.Decode(Driver.GetScreenshot().AsByteArray);
        var scale = (double)image.Width / Driver.Manage().Window.Size.Width;
        return rows.Select(row =>
        {
            // The radio's centre: 29 pt from the row's left edge, 18 pt from its top (i36: row y 265, radio 48,283).
            int cx = (int)((row.Location.X + 29) * scale), cy = (int)((row.Location.Y + 18) * scale);
            var turquoise = 0;
            for (var dx = -6; dx <= 6; dx += 3)
            {
                for (var dy = -6; dy <= 6; dy += 3)
                {
                    var (r, g, b) = image.Pixel(Math.Clamp(cx + dx, 0, image.Width - 1), Math.Clamp(cy + dy, 0, image.Height - 1));
                    if (r < 120 && g > 150 && b > 150)
                    {
                        turquoise++;
                    }
                }
            }

            return new Option(Attr(row, "label") ?? "", turquoise >= 5);
        }).ToList();
    }

    public override void Choose(string email) => Find(AppiumBy.XPath($"//XCUIElementTypeButton[@label='{email}']"), 6).Click();

    public override void TapContinue() => Find(AppiumBy.XPath("//XCUIElementTypeButton[@label='Continue']"), 6).Click();

    public override List<string> WaitForConfirmation(double timeout = 6) =>
        IsVisible(AppiumBy.XPath("//XCUIElementTypeButton[@label='Yes']"), timeout) ? PageTexts() : new List<string>();

    public override void Confirm(bool yes)
    {
        var button = AppiumBy.XPath($"//XCUIElementTypeButton[@label='{(yes ? "Yes" : "No")}']");
        Find(button, 6).Click();
        WaitForCondition(() => !Present(button), 6);
    }

    public override void TapBack() => IosTapNavBack();
}
