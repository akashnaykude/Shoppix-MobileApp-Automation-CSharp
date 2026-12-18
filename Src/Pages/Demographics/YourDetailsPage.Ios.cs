using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// iOS Your details (discovery ip/i10-ii0): each field is the first TextField after its label StaticText ("Gender" is a
/// Button named after its value); off-screen fields stay in the tree. A postcode opens "Select your address" (search field,
/// "N addresses found", one Button per address); picking one fills Address Line 1 and Line 4. The top "Back" and the
/// bottom "Back" are both Buttons named Back; the keyboard toolbar also has a "Done".
/// </summary>
public sealed class YourDetailsPageIos : YourDetailsPage
{
    public YourDetailsPageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override By FieldLocator(DetailField field) => field == DetailField.Gender
        ? AppiumBy.XPath("//XCUIElementTypeStaticText[@name='Gender']/following::XCUIElementTypeButton[1]")
        : AppiumBy.XPath($"//XCUIElementTypeStaticText[@name='{Labels[field]}']/following::XCUIElementTypeTextField[1]");

    protected override By LabelLocator(string label) =>
        new ByIosNSPredicate($"type == 'XCUIElementTypeStaticText' AND label == {PredicateLiteral(label)}");

    protected override By StarLocator => new ByIosNSPredicate("type == 'XCUIElementTypeStaticText' AND label == '*'");

    protected override By GenderOptionLocator(string option) =>
        new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label == {PredicateLiteral(option)}");

    /// <summary>
    /// The masked date is emptied with delete key presses like a user does: XCUITest Clear() empties the field without
    /// the app noticing, which kept the old date and saved it on Done (the "empty date of birth is saved" finding of
    /// 11/12/2026 came from Clear()).
    /// </summary>
    protected override void TypeDate(AppiumElement field, string digits, bool focused)
    {
        if (!focused)
        {
            // Tapped at its right end so the cursor is after the last digit and every delete removes one.
            var rect = field.Rect;
            TapXy(rect.Right - 6, rect.Y + rect.Height / 2);
        }

        field.SendKeys(new string('\b', 12) + digits);
    }

    protected override string GenderValue(AppiumElement field) => Attr(field, "label") ?? "";

    /// <summary>
    /// All values from one page source: off-screen fields stay in the iOS tree, each field follows its label (Gender is
    /// the Button after it). Falls back to reading field by field when a label is missing.
    /// </summary>
    public override Dictionary<DetailField, string> Values()
    {
        CloseKeyboard();
        var nodes = FormNodes();
        var values = new Dictionary<DetailField, string>();
        foreach (var field in Enum.GetValues<DetailField>())
        {
            var label = nodes.FindIndex(n => n.Name.LocalName == "XCUIElementTypeStaticText" && (string?)n.Attribute("name") == Labels[field]);
            var kind = field == DetailField.Gender ? "XCUIElementTypeButton" : "XCUIElementTypeTextField";
            var node = label < 0 ? null : nodes.Skip(label + 1).FirstOrDefault(n => n.Name.LocalName == kind);
            if (node is null)
            {
                return base.Values();
            }

            var value = field == DetailField.Gender
                ? (string?)node.Attribute("label") ?? (string?)node.Attribute("name") ?? ""
                : (string?)node.Attribute("value") ?? "";
            var placeholder = (string?)node.Attribute("placeholderValue") ?? "";
            values[field] = (placeholder.Length > 0 && value == placeholder) || Same(value, Placeholders[field]) ? "" : value;
        }

        return values;
    }

    /// <summary>All placeholders from one page source: an empty field's value is its placeholder (Gender: its label).</summary>
    public override List<string> MissingPlaceholders()
    {
        CloseKeyboard();
        var nodes = FormNodes();
        var missing = new List<string>();
        foreach (var field in Enum.GetValues<DetailField>())
        {
            var label = nodes.FindIndex(n => n.Name.LocalName == "XCUIElementTypeStaticText" && NodeName(n) == Labels[field]);
            var kind = field == DetailField.Gender ? "XCUIElementTypeButton" : "XCUIElementTypeTextField";
            var node = label < 0 ? null : nodes.Skip(label + 1).FirstOrDefault(n => n.Name.LocalName == kind);
            if (node is null)
            {
                return base.MissingPlaceholders();
            }

            var shown = (string?)node.Attribute(field == DetailField.Gender ? "label" : "value") ?? "";
            if (!Same(shown, Placeholders[field]))
            {
                missing.Add(Placeholders[field]);
            }
        }

        return missing;
    }

    /// <summary>Texts, text fields and buttons of the form in document (top to bottom) order.</summary>
    private List<XElement> FormNodes() =>
        XDocument.Parse(PageSource()).Descendants()
            .Where(e => e.Name.LocalName is "XCUIElementTypeStaticText" or "XCUIElementTypeTextField" or "XCUIElementTypeButton")
            .ToList();

    private static string? NodeName(XElement node) => (string?)node.Attribute("name");

    /// <summary>The whole form is in the iOS tree: the labels are read from one page source, no scrolling.</summary>
    public override List<string> LabelsInOrder()
    {
        CloseKeyboard();
        return FormNodes().Where(n => n.Name.LocalName == "XCUIElementTypeStaticText")
            .Select(NodeName).OfType<string>().Where(t => Labels.Values.Contains(t)).Distinct().ToList();
    }

    /// <summary>A mandatory label is directly followed by a "*" text (discovery ip/z4).</summary>
    public override Dictionary<DetailField, bool> MandatoryMarks()
    {
        CloseKeyboard();
        var nodes = FormNodes();
        var marks = new Dictionary<DetailField, bool>();
        foreach (var field in Enum.GetValues<DetailField>())
        {
            var label = nodes.FindIndex(n => n.Name.LocalName == "XCUIElementTypeStaticText" && NodeName(n) == Labels[field]);
            if (label < 0)
            {
                return base.MandatoryMarks();
            }

            marks[field] = label + 1 < nodes.Count && nodes[label + 1].Name.LocalName == "XCUIElementTypeStaticText" &&
                NodeName(nodes[label + 1]) == "*";
        }

        return marks;
    }

    private static readonly By AddressListTitle = new ByIosNSPredicate("type == 'XCUIElementTypeStaticText' AND label == 'Select your address'");

    public override bool AddressListShown(double timeout = 0) => WaitForCondition(() => Present(AddressListTitle), timeout);

    public override string PickFirstAddress()
    {
        if (!AddressListShown(3))
        {
            return "";
        }

        // Address rows are Buttons named "<street>, <town postcode>"; Back and Close are the other Buttons.
        var row = FindAll(new ByIosNSPredicate(
                "type == 'XCUIElementTypeButton' AND label CONTAINS ',' AND visible == 1"))
            .FirstOrDefault();
        if (row is null)
        {
            return "";
        }

        var text = Attr(row, "label") ?? "";
        row.Click();
        WaitForCondition(() => !AddressListShown(), 4);
        return text;
    }

    public override void CloseAddressList()
    {
        if (AddressListShown())
        {
            IosTapNavBack();
            WaitForCondition(() => !AddressListShown(), 4);
        }
    }
}
