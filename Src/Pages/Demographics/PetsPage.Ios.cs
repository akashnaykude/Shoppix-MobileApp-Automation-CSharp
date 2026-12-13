using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// iOS Pets (discovery ip/je0, jf1, jg1): a question is a StaticText followed by its field: a number is a TextField with
/// "Go Up" / "Go Down" Buttons; a list is a Button showing the choice ("Select age" / "Select size" when none) whose options
/// open as Buttons below it (like the Household lists). Every question is in the tree.
/// </summary>
public sealed class PetsPageIos : PetsPage
{
    public PetsPageIos(AppiumDriver driver) : base(driver)
    {
    }

    private static string QuestionPath(string question) => $"//XCUIElementTypeStaticText[@name={XPathText(question)}]";

    private static string ListButtonPath(string question) => $"{QuestionPath(question)}/following::XCUIElementTypeButton[1]";

    private static readonly HashSet<string> NotAnswers = new() { "Go Up", "Go Down", "Back", "Next", "Done" };

    protected override By NumberField(string question) => AppiumBy.XPath($"{QuestionPath(question)}/following::XCUIElementTypeTextField[1]");

    protected override By Arrow(string question, bool up) =>
        AppiumBy.XPath($"{QuestionPath(question)}/following::XCUIElementTypeButton[@label='{(up ? "Go Up" : "Go Down")}' or @name='{(up ? "Go Up" : "Go Down")}'][1]");

    protected override void PressArrow(string question, bool up) => Find(Arrow(question, up), 6).Click();

    protected override By ListField(string question) => AppiumBy.XPath(ListButtonPath(question));

    protected override string ListValue(AppiumElement field)
    {
        var label = (Attr(field, "label") ?? "").Trim();
        return label.StartsWith("Select ", StringComparison.Ordinal) ? "" : label;
    }

    protected override List<PetAnswer> ReadQuestionValues()
    {
        var found = new List<PetAnswer>();
        string? pending = null;
        foreach (var element in XDocument.Parse(PageSource()).Descendants())
        {
            var type = element.Name.LocalName;
            var label = Label(element);
            if (type == "XCUIElementTypeStaticText" && KnownQuestion(label) is { } question)
            {
                pending = found.Any(f => f.Question == question) ? null : question;
                continue;
            }

            if (pending is null)
            {
                continue;
            }

            if (type == "XCUIElementTypeTextField")
            {
                var value = ((string?)element.Attribute("value") ?? "").Trim();
                var placeholder = ((string?)element.Attribute("placeholderValue") ?? "").Trim();
                found.Add(new PetAnswer(pending, value == placeholder ? "" : value));
                pending = null;
            }
            else if (type == "XCUIElementTypeButton" && !NotAnswers.Contains(label))
            {
                found.Add(new PetAnswer(pending, label.StartsWith("Select ", StringComparison.Ordinal) ? "" : label));
                pending = null;
            }
        }

        return found;
    }

    protected override bool RevealQuestion(string question, bool roomBelow) =>
        // ScrollIntoViewIos looks the label up itself (false when it is not in the tree): no separate presence check first.
        ScrollIntoViewIos(AppiumBy.XPath(QuestionPath(question))) || Present(AppiumBy.XPath(QuestionPath(question)));

    /// <summary>The Buttons after the list Button up to the next text that is not inside a Button (the open list).</summary>
    protected override List<string> OpenListOptions(string question)
    {
        var elements = XDocument.Parse(PageSource()).Descendants().ToList();
        var start = elements.FindIndex(e => e.Name.LocalName == "XCUIElementTypeStaticText" && Same(Label(e), question));
        var button = start < 0 ? -1 : elements.FindIndex(start, e => e.Name.LocalName == "XCUIElementTypeButton");
        if (button < 0)
        {
            return new List<string>();
        }

        return elements.Skip(button + 1)
            .TakeWhile(e => !(e.Name.LocalName == "XCUIElementTypeStaticText" && !InsideButton(e))
                && !(e.Name.LocalName == "XCUIElementTypeButton" && NotAnswers.Contains(Label(e))))
            .Where(e => e.Name.LocalName == "XCUIElementTypeButton")
            .Select(Label).Where(l => l.Length > 0).ToList();
    }

    protected override bool IsListOpen(string question) => OpenListOptions(question).Count > 0;

    /// <summary>
    /// Lists are closed unless a step left one open: the list button is tapped at once and the options are read as soon as
    /// they show (was: a page source to see whether it was open, the tap, a fixed 500 ms, a page source for the options;
    /// run dm_ios_pt1). When nothing shows, the tap closed an open list: it is opened again.
    /// </summary>
    protected override List<string> OpenList(string question)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            Find(ListField(question), 6).Click();
            var options = new List<string>();
            if (WaitForCondition(() => (options = OpenListOptions(question)).Count > 0, 2))
            {
                return options;
            }
        }

        return new List<string>();
    }

    protected override bool IsOpenAfterRead(string question, List<string> options) => options.Count > 0;

    protected override void ToggleList(string question)
    {
        Find(ListField(question), 6).Click();
        Thread.Sleep(500);
    }

    protected override void TapListOption(string question, string option)
    {
        var locator = AppiumBy.XPath($"{ListButtonPath(question)}/following::XCUIElementTypeButton[@label={XPathText(option)} or @name={XPathText(option)}][1]");
        ScrollIntoViewIos(locator);
        Find(locator, 6).Click();
        Thread.Sleep(500);
    }

    private static string Label(XElement element) => ((string?)element.Attribute("label") ?? (string?)element.Attribute("name") ?? "").Trim();

    // A Button's own text is a StaticText inside it.
    private static bool InsideButton(XElement element) => element.Ancestors().Any(a => a.Name.LocalName == "XCUIElementTypeButton");
}
