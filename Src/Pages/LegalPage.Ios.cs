using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS Terms / Privacy (WKWebView, artifacts/discovery/mi/i13-i15). The version selector is a web select element
/// (value "V3.0 23 September 2025"); iOS 26 shows its options as a menu of buttons, newest first
/// (artifacts/discovery/pi/p02_after_select_click).
/// </summary>
public sealed class LegalPageIos : LegalPage
{
    public LegalPageIos(AppiumDriver driver, LegalDocument document) : base(driver, document)
    {
    }

    protected override By BackButton => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label == 'Back'");

    protected override By VersionSelector => new ByIosNSPredicate("type == 'XCUIElementTypeOther' AND value BEGINSWITH 'V'");

    protected override By ShoppixLink => new ByIosNSPredicate("type == 'XCUIElementTypeLink' AND label == 'Shoppix'");

    private static readonly By VersionOptions = new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND label MATCHES 'V[0-9]+(\\\\.[0-9]+)? .*'");

    public override string SelectedVersion() => FindAll(VersionSelector).Select(e => Attr(e, "value") ?? "").FirstOrDefault() ?? "";

    public override string SelectOlderVersion()
    {
        var selected = SelectedVersion();
        FindClickable(VersionSelector, 8).Click();
        if (!IsVisible(VersionOptions, 6))
        {
            return "";
        }

        var options = FindAll(VersionOptions).ToList();
        var labels = options.Select(o => Attr(o, "label") ?? "").ToList();
        var older = labels.IndexOf(selected) + 1;
        if (older <= 0 || older >= options.Count)
        {
            older = options.Count > 1 ? 1 : -1;
        }

        if (older < 0)
        {
            return "";
        }

        options[older].Click();
        Thread.Sleep(500);
        return labels[older];
    }
}
