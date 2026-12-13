using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// Android Employment (discovery dp/e_q6_top, e_q9_top, e23, B25): a text question has one EditText; while it is empty its
/// placeholder ("Enter occupation...") is a TextView inside it. Typing the company type lists suggestions below the field.
/// </summary>
public sealed class EmploymentPageAndroid : EmploymentPage
{
    public EmploymentPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By TextField => AppiumBy.XPath("//android.widget.EditText");

    protected override string PlaceholderOf(AppiumElement field)
    {
        if ((Attr(field, "text") ?? "").Length > 0)
        {
            return "";
        }

        var hint = field.FindElements(AppiumBy.XPath(".//android.widget.TextView")).FirstOrDefault();
        return hint is null ? "" : Attr((AppiumElement)hint, "text") ?? "";
    }
}
