using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// Android Household (Compose, discovery dp/h01-h70, D21-D28, B11-B17, u13-u16). A person card is a header View holding
/// "Person N" / "Person 1: You" / "Child N" (plus the "Delete" icon and, once marked, the deletion text) followed by
/// sibling fields: "Name or alias" + EditText, a View with "Gender" + EditText + Button (its list opens inside it), then
/// "Birth year" + EditText and "Birth month" + EditText. Only cards on screen are in the tree.
/// </summary>
public sealed class HouseholdPageAndroid : HouseholdPage
{
    public HouseholdPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    public override string Person1Header => "Person 1: You";

    public override string MarkedText => "This member will be deleted from your household";

    public override string ConfirmText(int size) => $"You have {size} people in your household (including yourself), is that correct?";

    protected override By ConfirmButton(string label) => ByText(label);

    protected override By NumberField(string label) =>
        AppiumBy.XPath($"//android.widget.TextView[@text={XPathText(label)}]/following-sibling::android.widget.EditText[1]");

    protected override By InfoButton => AppiumBy.XPath("//*[@content-desc='Info']");

    private static string HeaderPath(string header) => $"//android.view.View[android.widget.TextView[@text={XPathText(header)}]]";

    private static string GenderPath(string header) =>
        $"{HeaderPath(header)}/following-sibling::android.view.View[.//android.widget.TextView[@text='Gender']][1]";

    protected override By CardHeader(string header) => AppiumBy.XPath(HeaderPath(header));

    protected override By CardField(string header, PersonField field) => AppiumBy.XPath(field switch
    {
        PersonField.Name => $"{HeaderPath(header)}/following-sibling::android.widget.EditText[1]",
        PersonField.Gender => $"{GenderPath(header)}//android.widget.EditText",
        PersonField.BirthYear => $"{HeaderPath(header)}/following-sibling::android.widget.EditText[2]",
        _ => $"{HeaderPath(header)}/following-sibling::android.widget.EditText[3]",
    });

    protected override By CardDelete(string header) => AppiumBy.XPath($"{HeaderPath(header)}//android.widget.ImageView[@content-desc='Delete']");

    /// <summary>Options of the open list; a list near the end of the page opens below the screen, so the page is dragged to show the rest.</summary>
    protected override List<string> OpenGenderOptions(string header)
    {
        var options = new List<string>();
        for (var pass = 0; pass < 3; pass++)
        {
            var shown = FindAll(AppiumBy.XPath($"{GenderPath(header)}//android.view.View[@clickable='true']/android.widget.TextView"))
                .Select(e => (e.Text ?? "").Trim()).Where(t => t.Length > 0).ToList();
            var added = shown.Where(t => !options.Contains(t)).ToList();
            options.AddRange(added);
            // "Prefer not to say" ends the list (feature table): no drag to look for more.
            if ((pass > 0 && added.Count == 0) || options.Contains(LastGenderOption))
            {
                break;
            }

            // The options are found below the card header: the drag keeps it under the top bar (a 25% drag hid it on the
            // BrowserStack Galaxy S23, probe ab/h7-h9: the list then read nothing more).
            var room = DragRoom(CardHeader(header));
            if (room < ScreenSize().Height / 20)
            {
                break;
            }

            DragUp(room);
        }

        return options;
    }

    private const string LastGenderOption = "Prefer not to say";

    protected override bool GenderListOpen(string header) =>
        Present(AppiumBy.XPath($"{GenderPath(header)}//android.view.View[@clickable='true']/android.widget.TextView"));

    protected override bool EthnicityListOpen(bool background) =>
        Present(AppiumBy.XPath($"{EthnicityPath(background)}//android.view.View[@clickable='true']/android.widget.TextView"));

    protected override By CardGenderOption(string header, string option) =>
        AppiumBy.XPath($"{GenderPath(header)}//android.view.View[@clickable='true'][android.widget.TextView[@text={XPathText(option)}]]");

    protected override void ToggleGenderList(string header)
    {
        CloseKeyboard();
        Find(AppiumBy.XPath($"{GenderPath(header)}//android.widget.Button"), 6).Click();
        WaitForSettledScreen();
    }

    public override void ToggleCollapse(string header)
    {
        CloseKeyboard();
        RevealCard(header);
        var element = Find(CardHeader(header), 6);
        if (ParseBounds(Attr(element, "bounds")) is { } b)
        {
            // Left part of the header: the delete icon sits on its right.
            TapXy(b.X1 + 60, (b.Y1 + b.Y2) / 2);
        }
        else
        {
            element.Click();
        }

        // The card's fields appear or go: wait until the screen has settled (was a fixed 500 ms).
        WaitForSettledScreen();
    }

    /// <summary>Scrolls the card's header into view and drags it near the top so its fields are shown below it.</summary>
    protected override bool RevealCard(string header)
    {
        CloseKeyboard();
        var locator = CardHeader(header);
        if (!Present(locator))
        {
            ScrollQuestionToTop();
            for (var i = 0; i < 10 && !Present(locator); i++)
            {
                DragUp(ScreenSize().Height * 40 / 100);
            }
        }

        var element = FindAll(locator).FirstOrDefault();
        if (element is null || ParseBounds(Attr(element, "bounds")) is not { } b)
        {
            return false;
        }

        var height = ScreenSize().Height;
        var top = ContentTop();
        if (b.Y1 > height * 30 / 100)
        {
            DragUp(b.Y1 - top - height * 5 / 100);
        }
        else if (b.Y1 < top)
        {
            DragDown(height * 20 / 100);
        }

        return Present(locator);
    }

    protected override List<CardToken> CardTokens(string source)
    {
        var tokens = new List<CardToken>();
        foreach (var element in XDocument.Parse(source).Descendants())
        {
            var type = (string?)element.Attribute("class") ?? "";
            var text = ((string?)element.Attribute("text") ?? "").Trim();
            if (type.EndsWith("TextView", StringComparison.Ordinal))
            {
                if (HeaderPattern.IsMatch(text))
                {
                    tokens.Add(new CardToken(TokenKind.Header, text));
                }
                else if (text.StartsWith("This member will be", StringComparison.Ordinal))
                {
                    tokens.Add(new CardToken(TokenKind.Marked, text));
                }
                else if (FieldLabels.ContainsKey(text))
                {
                    tokens.Add(new CardToken(TokenKind.Label, text));
                }
            }
            else if (type.EndsWith("ImageView", StringComparison.Ordinal) && (string?)element.Attribute("content-desc") == "Delete")
            {
                tokens.Add(new CardToken(TokenKind.Delete, "Delete"));
            }
            else if (type.EndsWith("EditText", StringComparison.Ordinal))
            {
                tokens.Add(new CardToken(TokenKind.Field, text, (string?)element.Attribute("enabled") == "true"));
            }
        }

        return tokens;
    }

    // ---------- Ethnicity ----------

    private static string EthnicityPath(bool background) => background
        ? "//android.view.View[android.widget.TextView[contains(@text,'background best describes')]]"
        : "//android.view.View[android.widget.TextView[contains(@text,'ethnic group')]]";

    private static By EthnicityQuestionLabel(bool background) => AppiumBy.XPath(background
        ? "//android.widget.TextView[contains(@text,'background best describes')]"
        : "//android.widget.TextView[contains(@text,'ethnic group')]");

    /// <summary>
    /// How far the page can be dragged up with <paramref name="anchor"/> (the label a list is found by) still below the
    /// top bar: lists are found through their question or card header, and a fixed drag hid it behind the bar on the
    /// BrowserStack Galaxy S23 (probe ab/h7-h9, run dm_abs_hh3: the list then showed nothing). At most a quarter screen.
    /// </summary>
    private int DragRoom(By anchor)
    {
        var height = ScreenSize().Height;
        var top = FindAll(anchor).Select(e => ParseBounds(Attr(e, "bounds"))).FirstOrDefault(b => b is not null);
        return top is { } t ? Math.Min(height * 25 / 100, t.Y1 - ContentTop() - height / 50) : height * 25 / 100;
    }

    protected override void DragForEthnicityOption(bool background)
    {
        var room = DragRoom(EthnicityQuestionLabel(background));
        if (room > ScreenSize().Height / 20)
        {
            DragUp(room);
        }
    }

    protected override By EthnicityDropdown(bool background) => AppiumBy.XPath($"{EthnicityPath(background)}//android.widget.Button");

    protected override string EthnicityValue(bool background)
    {
        CloseKeyboard();
        var field = FindAll(AppiumBy.XPath($"{EthnicityPath(background)}//android.widget.EditText")).FirstOrDefault();
        return field is null ? "" : (field.Text ?? "").Trim();
    }

    /// <summary>
    /// Options of the open list (it opens inside the page, which is dragged to show the rest). The scan stops at the last
    /// option of a list ("I would prefer not to answer" for the groups, "Any other ... background" for the backgrounds,
    /// feature table), else when a drag shows nothing new.
    /// </summary>
    protected override List<string> OpenEthnicityOptions(bool background)
    {
        var options = new List<string>();
        var previous = "";
        var dragged = false;
        for (var pass = 0; pass < 4; pass++)
        {
            var shown = FindAll(AppiumBy.XPath($"{EthnicityPath(background)}//android.view.View[@clickable='true']/android.widget.TextView"))
                .Select(e => (e.Text ?? "").Trim()).Where(t => t.Length > 0).ToList();
            options.AddRange(shown.Where(t => !options.Contains(t)));
            var key = string.Join("|", shown);
            var last = options.LastOrDefault() ?? "";
            if (key == previous || last == "I would prefer not to answer" ||
                (background && last.StartsWith("Any other", StringComparison.Ordinal)))
            {
                break;
            }

            previous = key;
            var room = DragRoom(EthnicityQuestionLabel(background));
            if (room < ScreenSize().Height / 20)
            {
                break;
            }

            DragUp(room);
            dragged = true;
        }

        if (dragged)
        {
            ScrollQuestionToTop();
        }

        return options;
    }

    protected override By EthnicityOption(bool background, string option) =>
        AppiumBy.XPath($"{EthnicityPath(background)}//android.view.View[@clickable='true'][android.widget.TextView[@text={XPathText(option)}]]");
}
