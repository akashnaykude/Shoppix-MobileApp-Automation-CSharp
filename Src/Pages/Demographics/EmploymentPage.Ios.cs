using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// iOS Employment (discovery ip/iz0, ja0, jd0): a text question is a search-style TextField (with "Search" image and
/// "Close" button) that lists suggestions as Buttons below it; the keyboard toolbar has Done.
/// </summary>
public sealed class EmploymentPageIos : EmploymentPage
{
    public EmploymentPageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override By TextField => AppiumBy.XPath("//XCUIElementTypeTextField");

    protected override string PlaceholderOf(AppiumElement field) => FieldValue(field).Length > 0 ? "" : Attr(field, "placeholderValue") ?? "";
}
