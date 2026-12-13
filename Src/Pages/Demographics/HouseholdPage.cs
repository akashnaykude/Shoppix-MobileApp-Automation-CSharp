using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>A person card of Household question 4 / 5 as shown.</summary>
public sealed record PersonCard(
    string Header,
    string Name,
    string Gender,
    string BirthYear,
    string BirthMonth,
    bool Editable,
    bool HasDelete = false,
    bool Marked = false)
{
    public bool IsEmpty => Name.Length == 0 && Gender.Length == 0 && BirthYear.Length == 0 && BirthMonth.Length == 0;

    public bool SameDetails(PersonCard other) =>
        DemographicsPage.Same(Name, other.Name) && string.Equals(DemographicsPage.Norm(Gender), DemographicsPage.Norm(other.Gender), StringComparison.OrdinalIgnoreCase)
        && SameNumber(BirthYear, other.BirthYear) && SameNumber(BirthMonth, other.BirthMonth);

    private static bool SameNumber(string a, string b) =>
        int.TryParse(a, out var x) && int.TryParse(b, out var y) ? x == y : a.Trim() == b.Trim();

    public override string ToString() => $"{Header}: '{Name}' {Gender} {BirthYear}/{BirthMonth}{(Marked ? " (marked for deletion)" : "")}";
}

public enum PersonField
{
    Name,
    Gender,
    BirthYear,
    BirthMonth,
}

/// <summary>The saved Household answers (people without "Person 1: You" are in question 4 order).</summary>
public sealed record HouseholdAnswers(
    string Type,
    int Size,
    int Adults,
    int Children,
    IReadOnlyList<PersonCard> People,
    IReadOnlyList<PersonCard> Kids,
    string Shopper)
{
    public bool IsSingle => HouseholdPage.SingleTypes.Contains(Type);

    public override string ToString() =>
        $"{Type}; size {Size}; adults {Adults}, children {Children}; people [{string.Join("; ", People)}]; children [{string.Join("; ", Kids)}]; main shopper {Shopper}";
}

/// <summary>
/// My Profile > Household survey (discovery dp/h01-h70, D*, B*, u*; ip/ii1-jp1). Question 1 household type, 2 size (+ confirm
/// dialog), 3 adults / children, 4 adults, 5 children (only with children), then the main shopper and, for a new main
/// shopper, the ethnicity. Person cards are read from the page source in document order (Android: the list is dragged
/// slowly and the screens are merged, as only cards on screen are in the tree).
/// </summary>
public abstract class HouseholdPage : DemographicsPage
{
    public const string ShareFamily = "Share household with a partner or family members";
    public const string ShareOthers = "Share household with others who are not a partner or family members";
    public const string ShareMix = "Share household with a mix of family and non-family members";
    public const string NotShare = "I live with others but do not share household";
    public const string Alone = "I live alone";

    public static readonly string[] SingleTypes = { NotShare, Alone };

    public const string TypeQuestion = "What type of household do you live in?";
    public const string TypeExplanation = "'Share household' means you live and share expenses with others.";
    public const string SizeQuestion = "Including yourself, how many people live in your household?";
    public const string SizeHelp = "Please include everyone who shares food and living essentials with you.";
    public const string SizeLabel = "Household size";
    public const string AgeQuestion = "Out of everyone in your household including yourself, how many are...";
    public const string AdultsLabel = "Aged 16 years or older?";
    public const string ChildrenLabel = "Under 16 years old?";
    public const string AgeNote = "Note: If there are more than 10 individuals in each age group, enter the maximum";
    public const string PeopleQuestion = "Who's who in your household?";
    public const string PeopleText = "Tell us a little bit about the individuals in your household.";
    public const string AdultsHeading = "Persons aged 16 years or older";
    public const string ShopperQuestion = "Who is mainly responsible for the grocery shopping?";
    public const string EthnicityQuestion = "What is the main shopper's ethnicity?";
    public const string SensitiveNote = "The following question asks about information that may be considered sensitive. You may choose not to answer if you prefer.";
    public const string InfoTextStart = "Every household is different";
    public const string Me = "Me";

    /// <summary>The ethnicity given when a restore needs one (the saved ethnicity is never shown, so it cannot be read).</summary>
    public static readonly (string Group, string Background) RestoreEthnicity = ("Asian or Asian British", "Indian");

    protected HouseholdPage(AppiumDriver driver) : base(driver)
    {
    }

    protected override string Title => "Household";

    /// <summary>Header of the user's own card ("Person 1: You" on Android, "Person 1- You" on iOS).</summary>
    public abstract string Person1Header { get; }

    /// <summary>Text of a card marked for deletion.</summary>
    public abstract string MarkedText { get; }

    /// <summary>The size confirmation text for <paramref name="size"/> people.</summary>
    public abstract string ConfirmText(int size);

    protected abstract By ConfirmButton(string label);

    protected abstract By NumberField(string label);

    protected abstract By InfoButton { get; }

    protected abstract By CardHeader(string header);

    protected abstract By CardField(string header, PersonField field);

    protected abstract By CardDelete(string header);

    /// <summary>Gender options of a card whose list is open, in order.</summary>
    protected abstract List<string> OpenGenderOptions(string header);

    protected abstract By CardGenderOption(string header, string option);

    /// <summary>Opens (or closes) the gender list of a card.</summary>
    protected abstract void ToggleGenderList(string header);

    /// <summary>Taps the header of a card (collapses / expands it).</summary>
    public abstract void ToggleCollapse(string header);

    /// <summary>Brings a card's header and fields on screen; false when the card is not shown.</summary>
    protected abstract bool RevealCard(string header);

    // Person cards are read from the page source as a flat list of tokens in document order.
    protected enum TokenKind
    {
        Header,
        Marked,
        Delete,
        Label,
        Field,
    }

    protected sealed record CardToken(TokenKind Kind, string Text, bool Enabled = true);

    protected static readonly System.Text.RegularExpressions.Regex HeaderPattern =
        new(@"^(?:Person \d+(?:\s*[:\-]\s*You)?|Child \d+)$", System.Text.RegularExpressions.RegexOptions.Compiled);

    protected static readonly Dictionary<string, PersonField> FieldLabels = new()
    {
        ["Name or alias"] = PersonField.Name,
        ["Gender"] = PersonField.Gender,
        ["Birth year"] = PersonField.BirthYear,
        ["Birth month"] = PersonField.BirthMonth,
    };

    /// <summary>The card tokens of a page source, in document order.</summary>
    protected abstract List<CardToken> CardTokens(string source);

    private sealed class CardBuilder
    {
        public string Header = "";
        public readonly Dictionary<PersonField, string> Values = new();
        public bool Editable;
        public bool HasDelete;
        public bool Marked;

        public PersonCard Build() => new(Header, Get(PersonField.Name), Get(PersonField.Gender), Get(PersonField.BirthYear),
            Get(PersonField.BirthMonth), Editable, HasDelete, Marked);

        private string Get(PersonField field) => Values.TryGetValue(field, out var value) ? value : "";
    }

    /// <summary>
    /// Every person card of the question shown, in order. Android: the list is dragged slowly from the top and the screens
    /// are merged (tokens above the first header of a screen belong to the card before it).
    /// </summary>
    public List<PersonCard> Cards()
    {
        CloseKeyboard();
        var builders = new List<CardBuilder>();
        if (IsIos)
        {
            Merge(builders, CardTokens(PageSource()));
            return builders.Select(b => b.Build()).ToList();
        }

        ScrollQuestionToTop();
        var previous = "";
        for (var pass = 0; pass < 12; pass++)
        {
            var tokens = CardTokens(PageSource());
            Merge(builders, tokens);
            var key = string.Join("|", tokens.Select(t => $"{t.Kind}:{t.Text}"));
            if (key == previous)
            {
                break;
            }

            previous = key;
            DragUp(ScreenSize().Height * 40 / 100);
        }

        ScrollQuestionToTop();
        return builders.Select(b => b.Build()).ToList();
    }

    private static void Merge(List<CardBuilder> builders, List<CardToken> tokens)
    {
        var first = tokens.FirstOrDefault(t => t.Kind == TokenKind.Header);
        var firstIndex = first is null ? -1 : builders.FindIndex(b => b.Header == first.Text);
        var current = first is null ? builders.LastOrDefault()
            : firstIndex > 0 ? builders[firstIndex - 1]
            : firstIndex == 0 ? null
            : builders.LastOrDefault();
        var pending = new Queue<PersonField>();
        foreach (var token in tokens)
        {
            switch (token.Kind)
            {
                case TokenKind.Header:
                    current = builders.FirstOrDefault(b => b.Header == token.Text);
                    if (current is null)
                    {
                        current = new CardBuilder { Header = token.Text };
                        builders.Add(current);
                    }

                    pending.Clear();
                    break;
                case TokenKind.Marked when current is not null:
                    current.Marked = true;
                    break;
                case TokenKind.Delete when current is not null:
                    current.HasDelete = true;
                    break;
                case TokenKind.Label:
                    pending.Enqueue(FieldLabels[token.Text]);
                    break;
                case TokenKind.Field when current is not null && pending.Count > 0:
                    var field = pending.Dequeue();
                    current.Values[field] = token.Text;
                    if (field != PersonField.Gender && token.Enabled)
                    {
                        current.Editable = true;
                    }

                    break;
            }
        }
    }

    /// <summary>True when the card shows its fields (not collapsed).</summary>
    public bool IsCardExpanded(string header)
    {
        if (!RevealCard(header))
        {
            return false;
        }

        var tokens = CardTokens(PageSource());
        var index = tokens.FindIndex(t => t.Kind == TokenKind.Header && t.Text == header);
        var next = tokens.Skip(index + 1).FirstOrDefault(t => t.Kind is not (TokenKind.Marked or TokenKind.Delete));
        return index >= 0 && next is { Kind: TokenKind.Label };
    }

    protected abstract By EthnicityDropdown(bool background);

    protected abstract string EthnicityValue(bool background);

    /// <summary>Options of the open ethnicity list, in order.</summary>
    protected abstract List<string> OpenEthnicityOptions(bool background);

    protected abstract By EthnicityOption(bool background, string option);

    public static string AdultHeader(int number) => $"Person {number}";

    public static string ChildHeader(int number) => $"Child {number}";

    // ---------- Questions 1-3 ----------

    public bool ShowsQuestion(string question, double timeout = 0) => ShowsText(question, timeout);

    /// <summary>Answers the size confirmation dialog shown after question 2.</summary>
    public void ConfirmSize(bool yes)
    {
        FindClickable(ConfirmButton(yes ? "Yes" : "No"), 8).Click();
        WaitForSettledScreen();
        KeyboardAfterButton();
    }

    public bool IsConfirmShown(int size, double timeout = 4) => ShowsText(ConfirmText(size), timeout);

    public bool ConfirmHasYesAndNo() => Present(ConfirmButton("Yes")) && Present(ConfirmButton("No"));

    /// <summary>From question 1 with the saved answers: Next, Next, Yes, Next. True when question 4 is shown.</summary>
    public bool GoToPeopleWithSavedAnswers()
    {
        Tap("Next");
        Tap("Next");
        ConfirmSize(true);
        Tap("Next");
        return Counter().Number == 4;
    }

    public string SizeValue() => NumberValue(SizeLabel);

    public string AdultsValue() => NumberValue(AdultsLabel);

    public string ChildrenValue() => NumberValue(ChildrenLabel);

    /// <summary>Types into a number field (household size / adults / children) and returns what it shows.</summary>
    public string EnterSize(string text) => EnterNumber(SizeLabel, text);

    public string EnterAdults(string text) => EnterNumber(AdultsLabel, text);

    public string EnterChildren(string text) => EnterNumber(ChildrenLabel, text);

    private string NumberValue(string label)
    {
        CloseKeyboard();
        var field = FindAll(NumberField(label)).FirstOrDefault();
        return field is null ? "" : FieldValue(field).Trim();
    }

    private string EnterNumber(string label, string text)
    {
        TypeText(NumberField(label), text);
        CloseKeyboard();
        return NumberValue(label);
    }

    // ---------- Person cards ----------

    /// <summary>The user's own card on question 4.</summary>
    public PersonCard Person1() =>
        Cards().FirstOrDefault(c => c.Header == Person1Header) ?? new PersonCard("", "", "", "", "", false);

    public PersonCard? Card(string header) => Cards().FirstOrDefault(c => c.Header == header);

    /// <summary>Types into a card's name / birth year / birth month; returns what the field shows.</summary>
    public string SetCardText(string header, PersonField field, string text)
    {
        if (!RevealCard(header))
        {
            throw new InvalidOperationException($"'{header}' is not shown (evidence {SaveEvidence("card_missing")})");
        }

        TypeText(CardField(header, field), text);
        if (!IsIos)
        {
            // Android types without focus (no keyboard) and TypeVerified already read the field back.
            return BasePage.LastTypedValue.Trim();
        }

        CloseKeyboard();
        var element = FindAll(CardField(header, field)).FirstOrDefault();
        return element is null ? "" : FieldValue(element).Trim();
    }

    /// <summary>Android: the card's gender list is open. iOS: not known (false).</summary>
    protected virtual bool GenderListOpen(string header) => false;

    /// <summary>Android: the ethnicity list is open. iOS: not known (false).</summary>
    protected virtual bool EthnicityListOpen(bool background) => false;

    /// <summary>After an option tap: Android waits until the list has closed (was a fixed 500-600 ms); iOS keeps its pause.</summary>
    private void WaitForListClosed(Func<bool> open, int iosPause)
    {
        if (IsIos)
        {
            Thread.Sleep(iosPause);
            return;
        }

        WaitForCondition(() => !open(), 3);
    }

    public void SetCardGender(string header, string option)
    {
        RevealCard(header);
        ToggleGenderList(header);
        var locator = CardGenderOption(header, option);
        if (!IsIos && !Present(locator))
        {
            DragUp(ScreenSize().Height * 25 / 100);
        }

        var choice = Find(locator, 6);
        if (IsIos || !TapElementCenter(choice))
        {
            choice.Click();
        }

        WaitForListClosed(() => GenderListOpen(header), 500);
    }

    /// <summary>
    /// Gender options of a card. The list is closed again without a change: by picking the card's gender (or, when empty,
    /// by tapping the field again).
    /// </summary>
    public List<string> CardGenderOptions(string header)
    {
        RevealCard(header);
        var current = CardGender(header);
        ToggleGenderList(header);
        var options = OpenGenderOptions(header);
        if (current.Length > 0 && options.Contains(current))
        {
            var locator = CardGenderOption(header, current);
            for (var i = 0; i < 3 && !IsIos && !Present(locator); i++)
            {
                DragDown(ScreenSize().Height * 25 / 100);
            }

            var choice = Find(locator, 6);
            if (IsIos || !TapElementCenter(choice))
            {
                choice.Click();
            }

            WaitForListClosed(() => GenderListOpen(header), 500);
        }
        else
        {
            ToggleGenderList(header);
        }

        return options;
    }

    /// <summary>The gender a card shows ("" when none is picked).</summary>
    public string CardGender(string header)
    {
        var field = FindAll(CardField(header, PersonField.Gender)).FirstOrDefault();
        if (field is null)
        {
            return "";
        }

        var value = IsIos ? (Attr(field, "label") ?? "").Trim() : FieldValue(field).Trim();
        return value == "Select gender" ? "" : value;
    }

    /// <summary>Fills in every detail of a card.</summary>
    public void FillCard(string header, PersonCard details)
    {
        SetCardText(header, PersonField.Name, details.Name);
        SetCardGender(header, details.Gender);
        SetCardText(header, PersonField.BirthYear, details.BirthYear);
        SetCardText(header, PersonField.BirthMonth, details.BirthMonth);
    }

    public bool HasDeleteButton(string header) => RevealCard(header) && Present(CardDelete(header));

    /// <summary>The card is brought on screen and the text is shown (e.g. the deletion text of a marked card).</summary>
    public bool CardShowsText(string header, string text) => RevealCard(header) && ShowsText(text);

    /// <summary>Taps the delete button of a card (marks / unmarks it for deletion).</summary>
    public void ToggleDelete(string header)
    {
        CloseKeyboard();
        RevealCard(header);
        AppiumElement? button = null;
        if (!WaitForCondition(() => (button = FindAll(CardDelete(header)).FirstOrDefault()) is { Displayed: true }, 4))
        {
            throw new InvalidOperationException(
                $"'{header}' shows no delete button{(button is null ? "" : " (in the tree, not displayed)")} (evidence {SaveEvidence("card_no_delete")})");
        }

        if (IsIos)
        {
            // A tap made right after scrolling the card into view can be lost (run dm_ios_em4: Next stayed disabled). The
            // button name changes when the card is (un)marked ("trash" / "trash.fill"; the label may stay the same,
            // discovery ip): else it is tapped once more.
            var before = Attr(button!, "name");
            button!.Click();
            if (!WaitForCondition(() => FindAll(CardDelete(header)).FirstOrDefault() is { } now && Attr(now, "name") != before, 2))
            {
                FindAll(CardDelete(header)).FirstOrDefault()?.Click();
                WaitForSettledScreen();
            }

            return;
        }

        if (!TapElementCenter(button!))
        {
            button!.Click();
        }

        // The card shows or hides its deletion text: wait until the screen has settled (was a fixed 600 ms).
        WaitForSettledScreen();
    }

    // ---------- Info ----------

    public void OpenInfo()
    {
        CloseKeyboard();
        ScrollQuestionToTop();
        FindClickable(InfoButton, 8).Click();
        WaitForCondition(() => InfoText().Length > 0, 3);
    }

    public string InfoText() => PageTexts().FirstOrDefault(t => t.StartsWith(InfoTextStart, StringComparison.Ordinal)) ?? "";

    public void CloseInfo() => TapDialog("OK");

    // ---------- Ethnicity ----------

    public bool IsEthnicityShown(double timeout = 0) => ShowsText(EthnicityQuestion, timeout);

    public string EthnicityGroup() => EthnicityValue(background: false);

    public string EthnicityBackground() => EthnicityValue(background: true);

    /// <summary>The background question ("Which ... background best describes the main shopper?") or "" when not shown.</summary>
    public string BackgroundQuestion() =>
        PageTexts().FirstOrDefault(t => t.StartsWith("Which ", StringComparison.Ordinal) && t.Contains("background best describes", StringComparison.Ordinal)) ?? "";

    /// <summary>Opens an ethnicity list and returns its options; the list stays open for <see cref="PickEthnicity"/>.</summary>
    public List<string> OpenEthnicityList(bool background)
    {
        ToggleEthnicityList(background);
        return OpenEthnicityOptions(background);
    }

    /// <summary>Picks an option of an ethnicity list (opened first unless <paramref name="listOpen"/>).</summary>
    public void PickEthnicity(bool background, string option, bool listOpen = false)
    {
        var locator = EthnicityOption(background, option);
        if (!listOpen)
        {
            ToggleEthnicityList(background);
            // A tap right after another list closed can be lost (run dm_ios_hh2): the list is opened once more.
            if (IsIos && !WaitForCondition(() => Present(locator), 2) && !OpenEthnicityOptions(background).Any())
            {
                ToggleEthnicityList(background);
            }
        }

        for (var i = 0; i < 3 && !IsIos && !Present(locator); i++)
        {
            DragForEthnicityOption(background);
        }

        if (IsIos)
        {
            // The last options sit below the bottom buttons, out of view (run dm_ios_hh1: "I would prefer not to answer").
            ScrollIntoViewIos(locator);
        }

        var choice = Find(locator, 6);
        if (IsIos || !TapElementCenter(choice))
        {
            choice.Click();
        }

        WaitForListClosed(() => EthnicityListOpen(background), 600);
    }

    /// <summary>Android: drags the page to show more of an open ethnicity list (iOS keeps every option in the tree).</summary>
    protected virtual void DragForEthnicityOption(bool background)
    {
    }

    private void ToggleEthnicityList(bool background)
    {
        CloseKeyboard();
        if (IsIos)
        {
            // After a pick the page can sit scrolled with the dropdown out of view (run dm_ios_hh4).
            ScrollIntoViewIos(EthnicityDropdown(background));
            if (FindAll(EthnicityDropdown(background)).FirstOrDefault() is not { Displayed: true })
            {
                throw new InvalidOperationException($"The {(background ? "background" : "ethnic group")} dropdown is not shown (evidence {SaveEvidence("ethnicity_dropdown")})");
            }
        }

        var dropdown = Find(EthnicityDropdown(background), 8);
        dropdown.Click();
        WaitForSettledScreen();
    }

    // ---------- Whole survey ----------

    /// <summary>Reads every saved answer from question 1 (the survey is left on its last question).</summary>
    public HouseholdAnswers ReadAnswers()
    {
        var type = SelectedOption();
        if (SingleTypes.Contains(type))
        {
            return new HouseholdAnswers(type, 1, 1, 0, Array.Empty<PersonCard>(), Array.Empty<PersonCard>(), "");
        }

        Tap("Next");
        int.TryParse(SizeValue(), out var size);
        Tap("Next");
        ConfirmSize(true);
        int.TryParse(AdultsValue(), out var adults);
        int.TryParse(ChildrenValue(), out var children);
        Tap("Next");
        var people = Cards().Where(c => c.Header != Person1Header).ToList();
        Tap("Next");
        var kids = new List<PersonCard>();
        if (children > 0)
        {
            kids = Cards();
            Tap("Next");
        }

        return new HouseholdAnswers(type, size, adults, children, people, kids, SelectedOption());
    }

    /// <summary>
    /// Answers the survey from question 1 with <paramref name="target"/> and saves it: extra people are marked for deletion
    /// (those whose names are not in the target first), the remaining cards get the target details in order, and a new main
    /// shopper gets <paramref name="ethnicity"/>. Returns false (with the reason) when Household was not saved.
    /// </summary>
    public bool Apply(HouseholdAnswers target, (string Group, string Background) ethnicity, out string failure)
    {
        failure = "";
        if (SelectedOption() != target.Type)
        {
            Pick(target.Type);
        }

        if (!target.IsSingle)
        {
            Tap("Next");
            if (SizeValue() != target.Size.ToString())
            {
                EnterSize(target.Size.ToString());
            }

            Tap("Next");
            ConfirmSize(true);
            if (AdultsValue() != target.Adults.ToString())
            {
                EnterAdults(target.Adults.ToString());
            }

            if (ChildrenValue() != target.Children.ToString())
            {
                EnterChildren(target.Children.ToString());
            }

            Tap("Next");
            return ApplyFromPeople(target, ethnicity, out failure);
        }

        return Save(target, out failure);
    }

    /// <summary>The rest of <see cref="Apply"/> from question 4 (the person cards); the size and age groups stay as shown.</summary>
    public bool ApplyFromPeople(HouseholdAnswers target, (string Group, string Background) ethnicity, out string failure)
    {
        ApplyCards(target.People, AdultHeader);
        Tap("Next");
        return ApplyFromChildren(target, ethnicity, out failure);
    }

    /// <summary>
    /// The rest of <see cref="Apply"/> from the children question (or the main shopper question when there are no
    /// children): answers it with <paramref name="target"/> and saves Household.
    /// </summary>
    public bool ApplyFromChildren(HouseholdAnswers target, (string Group, string Background) ethnicity, out string failure)
    {
        if (target.Children > 0)
        {
            ApplyCards(target.Kids, ChildHeader);
            Tap("Next");
        }

        return ApplyFromShopper(target, ethnicity, out failure);
    }

    /// <summary>
    /// The rest of <see cref="Apply"/> from the main shopper question: picks the target main shopper (a new one gets
    /// <paramref name="ethnicity"/>) and saves Household.
    /// </summary>
    public bool ApplyFromShopper(HouseholdAnswers target, (string Group, string Background) ethnicity, out string failure)
    {
        if (SelectedOption() != target.Shopper)
        {
            Pick(target.Shopper);
        }

        if (PrimaryLabel() == "Next")
        {
            Tap("Next");
            if (IsEthnicityShown(4))
            {
                PickEthnicity(false, ethnicity.Group);
                if (BackgroundQuestion().Length > 0)
                {
                    PickEthnicity(true, ethnicity.Background);
                }
            }
        }

        return Save(target, out failure);
    }

    private bool Save(HouseholdAnswers target, out string failure)
    {
        failure = "";
        if (!IsEnabled("Done"))
        {
            failure = $"Done stays disabled while answering Household with {target} (evidence {SaveEvidence("household_apply")})";
            return false;
        }

        Tap("Done");
        if (!IsCompletedDialogShown(SaveTimeout))
        {
            failure = $"'Household completed' was not shown after answering Household with {target} (evidence {SaveEvidence("household_apply")})";
            return false;
        }

        TapDialog("Continue");
        return true;
    }

    /// <summary>Marks the extra cards for deletion and gives the remaining cards (Person 1 aside) the target details.</summary>
    private void ApplyCards(IReadOnlyList<PersonCard> target, Func<int, string> header)
    {
        var cards = Cards().Where(c => c.Header != Person1Header).ToList();
        var extra = cards.Count - target.Count;
        if (extra > 0)
        {
            var remove = cards.Where(c => target.All(t => !t.SameDetails(c))).Concat(cards.AsEnumerable().Reverse())
                .Distinct().Take(extra).ToList();
            foreach (var card in remove.Where(c => !c.Marked))
            {
                ToggleDelete(card.Header);
            }

            cards = Cards().Where(c => c.Header != Person1Header && !c.Marked).ToList();
        }

        for (var i = 0; i < Math.Min(cards.Count, target.Count); i++)
        {
            var card = cards[i];
            var want = target[i];
            if (card.SameDetails(want))
            {
                continue;
            }

            if (!DemographicsPage.Same(card.Name, want.Name))
            {
                SetCardText(card.Header, PersonField.Name, want.Name);
            }

            if (!string.Equals(Norm(card.Gender), Norm(want.Gender), StringComparison.OrdinalIgnoreCase))
            {
                SetCardGender(card.Header, GenderAsShown(want.Gender));
            }

            if (card.BirthYear.Trim() != want.BirthYear.Trim())
            {
                SetCardText(card.Header, PersonField.BirthYear, want.BirthYear);
            }

            if (!int.TryParse(card.BirthMonth, out var m) || !int.TryParse(want.BirthMonth, out var w) || m != w)
            {
                SetCardText(card.Header, PersonField.BirthMonth, want.BirthMonth);
            }
        }
    }

    /// <summary>A gender written the way this app version writes it in Household ("Non binary" on Android, "Non Binary" on iOS).</summary>
    public static string GenderAsShown(string gender) =>
        string.Equals(gender, "Non binary", StringComparison.OrdinalIgnoreCase) ? (IsIos ? "Non Binary" : "Non binary") : gender;
}
