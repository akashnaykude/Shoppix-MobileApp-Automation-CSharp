using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// iOS Household (discovery ip/ii1-jp1). Option cards are Buttons (value "1" when selected). A person card is the header
/// StaticText ("Person 1- You", "Person 2", "Child 1") followed by a "Bin" Button (removable cards), a "Go Up" Button
/// (collapse), "Name or alias" + TextField, "Gender" + a Button showing the gender (its options open as Buttons below it),
/// then "Birth year" and "Birth month" labels followed by their two TextFields. Every card is in the tree.
/// </summary>
public sealed class HouseholdPageIos : HouseholdPage
{
    public HouseholdPageIos(AppiumDriver driver) : base(driver)
    {
    }

    public override string Person1Header => "Person 1- You";

    public override string MarkedText => "This member will be removed from your household.";

    public override string ConfirmText(int size) => $"You have {size} people in your household (including yourself). Is this correct?";

    protected override By ConfirmButton(string label) => DialogButton(label);

    protected override By NumberField(string label) =>
        AppiumBy.XPath($"//XCUIElementTypeStaticText[@name={XPathText(label)}]/following::XCUIElementTypeTextField[1]");

    protected override By InfoButton => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label == 'Household member information'");

    private static string HeaderPath(string header) => $"//XCUIElementTypeStaticText[@name={XPathText(header)}]";

    private static string GenderPath(string header) =>
        $"{HeaderPath(header)}/following::XCUIElementTypeStaticText[@name='Gender'][1]/following::XCUIElementTypeButton[1]";

    protected override By CardHeader(string header) => AppiumBy.XPath(HeaderPath(header));

    protected override By CardField(string header, PersonField field) => AppiumBy.XPath(field switch
    {
        PersonField.Name => $"{HeaderPath(header)}/following::XCUIElementTypeTextField[1]",
        PersonField.Gender => GenderPath(header),
        PersonField.BirthYear => $"{HeaderPath(header)}/following::XCUIElementTypeTextField[2]",
        _ => $"{HeaderPath(header)}/following::XCUIElementTypeTextField[3]",
    });

    protected override By CardDelete(string header) =>
        AppiumBy.XPath($"{HeaderPath(header)}/following::XCUIElementTypeButton[1][@name='Bin' or @label='Bin' or starts-with(@name,'trash')]");

    /// <summary>The Buttons after the card's gender Button up to its "Birth year" label (the open list).</summary>
    protected override List<string> OpenGenderOptions(string header)
    {
        var elements = XDocument.Parse(PageSource()).Descendants().ToList();
        var start = elements.FindIndex(e => e.Name.LocalName == "XCUIElementTypeStaticText" && Label(e) == header);
        var gender = start < 0 ? -1 : elements.FindIndex(start, e => e.Name.LocalName == "XCUIElementTypeStaticText" && Label(e) == "Gender");
        var button = gender < 0 ? -1 : elements.FindIndex(gender, e => e.Name.LocalName == "XCUIElementTypeButton");
        if (button < 0)
        {
            return new List<string>();
        }

        return elements.Skip(button + 1)
            .TakeWhile(e => !(e.Name.LocalName == "XCUIElementTypeStaticText" && Label(e) == "Birth year"))
            .Where(e => e.Name.LocalName == "XCUIElementTypeButton")
            .Select(Label).Where(l => l.Length > 0).ToList();
    }

    protected override By CardGenderOption(string header, string option) =>
        AppiumBy.XPath($"{GenderPath(header)}/following::XCUIElementTypeButton[@label={XPathText(option)} or @name={XPathText(option)}][1]");

    protected override void ToggleGenderList(string header)
    {
        CloseKeyboard();
        Find(CardField(header, PersonField.Gender), 6).Click();
        Thread.Sleep(500);
    }

    public override void ToggleCollapse(string header)
    {
        CloseKeyboard();
        RevealCard(header);
        Find(AppiumBy.XPath($"{HeaderPath(header)}/following::XCUIElementTypeButton[@label='Go Up' or @label='Go Down' or @name='Go Up' or @name='Go Down'][1]"), 6).Click();
        Thread.Sleep(500);
    }

    protected override bool RevealCard(string header)
    {
        CloseKeyboard();
        // ScrollIntoViewIos looks the header up itself (false when it is not in the tree): no separate presence check first.
        return ScrollIntoViewIos(CardHeader(header)) || Present(CardHeader(header));
    }

    protected override List<CardToken> CardTokens(string source)
    {
        var tokens = new List<CardToken>();
        var genderButtonNext = false;
        foreach (var element in XDocument.Parse(source).Descendants())
        {
            var type = element.Name.LocalName;
            var label = Label(element);
            switch (type)
            {
                case "XCUIElementTypeStaticText" when HeaderPattern.IsMatch(label):
                    tokens.Add(new CardToken(TokenKind.Header, label));
                    genderButtonNext = false;
                    break;
                case "XCUIElementTypeStaticText" when label.StartsWith("This member will be", StringComparison.Ordinal):
                    tokens.Add(new CardToken(TokenKind.Marked, label));
                    break;
                case "XCUIElementTypeStaticText" when FieldLabels.ContainsKey(label):
                    tokens.Add(new CardToken(TokenKind.Label, label));
                    genderButtonNext = label == "Gender";
                    break;
                case "XCUIElementTypeButton" when label == "Bin" || ((string?)element.Attribute("name") ?? "").StartsWith("trash", StringComparison.Ordinal):
                    tokens.Add(new CardToken(TokenKind.Delete, "Delete"));
                    break;
                case "XCUIElementTypeButton" when genderButtonNext:
                    tokens.Add(new CardToken(TokenKind.Field, label == "Select gender" ? "" : label));
                    genderButtonNext = false;
                    break;
                case "XCUIElementTypeTextField":
                    var value = ((string?)element.Attribute("value") ?? "").Trim();
                    var placeholder = ((string?)element.Attribute("placeholderValue") ?? "").Trim();
                    tokens.Add(new CardToken(TokenKind.Field, value == placeholder ? "" : value, (string?)element.Attribute("enabled") == "true"));
                    break;
            }
        }

        return tokens;
    }

    private static string Label(XElement element) => ((string?)element.Attribute("label") ?? (string?)element.Attribute("name") ?? "").Trim();

    // ---------- Ethnicity ----------

    // The question label, not a text inside a button: a picked group such as "Other ethnic groups" also contains "ethnic
    // group", and the Button after it is the bottom Back (run dm_ios_hh5 went back to the main shopper question).
    private static string QuestionPath(bool background) => background
        ? "//XCUIElementTypeStaticText[contains(@name,'background best describes') and not(ancestor::XCUIElementTypeButton)]"
        : "//XCUIElementTypeStaticText[contains(@name,'ethnic group') and not(ancestor::XCUIElementTypeButton)]";

    protected override By EthnicityDropdown(bool background) => AppiumBy.XPath($"{QuestionPath(background)}/following::XCUIElementTypeButton[1]");

    protected override string EthnicityValue(bool background)
    {
        CloseKeyboard();
        var button = FindAll(EthnicityDropdown(background)).FirstOrDefault();
        var label = button is null ? "" : (Attr(button, "label") ?? "").Trim();
        return label.StartsWith("Select ethnicity", StringComparison.Ordinal) ? "" : label;
    }

    /// <summary>The Buttons after the dropdown up to the next text or the bottom Back (the open list).</summary>
    protected override List<string> OpenEthnicityOptions(bool background)
    {
        var elements = XDocument.Parse(PageSource()).Descendants().ToList();
        var marker = background ? "background best describes" : "ethnic group";
        var question = elements.FindIndex(e => e.Name.LocalName == "XCUIElementTypeStaticText" && Label(e).Contains(marker, StringComparison.Ordinal));
        var dropdown = question < 0 ? -1 : elements.FindIndex(question, e => e.Name.LocalName == "XCUIElementTypeButton");
        if (dropdown < 0)
        {
            return new List<string>();
        }

        return elements.Skip(dropdown + 1)
            .TakeWhile(e => !(e.Name.LocalName == "XCUIElementTypeStaticText" && !InsideButton(e))
                && !(e.Name.LocalName == "XCUIElementTypeButton" && Label(e) == "Back"))
            .Where(e => e.Name.LocalName == "XCUIElementTypeButton")
            .Select(Label).Where(l => l.Length > 0).ToList();
    }

    // A Button's own text is a StaticText inside it.
    private static bool InsideButton(XElement element) => element.Ancestors().Any(a => a.Name.LocalName == "XCUIElementTypeButton");

    protected override By EthnicityOption(bool background, string option) =>
        AppiumBy.XPath($"{QuestionPath(background)}/following::XCUIElementTypeButton[1]/following::XCUIElementTypeButton[@label={XPathText(option)} or @name={XPathText(option)}][1]");
}
