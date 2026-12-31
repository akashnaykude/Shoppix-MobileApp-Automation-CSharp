using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// Android Household (Compose, discovery dp/h01-h70, D21-D28, B11-B17, u13-u16; Android 14.0.0 probe pb p14-p18). A person
/// card is a header View holding "Person N" / "Person 1: You" / "Child N" (plus the delete icon and, once marked, the
/// deletion text) followed by a View with its fields: "Name or alias" + EditText, a View with "Gender" + EditText (its list
/// opens inside that View), then "Birth year" + EditText and "Birth month" + EditText. Only cards on screen are in the tree.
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

    protected override By InfoButton => AppiumBy.XPath("//*[@content-desc='Info' or contains(@content-desc,'_button_info')]");

    private static string HeaderPath(string header) => $"//android.view.View[android.widget.TextView[@text={XPathText(header)}]]";

    // Android 14.0.0 (1798445344, probe pb p14-p18): the card's fields are in a View right after the header row (name,
    // birth year and birth month are its EditTexts 1-3, the gender list its View with "Gender").
    private static string FieldsPath(string header) => $"{HeaderPath(header)}/following-sibling::android.view.View[1]";

    // Android 14.0.0: the gender View holds a marker View named household_member_<adult|child>_N_dropdown_gender, so its list
    // is found also when the card header scrolled away (run dm_and_v14_r2: the Household list stopped before "Prefer not
    // to say"; probe lp/g05).
    private static string GenderPath(string header) => MemberId(header) is { } id
        ? $"(//android.view.View[android.view.View[@content-desc='{id}_dropdown_gender']] | {FieldsPath(header)}/android.view.View[.//android.widget.TextView[@text='Gender']])[1]"
        : $"{FieldsPath(header)}/android.view.View[.//android.widget.TextView[@text='Gender']][1]";

    /// <summary>Test id prefix of a card: "Person 1: You" = household_member_adult_1, "Person N" = adult_N, "Child N" = child_N.</summary>
    private static string? MemberId(string header)
    {
        var match = System.Text.RegularExpressions.Regex.Match(header, @"^(Person|Child) (\d+)");
        return match.Success ? $"household_member_{(match.Groups[1].Value == "Child" ? "child" : "adult")}_{match.Groups[2].Value}" : null;
    }

    protected override By CardHeader(string header) => AppiumBy.XPath(HeaderPath(header));

    protected override By CardField(string header, PersonField field) => AppiumBy.XPath(field switch
    {
        PersonField.Name => $"{FieldsPath(header)}/android.widget.EditText[1]",
        PersonField.Gender => $"{GenderPath(header)}//android.widget.EditText",
        PersonField.BirthYear => $"{FieldsPath(header)}/android.widget.EditText[2]",
        _ => $"{FieldsPath(header)}/android.widget.EditText[3]",
    });

    protected override By CardDelete(string header) =>
        AppiumBy.XPath($"{HeaderPath(header)}//android.widget.ImageView[@content-desc='Delete' or contains(@content-desc,'_button_delete')]");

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
            // BrowserStack Galaxy S23, probe ab/h7-h9: the list then read nothing more). Android 14.0.0 finds the list by
            // its test id, so it can be dragged on until the last option shows.
            var room = DragRoom(AppiumBy.XPath($"{GenderPath(header)}//android.widget.EditText"));
            if (room < ScreenSize().Height / 20)
            {
                if (MemberId(header) is null || !Present(AppiumBy.XPath($"//android.view.View[@content-desc='{MemberId(header)}_dropdown_gender']")))
                {
                    break;
                }

                room = ScreenSize().Height * 15 / 100;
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

        // Android 14.0.0: the header must end below the ScrollView top (fixed question above it), or it leaves the tree
        // (run dm_abs_v14_full3: "'Person 2' shows no delete button", evidence card_no_delete_195140).
        var height = ScreenSize().Height;
        var top = ListTop();
        if (b.Y1 > top + height * 15 / 100)
        {
            DragUp(b.Y1 - top - height * 3 / 100);
        }
        else if (b.Y1 < top)
        {
            DragDown(height * 20 / 100);
        }

        for (var i = 0; i < 2 && !Present(locator); i++)
        {
            DragDown(height * 10 / 100);
        }

        return Present(locator);
    }

    /// <summary>Top of the card list: below the top bar and, on Android 14.0.0, below the fixed question (ScrollView top).</summary>
    private int ListTop()
    {
        var scroll = FindAll(AppiumBy.XPath("//android.widget.ScrollView")).Select(e => ParseBounds(Attr(e, "bounds")))
            .FirstOrDefault(b => b is not null);
        return Math.Max(ContentTop(), scroll is { } s ? s.Y1 + ScreenSize().Height / 100 : 0);
    }

    // Android 14.0.0 (1798445344): each card EditText holds a View named household_member_<adult|child>_N_<field>, so a field
    // is known even when its label scrolled away in another read (run dm_abs_v14_full3: saved name read as '').
    private static readonly System.Text.RegularExpressions.Regex FieldId = new(
        @"_member_(?:adult|child)_\d+_(textfield_name|dropdown_gender_textfield|textfield_birth_year|textfield_birth_month)$",
        System.Text.RegularExpressions.RegexOptions.Compiled);

    private static readonly Dictionary<string, string> FieldIdLabels = new()
    {
        ["textfield_name"] = "Name or alias",
        ["dropdown_gender_textfield"] = "Gender",
        ["textfield_birth_year"] = "Birth year",
        ["textfield_birth_month"] = "Birth month",
    };

    private static string? FieldLabelOf(XElement edit) => edit.Elements()
        .Select(c => FieldId.Match((string?)c.Attribute("content-desc") ?? ""))
        .Where(m => m.Success).Select(m => FieldIdLabels[m.Groups[1].Value]).FirstOrDefault();

    private static readonly System.Text.RegularExpressions.Regex CardId = new(
        @"_member_(adult|child)_(\d+)_", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Card header of a field: adult_1 = "Person 1: You", adult_N = "Person N", child_N = "Child N".</summary>
    private string? CardOf(XElement edit)
    {
        var match = edit.Elements().Select(c => CardId.Match((string?)c.Attribute("content-desc") ?? "")).FirstOrDefault(m => m.Success);
        if (match is null)
        {
            return null;
        }

        var n = match.Groups[2].Value;
        return match.Groups[1].Value == "child" ? $"Child {n}" : n == "1" ? Person1Header : $"Person {n}";
    }

    protected override List<CardToken> CardTokens(string source)
    {
        var tokens = new List<CardToken>();
        var elements = XDocument.Parse(source).Descendants().ToList();
        var byId = elements.Any(e => ((string?)e.Attribute("class") ?? "").EndsWith("EditText", StringComparison.Ordinal) && FieldLabelOf(e) is not null);
        foreach (var element in elements)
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
                else if (!byId && FieldLabels.ContainsKey(text))
                {
                    tokens.Add(new CardToken(TokenKind.Label, text));
                }
            }
            else if (type.EndsWith("ImageView", StringComparison.Ordinal) && IsDeleteIcon((string?)element.Attribute("content-desc")))
            {
                tokens.Add(new CardToken(TokenKind.Delete, "Delete"));
            }
            else if (type.EndsWith("EditText", StringComparison.Ordinal))
            {
                if (byId)
                {
                    if (FieldLabelOf(element) is not { } label)
                    {
                        continue;
                    }

                    // The field names its card: a read that starts below the card header still fills the right card.
                    if (CardOf(element) is { } header && header != tokens.LastOrDefault(t => t.Kind == TokenKind.Header)?.Text)
                    {
                        tokens.Add(new CardToken(TokenKind.Header, header));
                    }

                    tokens.Add(new CardToken(TokenKind.Label, label));
                }

                tokens.Add(new CardToken(TokenKind.Field, text, (string?)element.Attribute("enabled") == "true"));
            }
        }

        return tokens;
    }

    private static bool IsDeleteIcon(string? desc) =>
        desc == "Delete" || (desc?.EndsWith("_button_delete", StringComparison.Ordinal) ?? false);

    // ---------- Ethnicity ----------

    // Android 14.0.0 (1798445344): the lists are Views holding a View named household_dropdown_ethnicity<...> (the
    // question no longer says "ethnic group", and "Other ethnic groups" matched the old path; run dm_abs_v14_1).
    private static string EthnicityPath(bool background) => background
        ? "//android.view.View[android.view.View[starts-with(@content-desc,'household_dropdown_ethnicity') and not(starts-with(@content-desc,'household_dropdown_ethnicityGroup'))]]"
        : "//android.view.View[android.view.View[@content-desc='household_dropdown_ethnicityGroup']]";

    private static By EthnicityQuestionLabel(bool background) => AppiumBy.XPath(background
        ? "//android.widget.TextView[contains(@text,'background best describes')]"
        : $"//android.widget.TextView[@text={XPathText(EthnicityQuestion)}]");

    /// <summary>
    /// How far the page can be dragged up with <paramref name="anchor"/> (the label a list is found by) still below the
    /// top bar: lists are found through their question or card header, and a fixed drag hid it behind the bar on the
    /// BrowserStack Galaxy S23 (probe ab/h7-h9, run dm_abs_hh3: the list then showed nothing). At most a quarter screen.
    /// </summary>
    private int DragRoom(By anchor)
    {
        var height = ScreenSize().Height;
        var limit = ListTop();
        var top = FindAll(anchor).Select(e => ParseBounds(Attr(e, "bounds"))).FirstOrDefault(b => b is not null);
        return top is { } t ? Math.Min(height * 25 / 100, t.Y1 - limit - height / 50) : height * 25 / 100;
    }

    protected override void DragForEthnicityOption(bool background)
    {
        var room = EthnicityDragRoom(background);
        if (room > ScreenSize().Height / 20)
        {
            DragUp(room);
        }
    }

    /// <summary>
    /// Drag room for an open ethnicity list. Android 14.0.0 keeps the group question fixed above the answers (the room by
    /// its label is then negative, run dm_and_v14_r4) but names the list by test id, so it is dragged on while it shows.
    /// </summary>
    private int EthnicityDragRoom(bool background)
    {
        var room = DragRoom(EthnicityQuestionLabel(background));
        var height = ScreenSize().Height;
        return room < height / 20 && Present(AppiumBy.XPath(EthnicityPath(background))) ? height * 15 / 100 : room;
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
            var room = EthnicityDragRoom(background);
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
