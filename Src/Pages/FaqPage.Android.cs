using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Android FAQ (Compose, artifacts/discovery/ma/m06-m12): each question has an "Expand" / "Collapse" icon.</summary>
public sealed class FaqPageAndroid : FaqPage
{
    public FaqPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By BackButton => AppiumBy.AndroidUIAutomator("new UiSelector().className(\"android.widget.ImageView\").descriptionMatches(\"Back|.*_button_back\")");

    protected override By ClickHereLink => AppiumBy.XPath("//android.widget.TextView[@text='Click here']");

    public override int VisibleQuestionCount() =>
        FindAll(AppiumBy.XPath("//android.view.View[@content-desc='Expand' or @content-desc='Collapse']")).Count;
}
