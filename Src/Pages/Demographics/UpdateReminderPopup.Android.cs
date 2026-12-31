using System.Xml.Linq;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// Android 14.0.0 (1798445344) (discovery ut/t04, t14_5, t21_*): a dialog View "dialog_pet_trigger" (Household:
/// "dialog_baby_trigger") with ivLogo, tv_title, tv_sub_title and the Buttons btn_Profile ("Let's check!") and btn_later
/// ("Remind me later", gone from 5 dismissals).
/// </summary>
public sealed class UpdateReminderPopupAndroid : UpdateReminderPopup
{
    public UpdateReminderPopupAndroid(AppiumDriver driver) : base(driver)
    {
    }

    private static readonly Dictionary<string, string> ButtonIds = new()
    {
        [LetsCheck] = "btn_Profile",
        [RemindLater] = "btn_later",
    };

    public override Shown? ReadFrom(string source)
    {
        var nodes = XDocument.Parse(source).Descendants().ToList();
        string? IdText(string id) => (string?)nodes.FirstOrDefault(n => ((string?)n.Attribute("resource-id") ?? "").EndsWith($":id/{id}", StringComparison.Ordinal))?.Attribute("text");

        if (!nodes.Any(n => ((string?)n.Attribute("resource-id") ?? "").EndsWith("_trigger", StringComparison.Ordinal)) || IdText("tv_title") is not { } title)
        {
            return null;
        }

        var buttons = nodes.Where(n => n.Name.LocalName == "android.widget.Button" && ButtonIds.ContainsValue(Id(n)))
            .Select(n => (string?)n.Attribute("text") ?? "").ToList();
        return new Shown(title, IdText("tv_sub_title") ?? "", buttons, nodes.Any(n => Id(n) == "ivLogo"));
    }

    private static string Id(XElement node) => ((string?)node.Attribute("resource-id") ?? "").Split(":id/").Last();

    protected override bool IsHomeOrPopup(string source) =>
        source.Contains(":id/menu_action_setting\"", StringComparison.Ordinal) || source.Contains("_trigger\"", StringComparison.Ordinal);

    // While the popup shows the tree holds only the dialog (ut/t04): Home is the popup's background then.
    protected override bool IsHomeShown(string source) => IsHomeOrPopup(source);

    protected override void TapButton(string label) =>
        FindClickable(AppiumBy.XPath($"//android.widget.Button[contains(@resource-id, ':id/{ButtonIds[label]}')]"), 5).Click();
}
