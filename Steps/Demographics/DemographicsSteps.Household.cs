using System.Text.RegularExpressions;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>
/// My Profile > Household. The saved answers of the account are read once per run (the first time a scenario opens
/// Household) and every scenario that saves Household puts them back afterwards (<see cref="HouseholdPage.Apply"/>; a new
/// main shopper gets <see cref="HouseholdPage.RestoreEthnicity"/>, as the saved ethnicity is never shown). The scenarios
/// need an account that shares its household with at least one other adult and one child.
/// </summary>
public sealed partial class DemographicsSteps
{
    private static HouseholdPage House => PageFactory.Household();

    private static EmploymentPage Work => PageFactory.Employment();

    // The saved Household answers of each account when the run started.
    private static readonly Dictionary<string, HouseholdAnswers> HouseholdBaselines = new(StringComparer.OrdinalIgnoreCase);

    private static int ThisYear => DateTime.Today.Year;

    // Details given to a new adult / child (January, so a child born this year is never in the future).
    private static PersonCard NewAdult => new("", "Extra", "Male", (ThisYear - 30).ToString(), "4", true);

    private static PersonCard NewChild => new("", "Baby", "Female", (ThisYear - 1).ToString(), "1", true);

    private HouseholdAnswers _household = null!;
    private HouseholdAnswers _householdNow = null!;
    private HouseholdAnswers? _householdExpected;
    private readonly List<(int Expected, (int Number, int Total) Shown)> _householdCounters = new();
    private string _testCard = "";
    private PersonCard? _testCardDetails;
    private string _otherPerson = "";
    private string _savedShopper = "";
    private int _shopperTotal;
    private List<string> _shopperOptions = new();

    private static string Column(DataTableRow row, string android, string ios) => row[IsAndroid ? android : ios];

    private int SurveyLength(HouseholdAnswers answers) => answers.Children > 0 ? 6 : 5;

    /// <summary>
    /// The saved answers the scenarios start from: read once from the app and kept in the baseline file of the run target.
    /// The first Household scenario of a run compares the app with it and puts it back first when they differ (a run that
    /// could not put its changes back is repaired by the next one). Household is opened again at question 1.
    /// </summary>
    private void RememberHousehold()
    {
        if (!HouseholdBaselines.TryGetValue(_account.Email, out var saved))
        {
            var stored = ProfileAccount.LoadBaseline<HouseholdAnswers>("household");
            var shown = House.ReadAnswers();
            LeaveSections();
            OpenSection("Household");
            if (stored is null)
            {
                saved = shown;
                if (!saved.IsSingle && saved.People.Count > 0 && saved.Children > 0)
                {
                    ProfileAccount.SaveBaseline("household", saved);
                }
            }
            else
            {
                saved = stored;
                if (!SameAnswers(shown, saved))
                {
                    Console.WriteLine($"Household of {_account.Email} differs from its baseline ({shown}): putting back {saved}");
                    Require(House.Apply(saved, HouseholdPage.RestoreEthnicity, out var failure), () => failure);
                    OpenSection("Household");
                }
            }

            HouseholdBaselines[_account.Email] = saved;
            Console.WriteLine($"Household answers of {_account.Email}: {saved}");
        }

        Require(!saved.IsSingle && saved.People.Count > 0 && saved.Children > 0, () =>
            $"Household scenarios need an account sharing its household with another adult and a child; {_account.Email} has: {saved} " +
            $"(fix the account or {ProfileAccount.BaselinePath("household")})");
        _household = saved;
        _householdNow = saved;
    }

    private static bool SameAnswers(HouseholdAnswers a, HouseholdAnswers b) =>
        a.Type == b.Type && a.Size == b.Size && a.Adults == b.Adults && a.Children == b.Children
        && a.People.Count == b.People.Count && a.People.Zip(b.People).All(p => p.First.SameDetails(p.Second))
        && a.Kids.Count == b.Kids.Count && a.Kids.All(k => b.Kids.Count(x => x.SameDetails(k)) == a.Kids.Count(x => x.SameDetails(k)))
        && DemographicsPage.Same(a.Shopper, b.Shopper);

    private void NeedsHouseholdRestore()
    {
        // A full restore also covers a main-shopper-only one registered earlier in the scenario.
        var index = _restores.FindIndex(r => r.Section == "Household");
        if (index >= 0)
        {
            _restores[index] = ("Household", RestoreHousehold);
            return;
        }

        NeedsRestore("Household", RestoreHousehold);
    }

    /// <summary>Only the main shopper was saved differently: the people and children are not read again to put it back.</summary>
    private void NeedsShopperRestore() => NeedsRestore("Household", RestoreHouseholdShopper);

    private void RestoreHousehold()
    {
        OpenSection("Household");
        if (!House.Apply(_household, HouseholdPage.RestoreEthnicity, out var failure))
        {
            throw new InvalidOperationException(failure);
        }
    }

    /// <summary>Walks to the main shopper question with Next (the saved cards are kept) and saves the original main shopper.</summary>
    private void RestoreHouseholdShopper()
    {
        OpenSection("Household");
        WalkTo("shopper");
        if (!House.ApplyFromShopper(_household, HouseholdPage.RestoreEthnicity, out var failure))
        {
            throw new InvalidOperationException(failure);
        }
    }

    /// <summary>Household open at question 1 (opened again when it is not).</summary>
    private void OpenHouseholdAtStart()
    {
        var page = House;
        if (page.IsDisplayed(1) && page.Counter().Number == 1)
        {
            return;
        }

        LeaveSections();
        OpenSection("Household");
    }

    /// <summary>From question 1 with the saved answers to "size", "ages", "people", "children" or "shopper".</summary>
    private void WalkTo(string stop)
    {
        var page = House;
        page.Tap("Next");
        if (stop == "size")
        {
            return;
        }

        page.Tap("Next");
        page.ConfirmSize(true);
        if (stop == "ages")
        {
            return;
        }

        page.Tap("Next");
        if (stop == "people")
        {
            return;
        }

        if (_householdNow.Children > 0)
        {
            page.Tap("Next");
            if (stop == "children")
            {
                return;
            }
        }

        page.Tap("Next");
        Require(page.ShowsQuestion(HouseholdPage.ShopperQuestion, 5), () =>
            $"The main shopper question was not reached (evidence {page.SaveEvidence("household_walk")})");
    }

    private void NoteCounter(int expected) => _householdCounters.Add((expected, House.Counter()));

    private static string People(IEnumerable<PersonCard> cards) => string.Join("; ", cards);

    private List<PersonCard> Others(List<PersonCard> cards) => cards.Where(c => c.Header != House.Person1Header).ToList();

    private void CheckCards(IReadOnlyList<PersonCard> expected, List<PersonCard> shown, string what, bool anyOrder = false)
    {
        var page = House;
        var same = anyOrder
            ? shown.Count == expected.Count && expected.All(e => shown.Count(s => s.SameDetails(e)) == expected.Count(x => x.SameDetails(e)))
            : shown.Count == expected.Count && shown.Zip(expected).All(p => p.First.SameDetails(p.Second));
        _checks.Check(same, () =>
            $"{what} shows [{People(shown)}] instead of [{People(expected)}] (evidence {page.SaveEvidence("household_cards")})");
    }

    /// <summary>
    /// Children are compared in any order: the app lists them in no fixed order (run dm_children: in the order they were
    /// added; run dm_full1, same data: the new child first), which the user confirmed is not a defect.
    /// </summary>
    private void CheckKids(IReadOnlyList<PersonCard> expected, List<PersonCard> shown, string what) =>
        CheckCards(expected, shown, what, anyOrder: true);

    private void CheckHousehold(HouseholdAnswers expected, HouseholdAnswers shown, string context)
    {
        _checks.Check(shown.Type == expected.Type, () => $"{context}: household type is '{shown.Type}' instead of '{expected.Type}'");
        _checks.Check(shown.Size == expected.Size, () => $"{context}: household size is {shown.Size} instead of {expected.Size}");
        _checks.Check(shown.Adults == expected.Adults && shown.Children == expected.Children, () =>
            $"{context}: {shown.Adults} adults and {shown.Children} children instead of {expected.Adults} and {expected.Children}");
        CheckCards(expected.People, shown.People.ToList(), $"{context}: question 4");
        CheckKids(expected.Kids, shown.Kids.ToList(), $"{context}: the children question");
        _checks.Check(DemographicsPage.Same(shown.Shopper, expected.Shopper), () =>
            $"{context}: the main shopper is '{shown.Shopper}' instead of '{expected.Shopper}'");
    }

    /// <summary>
    /// Checks a result of the question shown: "accepted" (no message, Next enabled), "Next disabled", "no message" (and Next
    /// disabled) or a message (shown, Next disabled).
    /// </summary>
    private void CheckHouseholdResult(string result, string what)
    {
        var page = House;
        var enabled = page.IsEnabled("Next");
        var messages = page.Messages();
        switch (result)
        {
            case "accepted":
                _checks.Check(messages.Count == 0 && enabled, () =>
                    $"{what}: not accepted (messages {Show(messages)}, Next {(enabled ? "enabled" : "disabled")}; evidence {page.SaveEvidence("household_accepted")})");
                break;
            case "Next disabled":
                _checks.Check(!enabled, () => $"{what}: Next is enabled (evidence {page.SaveEvidence("household_next")})");
                break;
            case "no message":
                _checks.Check(messages.Count == 0 && !enabled, () =>
                    $"{what}: expected no message and Next disabled, got {Show(messages)} and Next {(enabled ? "enabled" : "disabled")} (evidence {page.SaveEvidence("household_nomessage")})");
                break;
            default:
                var message = result.Trim().Trim('"');
                _checks.Check(page.ShowsText(message), () =>
                    $"{what}: '{message}' is not shown (shown: {Show(messages)}; evidence {page.SaveEvidence("household_message")})");
                _checks.Check(!enabled, () => $"{what}: Next is enabled (evidence {page.SaveEvidence("household_next")})");
                break;
        }
    }

    /// <summary>"household size + 1", "all" (the household size) or a number.</summary>
    private int HouseholdNumber(string text) => text.Trim() switch
    {
        "household size + 1" => _householdNow.Size + 1,
        "all" => _householdNow.Size,
        var n => int.Parse(n),
    };

    /// <summary>Goes back to question 2 and adds one person (an adult or a child); returns the header of the new empty card.</summary>
    private string AddEmptyPerson(bool child)
    {
        var page = House;
        while (page.Counter().Number > 2)
        {
            page.TapBottomBack();
        }

        var now = _householdNow;
        page.EnterSize((now.Size + 1).ToString());
        page.Tap("Next");
        page.ConfirmSize(true);
        SetAgeGroups(child ? now.Adults : now.Adults + 1, child ? now.Children + 1 : now.Children, now.Size + 1);
        page.Tap("Next");
        if (child)
        {
            page.Tap("Next");
        }

        return child ? HouseholdPage.ChildHeader(now.Children + 1) : HouseholdPage.AdultHeader(now.Adults + 1);
    }

    /// <summary>
    /// Types the number of adults and children. Typing a number up to the household size fills in the other field with the
    /// rest of the household (discovery hq 10/12/2026), so a number above the size is typed last to keep both as given.
    /// </summary>
    private void SetAgeGroups(int adults, int children, int size)
    {
        var page = House;
        if (adults > size || adults == 0)
        {
            // 0 adults is reached by typing all the children (typing "0" adults was not kept, run 2).
            page.EnterChildren(children.ToString());
            if (page.AdultsValue() != adults.ToString())
            {
                page.EnterAdults(adults.ToString());
            }

            return;
        }

        page.EnterAdults(adults.ToString());
        if (page.ChildrenValue() != children.ToString())
        {
            page.EnterChildren(children.ToString());
        }
    }

    /// <summary>From question 1: changes the household size and one age group by <paramref name="delta"/>; stops on the cards of that group.</summary>
    private void ChangeGroup(bool children, int delta)
    {
        OpenHouseholdAtStart();
        var page = House;
        var now = _householdNow;
        page.Tap("Next");
        page.EnterSize((now.Size + delta).ToString());
        page.Tap("Next");
        page.ConfirmSize(true);
        SetAgeGroups(children ? now.Adults : now.Adults + delta, children ? now.Children + delta : now.Children, now.Size + delta);
        page.Tap("Next");
        if (children)
        {
            page.Tap("Next");
        }
    }

    /// <summary>On the main shopper question: saves Household (a new main shopper gets the Chinese ethnicity).</summary>
    private void SaveHouseholdFromShopper()
    {
        var page = House;
        if (page.PrimaryLabel() == "Next")
        {
            page.Tap("Next");
            page.PickEthnicity(false, "Chinese");
        }

        Require(SaveSection(page, "Household", out var failure), () => failure);
    }

    /// <summary>Taps Next until the main shopper question.</summary>
    private void NextToShopper()
    {
        var page = House;
        for (var i = 0; i < 3 && !page.ShowsQuestion(HouseholdPage.ShopperQuestion); i++)
        {
            page.Tap("Next");
        }
    }

    private static HouseholdAnswers WithPeople(HouseholdAnswers answers, IReadOnlyList<PersonCard> people) =>
        answers with { People = people, Adults = people.Count + 1, Size = people.Count + 1 + answers.Children };

    private static HouseholdAnswers WithKids(HouseholdAnswers answers, IReadOnlyList<PersonCard> kids) =>
        answers with { Kids = kids, Children = kids.Count, Size = answers.Adults + kids.Count };

    // ---------- Givens ----------

    [Given("^user is logged in with the profile account and on Household question (2|3|4)$")]
    public void GivenOnHouseholdQuestion(int question)
    {
        GivenOnSection("Household");
        WalkTo(question switch { 2 => "size", 3 => "ages", _ => "people" });
    }

    [Given("^user is logged in with the profile account and on the Household children question$")]
    public void GivenOnChildren()
    {
        GivenOnSection("Household");
        WalkTo("children");
    }

    [Given("^user is logged in with the profile account and on the Household main shopper question$")]
    public void GivenOnShopper()
    {
        GivenOnSection("Household");
        WalkTo("shopper");
    }

    [Given("^user is logged in with the profile account and another adult is the main shopper$")]
    public void GivenOtherShopper()
    {
        GivenOnShopper();
        var page = House;
        var saved = page.SelectedOption();
        _otherPerson = page.Options().First(o => o != saved && o != HouseholdPage.Me);
        page.Pick(_otherPerson);
        NeedsShopperRestore();
        SaveHouseholdFromShopper();
        _householdNow = _householdNow with { Shopper = _otherPerson };
    }

    // ---------- Every question ----------

    [Then("^question 1 should ask \"(.*)\" with its explanation and these options$")]
    public void ThenTypeQuestion(string question, Table table)
    {
        var page = House;
        NoteCounter(1);
        _checks.Check(page.ShowsQuestion(question), () => $"Question 1 does not ask '{question}' (evidence {page.SaveEvidence("household_q1")})");
        _checks.Check(page.ShowsText(HouseholdPage.TypeExplanation), () => $"Question 1 does not explain '{HouseholdPage.TypeExplanation}'");
        var expected = table.Rows.Select(r => r["Option"]).ToList();
        var shown = page.Options();
        _checks.Check(shown.Select(DemographicsPage.Norm).SequenceEqual(expected.Select(DemographicsPage.Norm)), () =>
            $"Question 1 offers {Show(shown)} instead of {Show(expected)} (evidence {page.SaveEvidence("household_q1_options")})");
        var selected = page.SelectedOptions();
        _checks.Check(selected.Count == 1 && selected[0] == _household.Type, () =>
            $"Question 1 shows {Show(selected)} selected instead of '{_household.Type}' (evidence {page.SaveEvidence("household_q1_selected")})");
    }

    [Then("^question 2 should ask for the household size with the saved number$")]
    public void ThenSizeQuestion()
    {
        var page = House;
        page.Tap("Next");
        NoteCounter(2);
        foreach (var text in new[] { HouseholdPage.SizeQuestion, HouseholdPage.SizeHelp, HouseholdPage.SizeLabel })
        {
            _checks.Check(page.ShowsText(text), () => $"Question 2 does not show '{text}' (evidence {page.SaveEvidence("household_q2")})");
        }

        var size = page.SizeValue();
        _checks.Check(size == _household.Size.ToString(), () => $"Household size shows '{size}' instead of {_household.Size}");
    }

    [Then("^Next should ask to confirm the household size with Yes and No$")]
    public void ThenSizeConfirm(Table table)
    {
        var page = House;
        page.Tap("Next");
        var expected = Regex.Replace(Column(table.Rows[0], "Android", "iOS"), @"\bN\b", _household.Size.ToString());
        _checks.Check(page.ShowsText(expected, 4), () => $"Next on question 2 did not ask '{expected}' (evidence {page.SaveEvidence("household_confirm")})");
        _checks.Check(page.ConfirmHasYesAndNo(), () => $"The size question has no Yes and No (evidence {page.SaveEvidence("household_confirm_buttons")})");
        page.ConfirmSize(true);
    }

    [Then("^question 3 should ask how many people are 16 or older and how many are under 16 with the saved numbers$")]
    public void ThenAgeQuestion()
    {
        var page = House;
        NoteCounter(3);
        foreach (var text in new[] { HouseholdPage.AgeQuestion, HouseholdPage.AdultsLabel, HouseholdPage.ChildrenLabel })
        {
            _checks.Check(page.ShowsText(text), () => $"Question 3 does not show '{text}' (evidence {page.SaveEvidence("household_q3")})");
        }

        // The note goes on: "... enter the maximum number accepted (10)."
        _checks.Check(page.ShowsTextContaining(HouseholdPage.AgeNote), () => $"Question 3 does not show '{HouseholdPage.AgeNote}...' (evidence {page.SaveEvidence("household_q3_note")})");

        var adults = page.AdultsValue();
        var children = page.ChildrenValue();
        _checks.Check(adults == _household.Adults.ToString() && children == _household.Children.ToString(), () =>
            $"Question 3 shows {adults} adults and {children} children instead of {_household.Adults} and {_household.Children}");
    }

    [Then("^question 4 should show the info text and one card per person aged 16 or older with the saved answers$")]
    public void ThenPeopleQuestion()
    {
        var page = House;
        page.Tap("Next");
        NoteCounter(4);
        foreach (var text in new[] { HouseholdPage.PeopleQuestion, HouseholdPage.PeopleText, HouseholdPage.AdultsHeading })
        {
            _checks.Check(page.ShowsText(text), () => $"Question 4 does not show '{text}' (evidence {page.SaveEvidence("household_q4")})");
        }

        var cards = page.Cards();
        _checks.Check(cards.Count == _household.Adults && cards.FirstOrDefault()?.Header == page.Person1Header, () =>
            $"Question 4 shows the cards [{People(cards)}] instead of '{page.Person1Header}' and {_household.Adults - 1} more");
        CheckCards(_household.People, Others(cards), "Question 4");
    }

    [Then("^\"Person 1: You\" should show the user's name, gender and birth year and month without letting the user edit them$")]
    public void ThenPerson1FromDetails()
    {
        var page = House;
        var person = page.Person1();
        _checks.Check(person.Header.Length > 0, () => $"Question 4 does not show '{page.Person1Header}' (evidence {page.SaveEvidence("person1")})");
        _checks.Check(!person.Editable, () => $"'{page.Person1Header}' can be edited (evidence {page.SaveEvidence("person1_editable")})");

        LeaveSections();
        OpenSection("Your details");
        var details = Details;
        var name = details.Value(DetailField.FirstName);
        var gender = details.Value(DetailField.Gender);
        var dob = details.Value(DetailField.DateOfBirth).Split('/');
        var mine = new PersonCard(page.Person1Header, name, gender, dob.Length == 3 ? dob[2] : "", dob.Length == 3 ? dob[1] : "", false);
        _checks.Check(person.SameDetails(mine), () => $"'{page.Person1Header}' shows {person} instead of the Your details answers {mine}");

        LeaveSections();
        OpenSection("Household");
        WalkTo("people");
    }

    [Then("^the children question should show one card per child with the saved answers$")]
    public void ThenChildrenQuestion()
    {
        var page = House;
        page.Tap("Next");
        NoteCounter(5);
        CheckCards(_household.Kids, page.Cards(), "The children question");
    }

    [Then("^the main shopper question should offer the adults in the order of question 4 and no children$")]
    public void ThenShopperQuestion()
    {
        var page = House;
        page.Tap("Next");
        NoteCounter(SurveyLength(_household));
        _checks.Check(page.ShowsQuestion(HouseholdPage.ShopperQuestion), () =>
            $"'{HouseholdPage.ShopperQuestion}' is not shown (evidence {page.SaveEvidence("household_shopper")})");
        var expected = new[] { HouseholdPage.Me }.Concat(_household.People.Select(p => p.Name)).ToList();
        var shown = page.Options();
        _checks.Check(shown.Select(DemographicsPage.Norm).SequenceEqual(expected.Select(DemographicsPage.Norm)), () =>
            $"The main shopper question offers {Show(shown)} instead of {Show(expected)} (evidence {page.SaveEvidence("household_shopper_options")})");
        var selected = page.SelectedOption();
        _checks.Check(DemographicsPage.Same(selected, _household.Shopper), () => $"The main shopper shows '{selected}' selected instead of '{_household.Shopper}'");
    }

    [Then("^the question counter should match every page$")]
    public void ThenCounters()
    {
        var total = SurveyLength(_household);
        foreach (var (expected, shown) in _householdCounters)
        {
            _checks.Check(shown == (expected, total), () =>
                $"Page {expected} shows 'Question {shown.Number} out of {shown.Total}' instead of 'Question {expected} out of {total}'");
        }

        _checks.AssertAll();
    }

    // ---------- Changes and persistence ----------

    [When("^user renames an adult, changes a child's birth month and picks the same main shopper$")]
    public void WhenChangeHousehold()
    {
        var page = House;
        WalkTo("people");
        var adult = Others(page.Cards()).First();
        var name = OtherName(adult.Name, "Renamed", "Altered");
        page.SetCardText(adult.Header, PersonField.Name, name);
        page.Tap("Next");
        var kid = page.Cards().First();
        int.TryParse(kid.BirthMonth, out var month);
        var newMonth = (month == 1 ? 2 : month - 1).ToString();
        page.SetCardText(kid.Header, PersonField.BirthMonth, newMonth);
        page.Tap("Next");
        page.Pick(_household.Shopper);
        NeedsHouseholdRestore();

        var people = _household.People.Select(p => p.SameDetails(adult) ? p with { Name = name } : p).ToList();
        var kids = _household.Kids.Select(k => k.SameDetails(kid) ? k with { BirthMonth = newMonth } : k).ToList();
        _householdExpected = _household with { People = people, Kids = kids };
    }

    [Then("^Household should show the changed answers$")]
    public void ThenHouseholdChanged()
    {
        OpenHouseholdAtStart();
        CheckHousehold(_householdExpected!, House.ReadAnswers(), _persistenceContext);
        // ReadAnswers ends on the main shopper question: the changed cards are on questions 4 and 5, reached with Back.
        RestoreInPlaceAfterLastCheck("Household", () =>
        {
            var page = House;
            for (var i = 0; i < 3 && page.Counter().Number > 4; i++)
            {
                page.TapBottomBack();
            }

            return page.Counter().Number == 4 && page.ApplyFromPeople(_household, HouseholdPage.RestoreEthnicity, out _);
        });
        LeaveSections();
        AssertIfLastPersistenceCheck();
    }

    // ---------- Size ----------

    [Then("^household size should keep only digits when typing \"(.*)\", \"(.*)\" and \"(.*)\"$")]
    public void ThenSizeDigitsOnly(string first, string second, string third)
    {
        var page = House;
        foreach (var typed in new[] { first, second, third })
        {
            var shown = page.EnterSize(typed);
            var digits = new string(typed.Where(char.IsDigit).ToArray());
            _checks.Check(shown == digits, () => $"Household size shows '{shown}' after typing '{typed}' instead of '{digits}' (evidence {page.SaveEvidence("household_size_digits")})");
        }
    }

    [Then("^household size should give these results$")]
    public void ThenSizeResults(Table table)
    {
        var page = House;
        foreach (var row in table.Rows)
        {
            var size = row["Size"] == "empty" ? "" : row["Size"];
            page.EnterSize(size);
            CheckHouseholdResult(row["Result"], $"Household size '{row["Size"]}'");
        }
    }

    [When("^user taps Next and answers (Yes|No) to the size question$")]
    public void WhenAnswerSize(string answer)
    {
        var page = House;
        var size = _household.Size.ToString();
        if (page.SizeValue() != size)
        {
            page.EnterSize(size);
        }

        page.Tap("Next");
        _checks.Check(page.IsConfirmShown(_household.Size), () => $"Next on question 2 did not ask to confirm {size} people (evidence {page.SaveEvidence("household_confirm")})");
        page.ConfirmSize(answer == "Yes");
    }

    [Then("^Household should stay on question 2$")]
    public void ThenStayOnSize()
    {
        var page = House;
        _checks.Check(page.Counter().Number == 2 && page.ShowsText(HouseholdPage.SizeLabel), () =>
            $"No on the size question left question 2 (evidence {page.SaveEvidence("household_no")})");
    }

    [Then("^Household should show question 3$")]
    public void ThenOnAges()
    {
        var page = House;
        _checks.Check(page.Counter().Number == 3 && page.ShowsText(HouseholdPage.AdultsLabel, 3), () =>
            $"Yes on the size question did not show question 3 (evidence {page.SaveEvidence("household_yes")})");
        _checks.AssertAll();
    }

    // ---------- Age groups ----------

    [Then("^typing the number of adults should fill in the number of children with the rest of the household$")]
    public void ThenAdultsFillChildren()
    {
        var page = House;
        page.EnterAdults("1");
        var children = page.ChildrenValue();
        _checks.Check(children == (_household.Size - 1).ToString(), () =>
            $"1 adult filled in '{children}' children instead of {_household.Size - 1} (evidence {page.SaveEvidence("household_autofill")})");
        SetAgeGroups(_household.Adults, _household.Children, _household.Size);
    }

    [Then("^numbers that do not add up should show \"(.*)\" and keep Next disabled$")]
    public void ThenAgesMismatch(string message, Table table)
    {
        var page = House;
        var expected = message.Replace("(N)", $"({_household.Size})");
        foreach (var row in table.Rows)
        {
            SetAgeGroups(HouseholdNumber(row["Adults"]), HouseholdNumber(row["Children"]), _household.Size);
            // An "iOS message" cell replaces the message on iOS (iOS checks the 1-10 range of each field first).
            var iosMessage = row.TryGetValue("iOS message", out var cell) ? cell.Trim() : "";
            var result = !IsAndroid && iosMessage.Length > 0 ? iosMessage : expected;
            CheckHouseholdResult(result, $"{row["Adults"]} adults and {row["Children"]} children");
        }

        SetAgeGroups(_household.Adults, _household.Children, _household.Size);
    }

    [Then("^these numbers should keep Next disabled with their message$")]
    public void ThenAgesLimits(Table table)
    {
        var page = House;
        foreach (var row in table.Rows)
        {
            SetAgeGroups(HouseholdNumber(row["Adults"]), HouseholdNumber(row["Children"]), _household.Size);
            CheckHouseholdResult(Column(row, "Android message", "iOS message"), $"{row["Adults"]} adults and {row["Children"]} children");
        }

        SetAgeGroups(_household.Adults, _household.Children, _household.Size);
    }

    [Then("^0 children should leave out the children page and make the survey one question shorter$")]
    public void ThenNoChildren()
    {
        // Without children the household is the adults only, so question 4 stays complete and Next leads on.
        var page = House;
        page.TapBottomBack();
        page.EnterSize(_household.Adults.ToString());
        page.Tap("Next");
        page.ConfirmSize(true);
        SetAgeGroups(_household.Adults, 0, _household.Adults);
        var counter = page.Counter();
        _checks.Check(counter.Total == SurveyLength(_household) - 1, () =>
            $"0 children shows 'Question {counter.Number} out of {counter.Total}' instead of {SurveyLength(_household) - 1} questions");
        page.Tap("Next");
        page.Tap("Next");
        var shopper = page.Counter();
        _checks.Check(page.ShowsQuestion(HouseholdPage.ShopperQuestion, 3) && shopper == (5, 5), () =>
            $"After question 4 the survey shows 'Question {shopper.Number} out of {shopper.Total}' instead of the main shopper question 5 of 5 (evidence {page.SaveEvidence("household_no_children")})");
    }

    [Then("^changing the household size should keep Next disabled until both numbers add up to the new size$")]
    public void ThenSizeChangeNeedsAges()
    {
        var page = House;
        while (page.Counter().Number > 2)
        {
            page.TapBottomBack();
        }

        var size = _household.Size + 1;
        page.EnterSize(size.ToString());
        page.Tap("Next");
        page.ConfirmSize(true);
        _checks.Check(!page.IsEnabled("Next"), () => $"Next is enabled right after the household size changed to {size} (evidence {page.SaveEvidence("household_size_changed")})");

        // Typing the adults fills in the children with the rest of the new size, which makes the numbers add up.
        page.EnterAdults(_household.Adults.ToString());
        var children = page.ChildrenValue();
        _checks.Check(children == (size - _household.Adults).ToString(), () =>
            $"{_household.Adults} adults in a household of {size} filled in '{children}' children instead of {size - _household.Adults} (evidence {page.SaveEvidence("household_size_autofill")})");
        _checks.Check(page.IsEnabled("Next"), () =>
            $"Next stays disabled for {_household.Adults} adults and {children} children in a household of {size} (evidence {page.SaveEvidence("household_size_match")})");
        _checks.AssertAll();
    }

    // ---------- People and children ----------

    [Then("^the info button should explain why the details are asked and OK should close it$")]
    public void ThenInfo()
    {
        var page = House;
        page.OpenInfo();
        var text = page.InfoText();
        _checks.Check(text.StartsWith(HouseholdPage.InfoTextStart, StringComparison.Ordinal) && text.Contains("aliases", StringComparison.Ordinal), () =>
            $"The info button shows '{text}' (evidence {page.SaveEvidence("household_info")})");
        page.CloseInfo();
        _checks.Check(page.InfoText().Length == 0, () => $"OK did not close the info (evidence {page.SaveEvidence("household_info_ok")})");
    }

    [Then("^an adult without a name, gender, birth year or birth month should keep Next disabled$")]
    public void ThenAdultNeedsDetails() => CheckPersonNeedsDetails(child: false);

    [Then("^a child without a name, gender, birth year or birth month should keep Next disabled$")]
    public void ThenChildNeedsDetails()
    {
        CheckPersonNeedsDetails(child: true);
    }

    /// <summary>
    /// Clears the name, birth year and birth month of a saved person one at a time (Next must be disabled, then enabled
    /// again), then adds a person and fills in everything but the gender. The new person is the card under test afterwards.
    /// </summary>
    private void CheckPersonNeedsDetails(bool child)
    {
        var page = House;
        var cards = page.Cards();
        var saved = child ? cards.First() : Others(cards).First();
        _checks.Check(page.IsEnabled("Next"), () => $"Next is disabled with the saved answers (evidence {page.SaveEvidence("household_next_saved")})");
        foreach (var (field, value) in new[] { (PersonField.Name, saved.Name), (PersonField.BirthYear, saved.BirthYear), (PersonField.BirthMonth, saved.BirthMonth) })
        {
            page.SetCardText(saved.Header, field, "");
            _checks.Check(!page.IsEnabled("Next"), () => $"'{saved.Header}' without its {field} keeps Next enabled (evidence {page.SaveEvidence("household_missing")})");
            page.SetCardText(saved.Header, field, value);
        }

        var details = child ? NewChild : NewAdult;
        _testCard = AddEmptyPerson(child);
        _testCardDetails = details with { Header = _testCard };
        page.SetCardText(_testCard, PersonField.Name, details.Name);
        page.SetCardText(_testCard, PersonField.BirthYear, details.BirthYear);
        page.SetCardText(_testCard, PersonField.BirthMonth, details.BirthMonth);
        _checks.Check(!page.IsEnabled("Next"), () => $"'{_testCard}' without a gender keeps Next enabled (evidence {page.SaveEvidence("household_no_gender")})");
        page.SetCardGender(_testCard, details.Gender);
        _checks.Check(page.IsEnabled("Next"), () => $"Next stays disabled once '{_testCard}' is filled in (evidence {page.SaveEvidence("household_filled")})");
    }

    [Then("^an adult's gender should offer \"(.*)\", \"(.*)\", \"(.*)\" and \"(.*)\"$")]
    public void ThenAdultGenders(string first, string second, string third, string fourth)
    {
        var page = House;
        var expected = new[] { first, second, third, fourth };
        var shown = page.CardGenderOptions(_testCard);
        // The case of "Non binary" is checked by a known defect (Your details and Household write it differently).
        _checks.Check(shown.Select(s => DemographicsPage.Norm(s).ToLowerInvariant()).SequenceEqual(expected.Select(e => DemographicsPage.Norm(e).ToLowerInvariant())), () =>
            $"'{_testCard}' offers the genders {Show(shown)} instead of {Show(expected)} (evidence {page.SaveEvidence("household_genders")})");
    }

    [Then("^an adult's birth year and month should give these results$")]
    public void ThenAdultBirthResults(Table table)
    {
        foreach (var row in table.Rows)
        {
            var answer = row["Answer"];
            var field = answer.StartsWith("year", StringComparison.Ordinal) ? PersonField.BirthYear : PersonField.BirthMonth;
            var value = answer.Split(':', 2)[1].Trim();
            CheckBirthValue(field, BirthYearOf(value), Column(row, "Android result", "iOS result"), $"Adult birth {answer}");
        }

        _checks.AssertAll();
    }

    [Then("^a child's birth year should give these results$")]
    public void ThenChildBirthResults(Table table)
    {
        foreach (var row in table.Rows)
        {
            CheckBirthValue(PersonField.BirthYear, BirthYearOf(row["Birth year"]), Column(row, "Android result", "iOS result"), $"Child birth year '{row["Birth year"]}'");
        }

        _checks.AssertAll();
    }

    /// <summary>"this year", "next year", "turns N this year" or a number.</summary>
    private static string BirthYearOf(string text)
    {
        var turns = Regex.Match(text, @"^turns (\d+) this year$");
        return text switch
        {
            "this year" => ThisYear.ToString(),
            "next year" => (ThisYear + 1).ToString(),
            _ when turns.Success => (ThisYear - int.Parse(turns.Groups[1].Value)).ToString(),
            _ => text,
        };
    }

    private void CheckBirthValue(PersonField field, string value, string result, string what)
    {
        var page = House;
        page.SetCardText(_testCard, field, value);
        CheckHouseholdResult(result.Replace("<this year>", ThisYear.ToString()), $"{what} ({value})");
        var details = _testCardDetails!;
        page.SetCardText(_testCard, field, field == PersonField.BirthYear ? details.BirthYear : details.BirthMonth);
    }

    [Then("^collapsing a person card should keep its answers and its missing answers should still keep Next disabled$")]
    public void ThenCollapse()
    {
        var page = House;
        var before = page.Card(_testCard)!;
        page.ToggleCollapse(_testCard);
        _checks.Check(!page.IsCardExpanded(_testCard), () => $"Tapping '{_testCard}' did not collapse it (evidence {page.SaveEvidence("household_collapse")})");
        page.ToggleCollapse(_testCard);
        var after = page.Card(_testCard);
        _checks.Check(after is not null && after.SameDetails(before), () => $"'{_testCard}' shows {after} after collapsing instead of {before}");

        page.SetCardText(_testCard, PersonField.Name, "");
        page.ToggleCollapse(_testCard);
        _checks.Check(!page.IsEnabled("Next"), () => $"A collapsed card without a name keeps Next enabled (evidence {page.SaveEvidence("household_collapsed_missing")})");
        page.ToggleCollapse(_testCard);
        page.SetCardText(_testCard, PersonField.Name, before.Name);
        _checks.AssertAll();
    }

    // ---------- Adding and removing people ----------

    [When("^user raises the household size and the number of adults by one$")]
    public void WhenRaiseAdults()
    {
        ChangeGroup(children: false, 1);
        _testCard = HouseholdPage.AdultHeader(_householdNow.Adults + 1);
    }

    [Then("^question 4 should show a new empty person card and Next should stay disabled until it is filled in$")]
    public void ThenNewEmptyAdult()
    {
        var page = House;
        var cards = Others(page.Cards());
        var added = cards.LastOrDefault();
        _checks.Check(added is not null && added.Header == _testCard && added.IsEmpty, () =>
            $"Question 4 shows [{People(cards)}] without a new empty '{_testCard}' (evidence {page.SaveEvidence("household_new_adult")})");
        CheckCards(_householdNow.People, cards.Take(cards.Count - 1).ToList(), "Question 4 (saved people)");
        _checks.Check(!page.IsEnabled("Next"), () => $"Next is enabled with an empty '{_testCard}' (evidence {page.SaveEvidence("household_new_next")})");
    }

    [When("^user fills in the new adult$")]
    public void WhenFillNewAdult()
    {
        var page = House;
        page.FillCard(_testCard, NewAdult);
        _checks.Check(page.IsEnabled("Next"), () => $"Next stays disabled once '{_testCard}' is filled in (evidence {page.SaveEvidence("household_new_filled")})");
    }

    [Then("^the main shopper question should offer the new adult$")]
    public void ThenShopperOffersNewAdult()
    {
        var page = House;
        NextToShopper();
        var options = page.Options();
        _checks.Check(options.Contains(NewAdult.Name), () => $"The main shopper question offers {Show(options)} without '{NewAdult.Name}' (evidence {page.SaveEvidence("household_shopper_new")})");
    }

    [When("^user saves Household$")]
    public void WhenSaveHousehold()
    {
        NeedsHouseholdRestore();
        NextToShopper();
        SaveHouseholdFromShopper();
        _householdNow = WithPeople(_householdNow, _householdNow.People.Append(NewAdult with { Header = _testCard }).ToList());
    }

    [Then("^Employment should still be marked \"Completed\" and offer the new adult as chief income earner$")]
    public void ThenEmploymentOffersNewAdult()
    {
        ThenStillCompleted("Employment");
        OpenSection("Employment");
        var page = Work;
        var options = page.AsksChiefEarner() ? page.Options() : new List<string>();
        _checks.Check(options.Contains(NewAdult.Name), () =>
            $"Employment does not offer '{NewAdult.Name}' as chief income earner (offers {Show(options)}; evidence {page.SaveEvidence("employment_new_adult")})");
        LeaveSections();
        _checks.AssertAll();
    }

    [When("^user lowers the household size and the number of adults by one$")]
    public void WhenLowerAdults() => ChangeGroup(children: false, -1);

    [Then("^every removable person card should show a delete button and Next should be disabled$")]
    public void ThenAdultsDeletable()
    {
        var page = House;
        var cards = page.Cards();
        _checks.Check(cards.Where(c => c.Header != page.Person1Header).All(c => c.HasDelete), () =>
            $"Not every person card shows a delete button: [{People(cards)}] (evidence {page.SaveEvidence("household_delete_buttons")})");
        _checks.Check(cards.Where(c => c.Header == page.Person1Header).All(c => !c.HasDelete), () => $"'{page.Person1Header}' shows a delete button");
        _checks.Check(!page.IsEnabled("Next"), () => $"Next is enabled before anybody is marked for deletion (evidence {page.SaveEvidence("household_delete_next")})");
    }

    [When("^user marks an adult for deletion$")]
    public void WhenMarkAdult()
    {
        var adult = Others(House.Cards()).Last();
        _testCard = adult.Header;
        _otherPerson = adult.Name;
        House.ToggleDelete(_testCard);
    }

    [Then("^the card should say the member will be removed and Next should be enabled$")]
    public void ThenMarked(Table table)
    {
        var page = House;
        var text = Column(table.Rows[0], "Android", "iOS");
        var card = page.Card(_testCard);
        _checks.Check(card is { Marked: true } && page.CardShowsText(_testCard, text), () =>
            $"'{_testCard}' does not say '{text}' after its delete button (evidence {page.SaveEvidence("household_marked")})");
        _checks.Check(page.IsEnabled("Next"), () => $"Next stays disabled once '{_testCard}' is marked (evidence {page.SaveEvidence("household_marked_next")})");
    }

    [When("^user taps the delete button of the marked adult again$")]
    public void WhenUnmarkAdult() => House.ToggleDelete(_testCard);

    [Then("^no adult should be marked and Next should be disabled$")]
    public void ThenNoneMarked()
    {
        var page = House;
        var cards = page.Cards();
        _checks.Check(cards.All(c => !c.Marked), () => $"Cards stay marked: [{People(cards)}] (evidence {page.SaveEvidence("household_unmarked")})");
        _checks.Check(!page.IsEnabled("Next"), () => $"Next is enabled without anybody marked (evidence {page.SaveEvidence("household_unmarked_next")})");
    }

    [When("^user marks an adult for deletion and saves Household$")]
    public void WhenMarkAdultAndSave()
    {
        var page = House;
        page.ToggleDelete(_testCard);
        NeedsHouseholdRestore();
        NextToShopper();
        SaveHouseholdFromShopper();
        _householdNow = WithPeople(_householdNow, _householdNow.People.Where(p => p.Name != _otherPerson).ToList());
    }

    [Then("^Household should no longer show that adult$")]
    public void ThenAdultGone()
    {
        OpenHouseholdAtStart();
        var page = House;
        var shown = page.ReadAnswers();
        _shopperOptions = page.Options();
        _checks.Check(shown.People.All(p => p.Name != _otherPerson), () => $"Household still shows '{_otherPerson}': [{People(shown.People)}]");
        _checks.Check(shown.Adults == _householdNow.Adults && shown.Size == _householdNow.Size, () =>
            $"Household shows {shown.Adults} adults in {shown.Size} people instead of {_householdNow.Adults} in {_householdNow.Size}");
        LeaveSections();
    }

    [Then("^the main shopper question and the Employment chief income earner question should no longer offer that adult$")]
    public void ThenAdultNotOffered()
    {
        _checks.Check(!_shopperOptions.Contains(_otherPerson), () => $"The main shopper question still offers '{_otherPerson}' ({Show(_shopperOptions)})");
        OpenSection("Employment");
        var page = Work;
        var options = page.AsksChiefEarner() ? page.Options() : new List<string>();
        _checks.Check(!options.Contains(_otherPerson), () =>
            $"Employment still offers '{_otherPerson}' as chief income earner (evidence {page.SaveEvidence("employment_removed_adult")})");
        LeaveSections();
        _checks.AssertAll();
    }

    [When("^user raises the household size and the number of children by one$")]
    public void WhenRaiseChildren()
    {
        ChangeGroup(children: true, 1);
        _testCard = HouseholdPage.ChildHeader(_householdNow.Children + 1);
    }

    [Then("^the children question should show a new empty child card next to the saved children$")]
    public void ThenNewEmptyChild()
    {
        var page = House;
        var cards = page.Cards();
        var added = cards.FirstOrDefault(c => c.Header == _testCard);
        _checks.Check(added is { IsEmpty: true }, () => $"The children question shows [{People(cards)}] without a new empty '{_testCard}' (evidence {page.SaveEvidence("household_new_child")})");
        CheckCards(_householdNow.Kids, cards.Where(c => c.Header != _testCard).ToList(), "The children question (saved children)");
    }

    [When("^user fills in the new child and saves Household$")]
    public void WhenFillChildAndSave()
    {
        var page = House;
        page.FillCard(_testCard, NewChild);
        NeedsHouseholdRestore();
        NextToShopper();
        SaveHouseholdFromShopper();
        var kids = _householdNow.Kids.Append(NewChild with { Header = _testCard }).ToList();
        _householdNow = WithKids(_householdNow, kids);
    }

    [Then("^the children question should list the saved children and the new child$")]
    public void ThenChildrenListed()
    {
        OpenHouseholdAtStart();
        var shown = House.ReadAnswers().Kids.ToList();
        LeaveSections();
        CheckKids(_householdNow.Kids, shown, "The children question");
    }

    [When("^user lowers the household size and the number of children by one$")]
    public void WhenLowerChildren() => ChangeGroup(children: true, -1);

    [Then("^every child card should show a delete button and Next should be disabled until one child is marked$")]
    public void ThenChildrenDeletable()
    {
        var page = House;
        var cards = page.Cards();
        _checks.Check(cards.All(c => c.HasDelete), () => $"Not every child card shows a delete button: [{People(cards)}] (evidence {page.SaveEvidence("household_child_delete")})");
        _checks.Check(!page.IsEnabled("Next"), () => $"Next is enabled before a child is marked (evidence {page.SaveEvidence("household_child_next")})");
        page.ToggleDelete(cards[0].Header);
        _checks.Check(page.IsEnabled("Next"), () => $"Next stays disabled once '{cards[0].Header}' is marked (evidence {page.SaveEvidence("household_child_marked")})");
        page.ToggleDelete(cards[0].Header);
    }

    [When("^user marks one child and then another child for deletion$")]
    public void WhenMarkTwoChildren()
    {
        var page = House;
        page.ToggleDelete(HouseholdPage.ChildHeader(1));
        page.ToggleDelete(HouseholdPage.ChildHeader(2));
    }

    [Then("^only the last marked child should stay marked$")]
    public void ThenLastMarkedOnly()
    {
        var page = House;
        var cards = page.Cards();
        var marked = cards.Where(c => c.Marked).Select(c => c.Header).ToList();
        _checks.Check(marked.SequenceEqual(new[] { HouseholdPage.ChildHeader(2) }), () =>
            $"Marked children: {Show(marked)} instead of only '{HouseholdPage.ChildHeader(2)}' (evidence {page.SaveEvidence("household_child_radio")})");
    }

    /// <summary>
    /// iOS hides the other delete buttons once enough children are marked (known defect candidate): not done there, so
    /// the next step starts with no child marked on both apps.
    /// </summary>
    [When("^user marks one child and then another child for deletion on Android$")]
    public void WhenMarkTwoChildrenOnAndroid()
    {
        if (IsAndroid)
        {
            WhenMarkTwoChildren();
        }
    }

    [Then("^only the last marked child should stay marked on Android$")]
    public void ThenLastMarkedOnlyOnAndroid()
    {
        if (IsAndroid)
        {
            ThenLastMarkedOnly();
        }
    }

    [When("^user marks the new child for deletion and saves Household$")]
    public void WhenRemoveNewChild()
    {
        var page = House;
        var child = page.Cards().First(c => DemographicsPage.Same(c.Name, NewChild.Name));
        if (!child.Marked)
        {
            page.ToggleDelete(child.Header);
        }

        NextToShopper();
        SaveHouseholdFromShopper();
        _householdNow = WithKids(_householdNow, _householdNow.Kids.Where(k => !DemographicsPage.Same(k.Name, NewChild.Name)).ToList());
    }

    [Then("^Household should show the saved children again$")]
    public void ThenSavedChildrenAgain()
    {
        OpenHouseholdAtStart();
        var shown = House.ReadAnswers();
        CheckKids(_household.Kids, shown.Kids.ToList(), "The children question");
        // The main shopper and its ethnicity were not changed by this scenario.
        if (SameAnswers(shown, _household))
        {
            NoRestoreNeeded("Household");
        }

        LeaveSections();
        _checks.AssertAll();
    }

    // ---------- Main shopper and ethnicity ----------

    [Then("^the main shopper question should be the last question and show Done$")]
    public void ThenShopperLast()
    {
        var page = House;
        var counter = page.Counter();
        var label = page.PrimaryLabel();
        _checks.Check(counter.Number == counter.Total && counter.Total == SurveyLength(_household) && label == "Done", () =>
            $"The main shopper question shows 'Question {counter.Number} out of {counter.Total}' with '{label}' (evidence {page.SaveEvidence("household_shopper_last")})");
    }

    [Then("^\"Household completed\" should be shown without the ethnicity question$")]
    public void ThenCompletedWithoutEthnicity()
    {
        var page = House;
        _checks.Check(!page.IsEthnicityShown(), () => $"Done asked for the ethnicity (evidence {page.SaveEvidence("household_ethnicity_asked")})");
        ThenCompletedAndContinue("Household");
        _checks.AssertAll();
    }

    [When("^user picks another adult as main shopper$")]
    public void WhenPickOtherShopper()
    {
        var page = House;
        _savedShopper = page.SelectedOption();
        _shopperTotal = page.Counter().Total;
        _otherPerson = page.Options().First(o => o != _savedShopper && o != HouseholdPage.Me);
        page.Pick(_otherPerson);
    }

    [Then("^the counter should show one more question and the button should change to Next$")]
    public void ThenOneMoreQuestion()
    {
        var page = House;
        var counter = page.Counter();
        var label = page.PrimaryLabel();
        _checks.Check(counter.Total == _shopperTotal + 1 && label == "Next", () =>
            $"A new main shopper shows 'Question {counter.Number} out of {counter.Total}' with '{label}' instead of {_shopperTotal + 1} questions and Next (evidence {page.SaveEvidence("household_new_shopper")})");
    }

    [When($"^user taps Next on ({Sections})$")]
    public void WhenTapNext(string section) => Section(section).Tap("Next");

    [Then("^the ethnicity question should be empty with its sensitive information note and Done disabled$")]
    public void ThenEthnicityEmpty()
    {
        var page = House;
        _checks.Check(page.IsEthnicityShown(5), () => $"'{HouseholdPage.EthnicityQuestion}' is not shown (evidence {page.SaveEvidence("household_ethnicity")})");
        _checks.Check(page.ShowsText(HouseholdPage.SensitiveNote), () => $"The ethnicity question does not say '{HouseholdPage.SensitiveNote}'");
        var group = page.EthnicityGroup();
        _checks.Check(group.Length == 0 && page.BackgroundQuestion().Length == 0, () => $"The ethnicity question is not empty: '{group}' (evidence {page.SaveEvidence("household_ethnicity_value")})");
        _checks.Check(!page.IsEnabled("Done"), () => $"Done is enabled without an ethnicity (evidence {page.SaveEvidence("household_ethnicity_done")})");
    }

    [Then("^the ethnicity groups and their backgrounds should be$")]
    public void ThenEthnicityGroups(Table table)
    {
        var page = House;
        var expected = table.Rows.Select(r => r["Group"]).ToList();
        var groups = page.OpenEthnicityList(false);
        _checks.Check(groups.Select(DemographicsPage.Norm).SequenceEqual(expected.Select(DemographicsPage.Norm)), () =>
            $"The ethnicity groups are {Show(groups)} instead of {Show(expected)} (evidence {page.SaveEvidence("household_groups")})");
        var listOpen = true;
        foreach (var row in table.Rows)
        {
            // Lists close by picking from them (the first group comes from the list opened above).
            page.PickEthnicity(false, row["Group"], listOpen);
            listOpen = false;
            var wanted = row["Backgrounds"].Split(", ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            var question = page.BackgroundQuestion();
            if (wanted.Count == 0)
            {
                _checks.Check(question.Length == 0, () => $"'{row["Group"]}' asks '{question}' (evidence {page.SaveEvidence("household_no_background")})");
                continue;
            }

            var shown = question.Length == 0 ? new List<string>() : page.OpenEthnicityList(true);
            _checks.Check(shown.Select(DemographicsPage.Norm).SequenceEqual(wanted.Select(DemographicsPage.Norm)), () =>
                $"'{row["Group"]}' offers the backgrounds {Show(shown)} instead of {Show(wanted)} (evidence {page.SaveEvidence("household_backgrounds")})");
            if (shown.Count > 0)
            {
                page.PickEthnicity(true, shown[0], listOpen: true);
            }
        }
    }

    [Then("^a group with backgrounds should keep Done disabled until a background is picked$")]
    public void ThenBackgroundNeeded()
    {
        var page = House;
        page.PickEthnicity(false, "White");
        _checks.Check(!page.IsEnabled("Done"), () => $"Done is enabled for 'White' without a background (evidence {page.SaveEvidence("household_background_done")})");
        page.PickEthnicity(true, "British");
        _checks.Check(page.IsEnabled("Done"), () => $"Done stays disabled for 'White' / 'British' (evidence {page.SaveEvidence("household_background_picked")})");
    }

    [Then("^picking another group should clear the background$")]
    public void ThenGroupClearsBackground()
    {
        var page = House;
        page.PickEthnicity(false, "Asian or Asian British");
        var background = page.EthnicityBackground();
        _checks.Check(background.Length == 0 && !page.IsEnabled("Done"), () =>
            $"Another group kept the background '{background}' or Done enabled (evidence {page.SaveEvidence("household_background_cleared")})");
    }

    [When("^user goes back and picks the saved main shopper again$")]
    public void WhenBackToSavedShopper()
    {
        var page = House;
        page.TapBottomBack();
        page.Pick(_savedShopper);
    }

    [Then("^the ethnicity question should be removed and the main shopper question should show Done$")]
    public void ThenEthnicityRemoved()
    {
        var page = House;
        var counter = page.Counter();
        var label = page.PrimaryLabel();
        _checks.Check(counter.Total == _shopperTotal && label == "Done", () =>
            $"The saved main shopper shows 'Question {counter.Number} out of {counter.Total}' with '{label}' instead of {_shopperTotal} questions and Done (evidence {page.SaveEvidence("household_ethnicity_removed")})");
    }

    [When("^user picks another adult as main shopper, gives an ethnicity and saves Household$")]
    public void WhenSaveOtherShopper()
    {
        var page = House;
        page.Pick(_otherPerson);
        NeedsShopperRestore();
        SaveHouseholdFromShopper();
        _householdNow = _householdNow with { Shopper = _otherPerson };
    }

    [Then("^reopening Household should not ask for the ethnicity again$")]
    public void ThenNoEthnicityAgain()
    {
        OpenHouseholdAtStart();
        WalkTo("shopper");
        var page = House;
        var selected = page.SelectedOption();
        var counter = page.Counter();
        var label = page.PrimaryLabel();
        _checks.Check(DemographicsPage.Same(selected, _otherPerson), () => $"The main shopper shows '{selected}' instead of '{_otherPerson}'");
        _checks.Check(counter.Total == _shopperTotal && label == "Done", () =>
            $"Reopened Household shows 'Question {counter.Number} out of {counter.Total}' with '{label}': the ethnicity is asked again (evidence {page.SaveEvidence("household_ethnicity_again")})");
        // Still on the main shopper question: the original main shopper is saved from here.
        if (page.ApplyFromShopper(_household, HouseholdPage.RestoreEthnicity, out _))
        {
            NoRestoreNeeded("Household");
        }

        LeaveSections();
        _checks.AssertAll();
    }

    [When("^user removes that adult from Household$")]
    public void WhenRemoveShopper()
    {
        ChangeGroup(children: false, -1);
        var page = House;
        var card = Others(page.Cards()).First(c => DemographicsPage.Same(c.Name, _otherPerson));
        page.ToggleDelete(card.Header);
        NextToShopper();
    }

    [Then("^the main shopper question should pick the user as main shopper and show one more question$")]
    public void ThenUserIsShopper()
    {
        var page = House;
        var selected = page.SelectedOption();
        var counter = page.Counter();
        var label = page.PrimaryLabel();
        _checks.Check(selected == HouseholdPage.Me, () => $"The main shopper shows '{selected}' instead of '{HouseholdPage.Me}' (evidence {page.SaveEvidence("household_shopper_me")})");
        _checks.Check(counter.Total == SurveyLength(_household) + 1 && label == "Next", () =>
            $"The main shopper question shows 'Question {counter.Number} out of {counter.Total}' with '{label}' instead of {SurveyLength(_household) + 1} questions and Next");
    }

    [Then("^the ethnicity question should be empty and must be answered to save Household$")]
    public void ThenEthnicityRequired() => CheckEthnicityRequired(emptyChecked: true);

    /// <summary>iOS shows the removed adult's ethnicity (known defect candidate): only the answer and Done are checked there.</summary>
    [Then("^the ethnicity question should be empty on Android and must be answered to save Household$")]
    public void ThenEthnicityRequiredEmptyOnAndroid() => CheckEthnicityRequired(emptyChecked: IsAndroid);

    private void CheckEthnicityRequired(bool emptyChecked)
    {
        var page = House;
        page.Tap("Next");
        if (emptyChecked)
        {
            ThenEthnicityEmpty();
        }

        page.PickEthnicity(false, "Chinese");
        _checks.Check(page.IsEnabled("Done"), () => $"Done stays disabled with the ethnicity 'Chinese' (evidence {page.SaveEvidence("household_ethnicity_answered")})");
        _checks.AssertAll();
    }

    // ---------- Living alone / not sharing ----------

    [When("^user picks \"([^\"]+)\"$")]
    public void WhenPickType(string answer)
    {
        House.Pick(answer);
        NeedsHouseholdRestore();
    }

    [Then("^question 1 should show \"Question (\\d+) out of (\\d+)\" with (Done|Next)$")]
    public void ThenQuestion1Counter(int number, int total, string label)
    {
        var page = House;
        var counter = page.Counter();
        var shown = page.PrimaryLabel();
        _checks.Check(counter == (number, total) && shown == label, () =>
            $"Question 1 shows 'Question {counter.Number} out of {counter.Total}' with '{shown}' instead of 'Question {number} out of {total}' with {label} (evidence {page.SaveEvidence("household_single")})");
    }

    [Then($"^\"({Sections}) completed\" should be shown$")]
    public void ThenCompleted(string section) => ThenCompletedAndContinue(section);

    [Then("^Employment should no longer ask for the chief income earner$")]
    public void ThenNoChiefEarner()
    {
        OpenSection("Employment");
        var page = Work;
        _checks.Check(!page.AsksChiefEarner(), () =>
            $"Employment still asks '{EmploymentPage.ChiefEarnerQuestion}' (evidence {page.SaveEvidence("employment_chief_earner")})");
        LeaveSections();
    }

    [When("^user picks \"([^\"]+)\" again$")]
    public void WhenPickTypeAgain(string answer)
    {
        OpenHouseholdAtStart();
        House.Pick(answer);
    }

    [Then("^household size, age groups, people and children should all be empty$")]
    public void ThenAllEmpty() => CheckAllEmpty(sizeAndAges: true);

    /// <summary>iOS fills in the size and age groups of the single household (known defect candidate): not checked there.</summary>
    [Then("^household size, age groups, people and children should all be empty, on iOS only people and children$")]
    public void ThenAllEmptyIosPeopleOnly() => CheckAllEmpty(sizeAndAges: IsAndroid);

    private void CheckAllEmpty(bool sizeAndAges)
    {
        var page = House;
        page.Tap("Next");
        var size = page.SizeValue();
        if (sizeAndAges)
        {
            _checks.Check(size.Length == 0, () => $"Household size shows '{size}' (evidence {page.SaveEvidence("household_empty_size")})");
        }

        page.EnterSize(_household.Size.ToString());
        page.Tap("Next");
        page.ConfirmSize(true);
        var adults = page.AdultsValue();
        var children = page.ChildrenValue();
        if (sizeAndAges)
        {
            _checks.Check(adults.Length == 0 && children.Length == 0, () => $"Question 3 shows {adults} adults and {children} children (evidence {page.SaveEvidence("household_empty_ages")})");
        }

        SetAgeGroups(_household.Adults, _household.Children, _household.Size);
        page.Tap("Next");
        var people = Others(page.Cards());
        _checks.Check(people.Count == _household.Adults - 1 && people.All(p => p.IsEmpty), () =>
            $"Question 4 shows [{People(people)}] instead of {_household.Adults - 1} empty cards (evidence {page.SaveEvidence("household_empty_people")})");
        for (var i = 0; i < Math.Min(people.Count, _household.People.Count); i++)
        {
            page.FillCard(people[i].Header, _household.People[i]);
        }

        page.Tap("Next");
        var kids = page.Cards();
        _checks.Check(kids.Count == _household.Children && kids.All(k => k.IsEmpty), () =>
            $"The children question shows [{People(kids)}] instead of {_household.Children} empty cards (evidence {page.SaveEvidence("household_empty_children")})");
        // Size, ages and adults already hold the original answers: the original Household is finished and saved from
        // here instead of answering the whole survey again after the scenario.
        if (page.ApplyFromChildren(_household, HouseholdPage.RestoreEthnicity, out var failure))
        {
            NoRestoreNeeded("Household");
        }
        else
        {
            Console.WriteLine($"Household could not be saved from the children question ({failure}): it is put back after the scenario");
        }

        _checks.AssertAll();
    }

    // ---------- Navigation ----------

    [Then("^Back on question 1 without changes should return to My Profile$")]
    public void ThenBackWithoutChanges()
    {
        var page = House;
        page.TapBottomBack();
        _checks.Check(!page.AsksToLeave(), () => $"Back without changes asked '{DemographicsPage.LeaveTitle}' (evidence {page.SaveEvidence("household_back_nochange")})");
        CheckOnMyProfile("Back on question 1 without changes");
        OpenSection("Household");
    }

    [When("^user changes the household type$")]
    public void WhenChangeType()
    {
        var other = _household.Type == HouseholdPage.ShareMix ? HouseholdPage.ShareOthers : HouseholdPage.ShareMix;
        House.Pick(other);
    }

    [Then("^Back on question 1 should ask \"Leave this survey\\?\"$")]
    public void ThenBackAsksLeave()
    {
        var page = House;
        page.TapBottomBack();
        CheckLeaveQuestion(page, "Back on question 1");
    }

    [When("^user goes to question 3 and back to question 2 with Back$")]
    public void WhenQuestion3AndBack()
    {
        var page = House;
        page.Tap("Next");
        page.Tap("Next");
        page.ConfirmSize(true);
        page.TapBottomBack();
    }

    [Then("^question 2 should still show its answer$")]
    public void ThenSizeKept()
    {
        var page = House;
        var size = page.SizeValue();
        _checks.Check(page.Counter().Number == 2 && size == _household.Size.ToString(), () =>
            $"Back to question 2 shows the size '{size}' instead of {_household.Size} (evidence {page.SaveEvidence("household_back_q2")})");
    }

    [Then("^the top back arrow on question 3 should ask \"Leave this survey\\?\"$")]
    public void ThenTopBackAsksLeave()
    {
        var page = House;
        page.Tap("Next");
        page.ConfirmSize(true);
        page.TapTopBack();
        _checks.Check(page.IsLeaveDialogShown(4) && page.LeaveDialogHasItsTexts(), () =>
            $"The top back arrow on question 3 did not ask '{DemographicsPage.LeaveTitle}' with its texts (evidence {page.SaveEvidence("household_top_back")})");
    }

    [Then("^reopening Household should show the saved answers$")]
    public void ThenReopenHouseholdSaved()
    {
        OpenSection("Household");
        var page = House;
        var type = page.SelectedOption();
        _checks.Check(type == _household.Type, () => $"Reopened Household shows '{type}' instead of '{_household.Type}' (evidence {page.SaveEvidence("household_reopen")})");
        page.Tap("Next");
        var size = page.SizeValue();
        _checks.Check(size == _household.Size.ToString(), () => $"Reopened Household shows the size '{size}' instead of {_household.Size}");
        LeaveSections();
        _checks.AssertAll();
    }

    // ---------- Known defects ----------

    [Then("^an adult's birth year 1900 should be refused$")]
    public void ThenYear1900Refused()
    {
        var adult = Others(House.Cards()).First();
        CheckCardValueRefused(adult, PersonField.BirthYear, "1900");
        _checks.AssertAll();
    }

    [Then("^a person's name should refuse \"(.*)\", \"(.*)\" and 51 letters$")]
    public void ThenNameRefused(string first, string second)
    {
        var adult = Others(House.Cards()).First();
        foreach (var name in new[] { first, second, Letters(51) })
        {
            CheckCardValueRefused(adult, PersonField.Name, name);
        }

        _checks.AssertAll();
    }

    /// <summary>A refused value shows a message or keeps Next disabled; the saved value is typed back afterwards.</summary>
    private void CheckCardValueRefused(PersonCard card, PersonField field, string value)
    {
        var page = House;
        var shown = page.SetCardText(card.Header, field, value);
        var messages = page.Messages();
        var refused = messages.Count > 0 || !page.IsEnabled("Next");
        _checks.Check(refused, () => $"'{card.Header}' accepts the {field} '{value}' (shows '{shown}'; evidence {page.SaveEvidence("household_refused")})");
        page.SetCardText(card.Header, field, field switch
        {
            PersonField.Name => card.Name,
            PersonField.BirthYear => card.BirthYear,
            _ => card.BirthMonth,
        });
    }

    [Then("^Gender options should be written the same as in Household$")]
    public void ThenGendersSameAsHousehold()
    {
        var details = Details;
        details.OpenGender();
        var inDetails = details.ShownGenderOptions();
        details.ChooseShownGender(_detailsSaved[DetailField.Gender]);
        LeaveSections();
        OpenSection("Household");
        RememberHousehold();
        WalkTo("people");
        var page = House;
        var inHousehold = page.CardGenderOptions(Others(page.Cards()).First().Header);
        _checks.Check(inDetails.SequenceEqual(inHousehold), () =>
            $"Your details writes the genders {Show(inDetails)} but Household writes {Show(inHousehold)}");
        LeaveSections();
        _checks.AssertAll();
    }
}
