using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>iOS FAQ (artifacts/discovery/mi/i40-i45): each question is a button; "Click here" is a web link.</summary>
public sealed class FaqPageIos : FaqPage
{
    public FaqPageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override By BackButton => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label == 'Back'");

    protected override By ClickHereLink => new ByIosNSPredicate("type == 'XCUIElementTypeLink' AND label BEGINSWITH 'Click here'");

    public override int VisibleQuestionCount() =>
        FindAll(new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label ENDSWITH '?' AND visible == 1")).Count;
}
