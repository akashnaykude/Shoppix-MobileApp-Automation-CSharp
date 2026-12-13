using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// Android My Profile (Compose, discovery dp/d07, f03): each card is a clickable View around its title and status;
/// a locked card has enabled="false". The title texts themselves are not clickable, so the card is tapped.
/// </summary>
public sealed class MyProfilePageAndroid : MyProfilePage
{
    public MyProfilePageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    private static By Card(string section) =>
        AppiumBy.XPath($"//android.view.View[@clickable='true'][android.widget.TextView[@text='{section}']]");

    protected override bool IsCardEnabled(string section)
    {
        var card = FindAll(Card(section)).FirstOrDefault();
        return card is not null && AttrLower(card, "enabled") == "true";
    }

    protected override void TapCard(string section)
    {
        var title = Find(ByText(section), 8);
        TapXy(title.Location.X + title.Size.Width / 2, title.Location.Y + title.Size.Height / 2);
    }

    public override void TapBack()
    {
        var back = FindAll(ByText("Back")).FirstOrDefault();
        if (back is not null)
        {
            TapXy(back.Location.X + back.Size.Width / 2, back.Location.Y + back.Size.Height / 2);
        }
        else
        {
            SafeBack();
        }

        Thread.Sleep(800);
    }
}
