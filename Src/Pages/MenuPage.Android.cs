using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Android menu (Compose, artifacts/discovery/ma/m04-m05). Each toggle is a checkable View next to its label in the
/// same row; rows below the screen are not in the tree until scrolled to.
/// </summary>
public sealed class MenuPageAndroid : MenuPage
{
    public MenuPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    // Android 14.0.0 (1798445344) names it "settings_button_back"; older builds "Back".
    protected override By BackButton => AppiumBy.AndroidUIAutomator(
        "new UiSelector().className(\"android.widget.ImageView\").descriptionMatches(\"Back|settings_button_back\")");

    // Android's own runtime permission dialog (permission controller).
    protected override By NotificationPermissionDialog => AppiumBy.AndroidUIAutomator(
        "new UiSelector().packageNameMatches(\".*permissioncontroller\").textContains(\"notifications\")");

    protected override By NotificationDialogCancel => AppiumBy.XPath(
        "//*[contains(@package,'permissioncontroller') and (@text=\"Don't allow\" or @text=\"Don\u2019t allow\")]");

    private static By ToggleLocator(MenuToggle toggle) => AppiumBy.XPath(
        $"//android.view.View[@checkable='true'][../android.widget.TextView[@text='{ToggleLabel[toggle]}']]");

    protected override AppiumElement? ToggleElement(MenuToggle toggle, bool reveal = true)
    {
        if (reveal)
        {
            Reveal(ToggleLabel[toggle]);
        }

        return FindAll(ToggleLocator(toggle)).FirstOrDefault();
    }

    protected override bool IsOnElement(AppiumElement toggle) => AttrLower(toggle, "checked") == "true";

    public override List<string> MissingNotificationDialogButtons() =>
        Present(NotificationDialogCancel) ? new List<string>() : new List<string> { "Don't allow" };
}
