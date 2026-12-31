using System.Text.RegularExpressions;
using System.Xml.Linq;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// iOS 13.0.0 (261209114313), iPhone 17 BrowserStack (discovery ui/i04, i28, 29/12/2026): the popup's texts and Buttons
/// ("Let’s check!", "Remind me later") are visible="true" while Home stays in the tree with visible="false". The question
/// mark picture is not in the tree (checked on the screenshot only).
/// </summary>
public sealed class UpdateReminderPopupIos : UpdateReminderPopup
{
    public UpdateReminderPopupIos(AppiumDriver driver) : base(driver)
    {
    }

    public override Shown? ReadFrom(string source)
    {
        var visible = XDocument.Parse(source).Descendants()
            .Where(n => (string?)n.Attribute("visible") == "true").ToList();
        string? Label(Func<string, bool> match) => visible
            .Where(n => n.Name.LocalName == "XCUIElementTypeStaticText")
            .Select(n => (string?)n.Attribute("label") ?? "").FirstOrDefault(match);

        if (Label(l => l.StartsWith("Have you updated your profile", StringComparison.Ordinal)) is not { } title)
        {
            return null;
        }

        var buttons = visible.Where(n => n.Name.LocalName == "XCUIElementTypeButton")
            .Select(n => (string?)n.Attribute("label") ?? "")
            .Where(l => l is LetsCheck or RemindLater).ToList();
        return new Shown(title, Label(l => l.StartsWith("Take a quick moment", StringComparison.Ordinal)) ?? "", buttons, null);
    }

    protected override void TapButton(string label) =>
        FindClickable(new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label == {PredicateLiteral(label)}"), 5).Click();

    // Home (its menu button stays in the tree under the popup) or the popup.
    protected override bool IsHomeOrPopup(string source) =>
        source.Contains("name=\"line.3.horizontal\"", StringComparison.Ordinal) ||
        Regex.IsMatch(source, "label=\"Have you updated your profile");

    // Home's menu button is visible="false" under the popup and under a pushed screen: Home or the popup over it.
    protected override bool IsHomeShown(string source) =>
        Regex.IsMatch(source, "name=\"line\\.3\\.horizontal\"[^>]*visible=\"true\"") || ReadFrom(source) is not null;
}
