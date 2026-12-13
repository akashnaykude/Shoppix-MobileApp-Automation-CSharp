using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// iOS My Profile (discovery ip/i08, jj2): an open card is a Button named "&lt;Title&gt;, &lt;status&gt;"; a locked card has
/// only its texts (no Button). Lookups by accessibility id fail here, so predicates on the name are used.
/// </summary>
public sealed class MyProfilePageIos : MyProfilePage
{
    public MyProfilePageIos(AppiumDriver driver) : base(driver)
    {
    }

    private static By CardButton(string section) => new ByIosNSPredicate(
        $"type == 'XCUIElementTypeButton' AND name BEGINSWITH {PredicateLiteral(section + ",")}");

    protected override bool IsCardEnabled(string section) =>
        FindAll(CardButton(section)).Any(b => AttrLower(b, "enabled") == "true");

    protected override void TapCard(string section)
    {
        var button = FindAll(CardButton(section)).FirstOrDefault();
        if (button is not null)
        {
            button.Click();
            return;
        }

        // Locked: tap the title the way a user would.
        var title = Find(ByText(section), 8);
        TapXy(title.Location.X + title.Size.Width / 2, title.Location.Y + title.Size.Height / 2);
    }

    protected override By PrivacyLinkLocator => new ByIosNSPredicate(
        $"type == 'XCUIElementTypeButton' AND label == {PredicateLiteral(PrivacyLink)}");

    public override void TapBack()
    {
        IosTapNavBack();
        Thread.Sleep(800);
    }
}
