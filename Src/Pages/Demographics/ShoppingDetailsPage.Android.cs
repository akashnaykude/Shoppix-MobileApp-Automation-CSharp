using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// Android Shopping details (discovery dp/s01_shopping, s12): every option is a clickable card spanning the width; whether
/// it is picked is only shown by its teal tick (not in the tree), so the cards are read like the choice cards of the
/// surveys. Only cards on screen are in the tree (the list is dragged until "None of them").
/// </summary>
public sealed class ShoppingDetailsPageAndroid : ShoppingDetailsPage
{
    public ShoppingDetailsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    public override (List<string> Options, List<string> Picked) Cards() => OptionsAndSelection();

    public override void Toggle(string option) => Pick(option);
}
