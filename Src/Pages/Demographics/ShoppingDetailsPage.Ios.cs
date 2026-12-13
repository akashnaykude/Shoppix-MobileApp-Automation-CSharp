using System.Xml.Linq;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// iOS Shopping details (discovery ip/ji0): each option is a StaticText after its check box, a small Button labelled
/// "Square" (not picked) or "Selected" (value 1, picked). Every option is in the tree.
/// </summary>
public sealed class ShoppingDetailsPageIos : ShoppingDetailsPage
{
    public ShoppingDetailsPageIos(AppiumDriver driver) : base(driver)
    {
    }

    public override (List<string> Options, List<string> Picked) Cards()
    {
        CloseKeyboard();
        var options = new List<string>();
        var picked = new List<string>();
        var checkedBox = (bool?)null;
        foreach (var element in XDocument.Parse(PageSource()).Descendants())
        {
            var type = element.Name.LocalName;
            var name = ((string?)element.Attribute("name") ?? "").Trim();
            // The check box label is "Square" / "Selected"; its name is the label (Appium 1) or the SF symbol name
            // ("square" / "checkmark.square.fill", Appium 2.19 run dm_ios_sd1).
            var label = ((string?)element.Attribute("label") ?? "").Trim();
            if (type == "XCUIElementTypeButton" && label is "Square" or "Selected")
            {
                checkedBox = label == "Selected" || (string?)element.Attribute("value") == "1";
            }
            else if (type == "XCUIElementTypeStaticText" && checkedBox is { } isPicked)
            {
                options.Add(name);
                if (isPicked)
                {
                    picked.Add(name);
                }

                checkedBox = null;
            }
        }

        return (options, picked);
    }

    public override void Toggle(string option)
    {
        CloseKeyboard();
        var box = AppiumBy.XPath($"//XCUIElementTypeStaticText[@name={XPathText(option)}]/preceding-sibling::XCUIElementTypeButton[1]");
        ScrollIntoViewIos(box);
        // A tap made while the list still scrolled was lost (run dm_ios_sd2: Tesco stayed unticked): the box label
        // ("Square" / "Selected") must change, else it is tapped once more (was a fixed 300 ms sleep).
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var element = Find(box, 6);
            var before = Attr(element, "label");
            element.Click();
            if (WaitForCondition(() => FindAll(box).FirstOrDefault() is { } now && Attr(now, "label") != before, 2))
            {
                return;
            }
        }
    }
}
