using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS menu (artifacts/discovery/mi/i07-i08). The two switches carry no label (value "1" / "0"), so each is matched
/// to the label it sits next to. With notifications refused by iOS, App Notifications shows off and tapping it shows
/// the app's "Settings permissions needed" dialog (mi/i09).
/// </summary>
public sealed class MenuPageIos : MenuPage
{
    public MenuPageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override By BackButton => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label == 'Back'");

    protected override By NotificationPermissionDialog => new ByIosNSPredicate(
        "type == 'XCUIElementTypeStaticText' AND label == 'Settings permissions needed'");

    protected override By NotificationDialogCancel => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label == 'Cancel'");

    protected override AppiumElement? ToggleElement(MenuToggle toggle, bool reveal = true)
    {
        if (reveal)
        {
            Reveal(ToggleLabel[toggle]);
        }

        // The switches carry no label: the one nearest the label (by Y) is the toggle. The lookup order of the switches
        // is not their screen order (menu_ios_bs_run5), and one rect call per element (Y only) keeps it ~1s.
        var label = FindAll(new ByIosNSPredicate(
            $"type == 'XCUIElementTypeStaticText' AND label == '{ToggleLabel[toggle]}'")).FirstOrDefault();
        if (label is null)
        {
            return null;
        }

        var labelY = label.Location.Y;
        return FindAll(new ByIosNSPredicate("type == 'XCUIElementTypeSwitch'"))
            .OrderBy(s => Math.Abs(s.Location.Y - labelY))
            .FirstOrDefault();
    }

    protected override bool IsOnElement(AppiumElement toggle) => Attr(toggle, "value") == "1";

    public override List<string> MissingNotificationDialogButtons() =>
        new[] { "Open Settings", "Cancel" }
            .Where(b => !Present(new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label == '{b}'")))
            .ToList();
}
