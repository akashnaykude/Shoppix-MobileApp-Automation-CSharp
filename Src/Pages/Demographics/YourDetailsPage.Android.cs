using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Interactions;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// Android Your details (Compose, discovery dp/y01-y53): each field is the EditText right after its label TextView (an
/// empty field has text="" and its placeholder as a child TextView); "*" is a TextView after the label. Fields from
/// Postcode down are only in the tree once scrolled to. The date field masks DD/MM/YYYY, so its digits are sent as keys.
/// Back / Done are TextViews inside clickable Views whose enabled state counts.
/// </summary>
public sealed class YourDetailsPageAndroid : YourDetailsPage
{
    public YourDetailsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override By FieldLocator(DetailField field) => AppiumBy.XPath(
        $"//android.widget.TextView[@text='{Labels[field]}']/following-sibling::android.widget.EditText[1]");

    protected override By LabelLocator(string label) => AppiumBy.XPath($"//android.widget.TextView[@text='{label}'][following-sibling::android.widget.EditText]");

    protected override By StarLocator => AppiumBy.XPath("//android.widget.TextView[@text='*']");

    protected override By GenderOptionLocator(string option) => AppiumBy.XPath($"//android.widget.TextView[@text='{option}']");

    protected override void TypeDate(AppiumElement field, string digits, bool focused)
    {
        field.Click();
        field.Clear();
        if (digits.Length > 0)
        {
            new Actions(Driver).SendKeys(digits).Perform();
        }
    }

    protected override string GenderValue(AppiumElement field) => field.Text ?? "";

    /// <summary>
    /// Every field's value and "*" mark from page sources instead of field by field (~6 s a read on the device, run
    /// dm_and_yd1): the screen in view is read first, then the form is swiped towards the missing fields (Postcode and
    /// below are only in the tree once scrolled to). Falls back to reading field by field when a field is not found.
    /// </summary>
    private Dictionary<DetailField, (string Value, bool Starred)>? ReadForm()
    {
        CloseKeyboard();
        var all = Enum.GetValues<DetailField>();
        var form = new Dictionary<DetailField, (string, bool)>();
        var source = PageSource();
        for (var pass = 0; pass < 4; pass++)
        {
            var found = ParseForm(source);
            foreach (var (field, entry) in found)
            {
                form.TryAdd(field, entry);
            }

            var missing = all.Where(f => !form.ContainsKey(f)).ToList();
            if (missing.Count == 0)
            {
                return form;
            }

            if (found.Count > 0 && (int)missing[0] < found.Keys.Min(f => (int)f))
            {
                FastSwipeDown();
            }
            else
            {
                FastSwipeUp();
            }

            source = SettledSource();
        }

        return null;
    }

    /// <summary>The page source once two reads in a row are the same (the swipe has stopped; at most ~1 s).</summary>
    private string SettledSource()
    {
        var previous = PageSource();
        for (var i = 0; i < 6; i++)
        {
            Thread.Sleep(100);
            var now = PageSource();
            if (now == previous)
            {
                return now;
            }

            previous = now;
        }

        return previous;
    }

    /// <summary>
    /// Fields whose label and EditText are both in this source (discovery dp/y01, y31): the EditText is the first one
    /// after the label with no other label in between; "*" is the text right after the label.
    /// </summary>
    private static Dictionary<DetailField, (string Value, bool Starred)> ParseForm(string source)
    {
        var nodes = XDocument.Parse(source).Descendants()
            .Where(e => e.Name.LocalName is "android.widget.TextView" or "android.widget.EditText")
            .ToList();
        var labels = Labels.Values.ToHashSet();
        var found = new Dictionary<DetailField, (string, bool)>();
        foreach (var field in Enum.GetValues<DetailField>())
        {
            var label = nodes.FindIndex(n => n.Name.LocalName == "android.widget.TextView" && (string?)n.Attribute("text") == Labels[field]);
            if (label < 0)
            {
                continue;
            }

            for (var i = label + 1; i < nodes.Count; i++)
            {
                if (nodes[i].Name.LocalName == "android.widget.EditText")
                {
                    var value = (string?)nodes[i].Attribute("text") ?? "";
                    var starred = (string?)nodes[label + 1].Attribute("text") == "*";
                    found[field] = (Same(value, Placeholders[field]) ? "" : value, starred);
                    break;
                }

                if (labels.Contains((string?)nodes[i].Attribute("text") ?? ""))
                {
                    break;
                }
            }
        }

        return found;
    }

    public override Dictionary<DetailField, string> Values() =>
        ReadForm()?.ToDictionary(f => f.Key, f => f.Value.Value) ?? base.Values();

    public override Dictionary<DetailField, bool> MandatoryMarks() =>
        ReadForm()?.ToDictionary(f => f.Key, f => f.Value.Starred) ?? base.MandatoryMarks();
}
