using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;
using Q = Shoppix.MobileApp.Automation.Pages.Demographics.EmploymentQuestion;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>
/// My Profile > Employment. The saved answers of the account are read once per run (the first time a scenario opens
/// Employment, kept in the baseline file of the run target) and every scenario that saves Employment puts them back
/// afterwards (<see cref="EmploymentPage.Apply"/>). The scenarios need an account whose Household has two or more adults
/// (so the chief income earner question is asked).
/// </summary>
public sealed partial class DemographicsSteps
{
    private const string EmployedStatus = "Employed - over 30 hours a week";

    // The saved Employment answers of each account when the run started.
    private static readonly Dictionary<string, EmploymentAnswers> EmploymentBaselines = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Q[] AfterStatus = { Q.Working, Q.Benefits, Q.Occupation, Q.Company, Q.Manual, Q.Qualification, Q.Workforce, Q.Staff };

    private EmploymentAnswers? _employment;
    private EmploymentAnswers _employmentNow = null!;

    // Answers given before "user taps Done on Employment": saved once Done is tapped.
    private EmploymentAnswers? _employmentPending;
    private List<EmploymentScreen> _employmentScreens = new();
    private string _firstChief = "";
    private string _otherChief = "";
    private string _employedStatus = EmployedStatus;
    private string _changedIncome = "";

    /// <summary>Answers of an employed chief income earner (every question of the survey).</summary>
    private static EmploymentAnswers EmployedAnswers(string chief) => new(
        chief, "£20,000 - £29,999", EmployedStatus, "Yes", "Yes", "Engineer", "Retail", "Non-manual", "Degree", "25 - 199", "1 - 4");

    /// <summary>The questions the survey asks for these answers, in order.</summary>
    private static List<Q> PathOf(EmploymentAnswers answers)
    {
        var path = new List<Q>();
        if (answers.Chief.Length > 0)
        {
            path.Add(Q.Chief);
        }

        path.Add(Q.Income);
        path.Add(Q.Status);
        if (answers.IsEmployed)
        {
            path.AddRange(AfterStatus);
        }
        else if (DemographicsPage.Same(answers.Status, EmploymentPage.Retired))
        {
            path.Add(Q.Benefits);
            if (DemographicsPage.Same(answers.Benefits, "No"))
            {
                path.AddRange(AfterStatus.SkipWhile(q => q != Q.Occupation));
            }
        }

        return path;
    }

    /// <summary>The answers the survey keeps for <paramref name="answers"/> (those of questions it does not ask left out).</summary>
    private static EmploymentAnswers Asked(EmploymentAnswers answers) => answers.Only(PathOf(answers));

    private static Q QuestionOf(string text) =>
        EmploymentPage.Questions.First(q => DemographicsPage.Same(q.Value, text)).Key;

    private static EmploymentAnswers NoChange => new("", "", "");

    /// <summary>
    /// The saved answers the scenarios start from: read once from the app and kept in the baseline file of the run target.
    /// The first Employment scenario of a run compares the app with it and puts it back first when they differ.
    /// Employment is opened again at question 1.
    /// </summary>
    private void RememberEmployment()
    {
        if (!EmploymentBaselines.TryGetValue(_account.Email, out var saved))
        {
            var stored = ProfileAccount.LoadBaseline<EmploymentAnswers>("employment");
            var shown = Work.ReadAnswers();
            LeaveSections();
            OpenSection("Employment");
            if (stored is null)
            {
                saved = shown;
                if (saved.Chief.Length > 0 && saved.Status.Length > 0)
                {
                    ProfileAccount.SaveBaseline("employment", saved);
                }
            }
            else
            {
                saved = stored;
                if (!SameEmployment(shown, saved))
                {
                    Console.WriteLine($"Employment of {_account.Email} differs from its baseline ({shown}): putting back {saved}");
                    Require(Work.Apply(saved, out var failure), () => failure);
                    OpenSection("Employment");
                }
            }

            EmploymentBaselines[_account.Email] = saved;
            Console.WriteLine($"Employment answers of {_account.Email}: {saved}");
        }

        Require(saved.Chief.Length > 0 && saved.Status.Length > 0, () =>
            $"Employment scenarios need a saved Employment with a chief income earner (Household with two or more adults); {_account.Email} has: {saved} " +
            $"(fix the account or {ProfileAccount.BaselinePath("employment")})");
        _employment = saved;
        _employmentNow = saved;
    }

    private static bool SameEmployment(EmploymentAnswers a, EmploymentAnswers b) =>
        Enum.GetValues<Q>().All(q => DemographicsPage.Same(a.Get(q), b.Get(q)));

    private void NeedsEmploymentRestore() => NeedsRestore("Employment", RestoreEmployment);

    private void RestoreEmployment()
    {
        OpenSection("Employment");
        if (!Work.Apply(_employment!, out var failure))
        {
            throw new InvalidOperationException(failure);
        }
    }

    /// <summary>Employment open at its first question (opened again when it is not).</summary>
    private void OpenEmploymentAtStart()
    {
        var page = Work;
        if (page.IsDisplayed(1) && page.CurrentQuestion() is Q.Chief)
        {
            return;
        }

        LeaveSections();
        OpenSection("Employment");
    }

    /// <summary>From the question shown to <paramref name="question"/> with the answers shown.</summary>
    private void GoToEmploymentQuestion(Q question, EmploymentAnswers? answers = null)
    {
        Require(Work.Walk(answers ?? NoChange, out _, out var failure, stopAt: question), () => failure);
    }

    /// <summary>Checks the answers shown (from <paramref name="from"/> on) against the expected answers.</summary>
    private void CheckEmployment(EmploymentAnswers expected, EmploymentAnswers shown, string context, Q from = Q.Chief)
    {
        var asked = PathOf(expected);
        foreach (var question in Enum.GetValues<Q>().Where(q => q >= from))
        {
            var want = asked.Contains(question) ? expected.Get(question) : "";
            var got = shown.Get(question);
            _checks.Check(DemographicsPage.Same(got, want), () => want.Length == 0
                ? $"{context}: Employment asks '{EmploymentPage.Questions[question]}' (shows '{got}'), which it should not for {expected}"
                : $"{context}: '{EmploymentPage.Questions[question]}' shows '{got}' instead of '{want}'");
        }
    }

    /// <summary>Opens Employment when needed, reads every answer and checks them; Employment is left afterwards.</summary>
    private void CheckSavedEmployment(EmploymentAnswers expected, string context)
    {
        OpenEmploymentAtStart();
        var shown = Work.ReadAnswers();
        CheckEmployment(expected, shown, context);
        LeaveSections();
    }

    /// <summary>"£0 - £9,999", then every £10,000 band up to <paramref name="upTo"/> (e.g. "£70,000+").</summary>
    private static List<string> IncomeOptions(string first, string upTo)
    {
        var top = int.Parse(System.Text.RegularExpressions.Regex.Match(upTo, @"\d+").Value) / 10;
        var list = new List<string> { first };
        list.AddRange(Enumerable.Range(1, top - 1).Select(k => $"£{k}0,000 - £{k}9,999"));
        list.Add(upTo);
        return list;
    }

    private void CheckOptions(Q question, IReadOnlyList<string> expected)
    {
        var screen = _employmentScreens.FirstOrDefault(s => s.Question == question);
        var shown = screen?.Options ?? Array.Empty<string>();
        _checks.Check(shown.Count == expected.Count && shown.Zip(expected).All(p => DemographicsPage.Same(p.First, p.Second)), () =>
            $"'{EmploymentPage.Questions[question]}' offers {Show(shown.ToList())} instead of {Show(expected.ToList())}");
    }

    // ---------- Questions and options ----------

    [When("^user answers Employment as an employed chief income earner$")]
    public void WhenAnswerEmployed()
    {
        var target = EmployedAnswers(_employmentNow.Chief);
        Require(Work.Walk(target, out var screens, out var failure, record: true), () => failure);
        _employmentScreens = screens;
        _employmentPending = target;
    }

    [Then("^Employment should ask these questions in order$")]
    public void ThenEmploymentQuestions(Table table)
    {
        var screens = _employmentScreens;
        _checks.Check(screens.Count == table.Rows.Count, () =>
            $"Employment asked {screens.Count} questions instead of {table.Rows.Count}: [{string.Join(" | ", screens.Select(s => EmploymentPage.Questions[s.Question]))}]");
        for (var i = 0; i < Math.Min(screens.Count, table.Rows.Count); i++)
        {
            var screen = screens[i];
            var row = table.Rows[i];
            var number = i + 1;
            _checks.Check(DemographicsPage.Same(screen.QuestionText, row["Question"]), () =>
                $"Question {number} is '{EmploymentPage.Questions[screen.Question]}' instead of '{row["Question"]}'");
            var type = AnswerType(screen);
            _checks.Check(type == row["Answer type"], () =>
                $"Question {number} '{row["Question"]}' is answered as '{type}' (options {Show(screen.Options.ToList())}) instead of '{row["Answer type"]}'");
            // Before the status is answered the counter follows the saved status (e.g. "out of 3" for Full time education).
            var total = screen.Question >= Q.Status ? table.Rows.Count : screen.Counter.Total;
            _checks.Check(screen.Counter == (number, total), () =>
                $"Question {number} shows 'Question {screen.Counter.Number} out of {screen.Counter.Total}' instead of 'Question {number} out of {total}'");
        }

        var last = screens.LastOrDefault();
        _checks.Check(last?.Button == "Done", () => $"The last question shows '{last?.Button}' instead of Done");
    }

    private static string AnswerType(EmploymentScreen screen)
    {
        if (screen.IsText)
        {
            return "text";
        }

        if (screen.Options.Count == 2 && DemographicsPage.Same(screen.Options[0], "Yes") && DemographicsPage.Same(screen.Options[1], "No"))
        {
            return "Yes or No";
        }

        if (screen.Question == Q.Chief && screen.Options.Count >= 2 && DemographicsPage.Same(screen.Options[0], HouseholdPage.Me))
        {
            return "adults";
        }

        return screen.Options.Count >= 2 ? "one option" : $"{screen.Options.Count} options";
    }

    [Then("^income should offer \"(.+)\" up to \"(.+)\" and \"(.+)\"$")]
    public void ThenIncomeOptions(string first, string upTo, string last)
    {
        var expected = IncomeOptions(first, upTo);
        expected.Add(last);
        CheckOptions(Q.Income, expected);
    }

    [Then("^employment status should offer three \"Employed\" options, \"Full time education\", \"Retired\" and two \"Not working\" options$")]
    public void ThenStatusOptions() => CheckOptions(Q.Status, EmploymentPage.StatusOptions);

    [Then("^the other questions should offer their options$")]
    public void ThenOtherOptions(Table table)
    {
        foreach (var row in table.Rows)
        {
            var question = row["Question"].Trim() switch
            {
                "manual" => Q.Manual,
                "workforce" => Q.Workforce,
                "staff" => Q.Staff,
                var other => throw new ArgumentException($"Unknown Employment question '{other}'"),
            };
            CheckOptions(question, row["Options"].Split(',').Select(o => o.Trim()).ToList());
        }
    }

    /// <summary>Answers given before Done count as saved (put back after the scenario).</summary>
    private void OnEmploymentDone()
    {
        if (_employmentPending is { } pending)
        {
            NeedsEmploymentRestore();
            _employmentNow = pending;
            _employmentPending = null;
        }
    }

    // ---------- Saving ----------

    [When("^user changes the income and the occupation and taps Done$")]
    public void WhenChangeIncomeAndOccupation()
    {
        var basis = _employmentNow.IsEmployed ? _employmentNow : EmployedAnswers(_employmentNow.Chief);
        var target = basis with
        {
            Income = OtherIncome(_employmentNow.Income),
            Occupation = DemographicsPage.Same(basis.Occupation, "Engineer") ? "Teacher" : "Engineer",
        };
        Require(Work.Walk(target, out _, out var failure), () => failure);
        _employmentPending = target;
        WhenTapDone("Employment");
    }

    private static string OtherIncome(string current) =>
        DemographicsPage.Same(current, "£30,000 - £39,999") ? "£40,000 - £49,999" : "£30,000 - £39,999";

    [Then("^Employment should show the changed answers$")]
    public void ThenEmploymentChanged()
    {
        CheckSavedEmployment(_employmentNow, _persistenceContext);
        AssertIfLastPersistenceCheck();
    }

    [Then("^reopening Employment should show the saved answers$")]
    public void ThenReopenEmployment()
    {
        LeaveSections();
        CheckSavedEmployment(_employmentNow, "Opened again after leaving");
        _checks.AssertAll();
    }

    // ---------- Employment status ----------

    [Then("^each employment status should show Done on this question$")]
    public void ThenStatusLengths(Table table)
    {
        // The questions before the status do not change between rows. After a short survey (Done 1-3 questions after the
        // status) the status question is reached again with Back, cheaper than leaving and walking from question 1 again.
        int? beforeStatus = null;
        var afterStatus = int.MaxValue;
        foreach (var row in table.Rows)
        {
            var status = row["Status"].Trim();
            var benefits = row["State benefits only"].Trim();
            var doneOn = int.Parse(row["Done on"]);
            var what = benefits.Length > 0 ? $"'{status}' with state benefits only '{benefits}'" : $"'{status}'";
            var page = Work;
            if (beforeStatus is null || afterStatus > 3 || !page.BackTo(Q.Status))
            {
                OpenEmploymentAtStart();
                beforeStatus = null;
            }

            var target = EmployedAnswers(_employmentNow.Chief) with { Income = "", Status = status, Benefits = benefits.Length > 0 ? benefits : "Yes" };
            if (!page.Walk(target, out var screens, out var failure))
            {
                _checks.Fail($"{what}: {failure}");
                beforeStatus = null;
                continue;
            }

            if (beforeStatus is null)
            {
                var index = screens.FindIndex(s => s.Question == Q.Status);
                beforeStatus = index < 0 ? null : index;
            }
            else
            {
                screens.InsertRange(0, Enumerable.Repeat(screens[0], beforeStatus.Value));
            }

            afterStatus = screens.Count - 1 - (beforeStatus ?? 0);
            _checks.Check(screens.Count == doneOn, () =>
                $"{what}: Done is shown on question {screens.Count} ('{EmploymentPage.Questions[screens[^1].Question]}') instead of question {doneOn}");
            if (IsAndroid)
            {
                // iOS keeps "out of 11" on the shorter surveys (see the feature).
                var counter = page.Counter();
                _checks.Check(counter == (doneOn, doneOn), () =>
                    $"{what}: the last question shows 'Question {counter.Number} out of {counter.Total}' instead of 'Question {doneOn} out of {doneOn}' (evidence {page.SaveEvidence("employment_status_counter")})");
            }
        }
    }

    [Given("^user is logged in with the profile account and Employment is saved as employed$")]
    public void GivenEmployed()
    {
        GivenOnSection("Employment");
        if (_employmentNow.IsEmployed)
        {
            return;
        }

        var target = EmployedAnswers(_employmentNow.Chief);
        NeedsEmploymentRestore();
        Require(Work.Apply(target, out var failure), () => failure);
        _employmentNow = target;
        OpenSection("Employment");
    }

    [When("^user picks \"(.+)\" and then an \"Employed\" status again without saving$")]
    public void WhenPickStatusAndBack(string status)
    {
        var page = Work;
        GoToEmploymentQuestion(Q.Status);
        page.Choose(status);
        page.Choose(_employmentNow.Status);
    }

    [Then("^the questions after the employment status should still show their saved answers$")]
    public void ThenAfterStatusKept()
    {
        var page = Work;
        page.Next();
        var shown = page.ReadAnswers();
        CheckEmployment(_employmentNow, shown, "After picking another status and the saved one again", Q.Working);
    }

    [Then("^answering No to working in the last 6 months or to state benefits should not change the number of questions$")]
    public void ThenNoKeepsLength()
    {
        var page = Work;
        var path = PathOf(_employmentNow);
        foreach (var question in new[] { Q.Working, Q.Benefits })
        {
            if (!page.BackTo(question))
            {
                _checks.Fail($"'{EmploymentPage.Questions[question]}' could not be reached with Back (evidence {page.SaveEvidence("employment_back")})");
                return;
            }

            page.Choose("No");
            if (!page.Walk(NoChange, out var screens, out var failure))
            {
                _checks.Fail($"After answering No to '{EmploymentPage.Questions[question]}': {failure}");
                continue;
            }

            var total = path.IndexOf(question) + screens.Count;
            _checks.Check(total == path.Count, () =>
                $"After answering No to '{EmploymentPage.Questions[question]}' Employment has {total} questions instead of {path.Count}");
        }
    }

    [When("^user saves Employment with \"(.+)\"$")]
    public void WhenSaveWithStatus(string status)
    {
        var page = Work;
        if (page.CurrentQuestion() is null)
        {
            OpenEmploymentAtStart();
        }

        if (!page.BackTo(Q.Status))
        {
            OpenEmploymentAtStart();
            GoToEmploymentQuestion(Q.Status);
        }

        page.Choose(status);
        NeedsEmploymentRestore();
        _employedStatus = _employmentNow.IsEmployed ? _employmentNow.Status : EmployedStatus;
        Require(SaveSection(page, "Employment", out var failure), () => failure);
        _employmentNow = new EmploymentAnswers(_employmentNow.Chief, _employmentNow.Income, status);
    }

    [When("^user picks an \"Employed\" status again$")]
    public void WhenPickEmployedAgain()
    {
        OpenEmploymentAtStart();
        GoToEmploymentQuestion(Q.Status);
        Work.Choose(_employedStatus);
    }

    [Then("^the questions after the employment status should be empty$")]
    public void ThenAfterStatusEmpty()
    {
        var page = Work;
        var answers = EmployedAnswers(_employmentNow.Chief);
        page.Next();
        foreach (var question in AfterStatus)
        {
            if (page.CurrentQuestion() != question)
            {
                _checks.Fail($"'{EmploymentPage.Questions[question]}' is not shown (evidence {page.SaveEvidence("employment_after_status")})");
                break;
            }

            var shown = page.Answer(question);
            var enabled = page.IsPrimaryEnabled();
            _checks.Check(shown.Length == 0 && !enabled, () =>
                $"After saving '{_employmentNow.Status}', '{EmploymentPage.Questions[question]}' shows '{shown}' with the button {(enabled ? "enabled" : "disabled")} instead of empty (evidence {page.SaveEvidence("employment_not_empty")})");
            page.SetAnswer(question, answers.Get(question));
            if (page.IsLastQuestion(question))
            {
                break;
            }

            page.Next();
        }

        LeaveSections();
    }

    // ---------- Text answers ----------

    [Then("^each text question should keep Next disabled when empty, refuse 1 character with \"(.+)\" and accept 2 characters$")]
    public void ThenTextAnswers(string message, Table table)
    {
        var page = Work;
        foreach (var row in table.Rows)
        {
            var question = QuestionOf(row["Question"]);
            GoToEmploymentQuestion(question);
            var saved = page.TextAnswer();
            var name = $"'{row["Question"]}'";

            page.EnterText("");
            var placeholder = page.Placeholder();
            var expectedPlaceholder = Column(row, "Android placeholder", "iOS placeholder");
            _checks.Check(DemographicsPage.Same(placeholder, expectedPlaceholder), () =>
                $"{name} shows the placeholder '{placeholder}' instead of '{expectedPlaceholder}' (evidence {page.SaveEvidence("employment_placeholder")})");
            _checks.Check(!page.IsEnabled("Next"), () => $"{name}: Next is enabled with an empty answer (evidence {page.SaveEvidence("employment_empty")})");

            page.EnterText("A");
            _checks.Check(page.ShowsText(message, 2) && !page.IsEnabled("Next"), () =>
                $"{name}: 1 character is not refused with '{message}' (shown {Show(page.Messages())}, Next {(page.IsEnabled("Next") ? "enabled" : "disabled")}; evidence {page.SaveEvidence("employment_1_char")})");

            page.EnterText("AB");
            _checks.Check(!page.ShowsText(message) && page.IsEnabled("Next"), () =>
                $"{name}: 2 characters are not accepted (shown {Show(page.Messages())}, Next {(page.IsEnabled("Next") ? "enabled" : "disabled")}; evidence {page.SaveEvidence("employment_2_chars")})");

            page.EnterText(saved);
        }

        LeaveSections();
        _checks.AssertAll();
    }

    // ---------- Chief income earner ----------

    /// <summary>The adults of Household in question 4 order: the user ("Me") first, then the others by name.</summary>
    private List<string> HouseholdAdults()
    {
        if (!HouseholdBaselines.ContainsKey(_account.Email))
        {
            LeaveSections();
            OpenSection("Household");
            RememberHousehold();
            LeaveSections();
        }

        return new[] { HouseholdPage.Me }.Concat(HouseholdBaselines[_account.Email].People.Select(p => p.Name)).ToList();
    }

    [Then("^the chief income earner question should offer the adults of Household in the same order$")]
    public void ThenChiefOptions()
    {
        var adults = HouseholdAdults();
        OpenEmploymentAtStart();
        var page = Work;
        var options = page.Options();
        _checks.Check(options.Count == adults.Count && options.Zip(adults).All(p => DemographicsPage.Same(p.First, p.Second)), () =>
            $"The chief income earner question offers {Show(options)} instead of the Household adults {Show(adults)} (evidence {page.SaveEvidence("employment_chief_options")})");
        _firstChief = _employmentNow.Chief;
        _otherChief = options.FirstOrDefault(o => !DemographicsPage.Same(o, _firstChief)) ?? "";
    }

    [When("^user picks another adult as chief income earner$")]
    public void WhenPickOtherChief()
    {
        var page = Work;
        Require(_otherChief.Length > 0, () => "Household has no other adult to pick as chief income earner");
        page.Choose(_otherChief);
        page.Next();
    }

    [Then("^the questions after it should be empty$")]
    public void ThenAfterChiefEmpty()
    {
        var page = Work;
        foreach (var question in new[] { Q.Income, Q.Status })
        {
            if (page.CurrentQuestion() != question)
            {
                _checks.Fail($"'{EmploymentPage.Questions[question]}' is not shown after the chief income earner changed (evidence {page.SaveEvidence("employment_after_chief")})");
                break;
            }

            var shown = page.Answer(question);
            var enabled = page.IsPrimaryEnabled();
            _checks.Check(shown.Length == 0 && !enabled, () =>
                $"After changing the chief income earner, '{EmploymentPage.Questions[question]}' shows '{shown}' with the button {(enabled ? "enabled" : "disabled")} instead of empty (evidence {page.SaveEvidence("employment_chief_not_empty")})");
            if (question == Q.Income)
            {
                page.Choose(EmployedAnswers("").Income);
                page.Next();
            }
        }
    }

    [When("^user picks the saved chief income earner again$")]
    public void WhenPickSavedChief()
    {
        var page = Work;
        Require(page.BackTo(Q.Chief), () => $"The chief income earner question could not be reached with Back (evidence {page.SaveEvidence("employment_back_chief")})");
        page.Choose(_firstChief);
        page.Next();
    }

    [Then("^the questions after it should show their saved answers$")]
    public void ThenAfterChiefKept()
    {
        var shown = Work.ReadAnswers();
        CheckEmployment(_employmentNow, shown, "After picking the saved chief income earner again", Q.Income);
    }

    [When("^user picks another adult as chief income earner, answers every question and saves Employment$")]
    public void WhenSaveOtherChief()
    {
        Require(_otherChief.Length > 0, () => "Household has no other adult to pick as chief income earner");
        LeaveSections();
        OpenSection("Employment");
        var target = EmployedAnswers(_otherChief);
        NeedsEmploymentRestore();
        Require(Work.Apply(target, out var failure), () => failure);
        _employmentNow = target;
    }

    [When("^user picks the first chief income earner again$")]
    public void WhenPickFirstChiefAgain()
    {
        OpenEmploymentAtStart();
        var page = Work;
        page.Choose(_firstChief);
        page.Next();
    }

    // ---------- Household changes ----------

    [When("^user adds an adult to Household$")]
    public void WhenAddAdultToHousehold()
    {
        LeaveSections();
        OpenSection("Household");
        RememberHousehold();
        WhenRaiseAdults();
        WhenFillNewAdult();
        WhenSaveHousehold();
        _otherPerson = NewAdult.Name;
    }

    [Then("^the chief income earner question should offer the new adult and keep the saved chief income earner$")]
    public void ThenChiefOffersNewAdult()
    {
        LeaveSections();
        OpenSection("Employment");
        RememberEmployment();
        var page = Work;
        var options = page.Options();
        var selected = page.SelectedOption();
        _checks.Check(options.Contains(NewAdult.Name), () =>
            $"The chief income earner question offers {Show(options)} without '{NewAdult.Name}' (evidence {page.SaveEvidence("employment_new_adult")})");
        _checks.Check(DemographicsPage.Same(selected, _employmentNow.Chief), () =>
            $"The chief income earner question shows '{selected}' instead of the saved '{_employmentNow.Chief}' (evidence {page.SaveEvidence("employment_chief_kept")})");
        LeaveSections();
    }

    [When("^user removes an adult who is not the chief income earner from Household$")]
    public void WhenRemoveNonChief()
    {
        WhenLowerAdults();
        // The app does not keep the new adult last (run dm_and_rs2: 'Person 3' was Partner), so it is found by name.
        var added = Others(House.Cards()).FirstOrDefault(c => DemographicsPage.Same(c.Name, NewAdult.Name));
        Require(added is not null, () => $"The added adult '{NewAdult.Name}' is not shown on question 4 (evidence {House.SaveEvidence("household_added_adult")})");
        _testCard = added!.Header;
        _otherPerson = added.Name;
        WhenMarkAdultAndSave();
        // Removing the adult this scenario added saves the original Household again.
        if (SameAnswers(_householdNow, _household))
        {
            NoRestoreNeeded("Household");
        }
    }

    // ---------- Navigation ----------

    [When("^user changes the income and goes to the next question$")]
    public void WhenChangeIncomeAndNext()
    {
        var page = Work;
        GoToEmploymentQuestion(Q.Income);
        _changedIncome = OtherIncome(_employmentNow.Income);
        page.Choose(_changedIncome);
        page.Next();
    }

    [When("^user goes back with Back$")]
    public void WhenBottomBack() => Work.TapBottomBack();

    [Then("^the income question should still show the changed answer$")]
    public void ThenIncomeKept()
    {
        var page = Work;
        var question = page.CurrentQuestion();
        var shown = question == Q.Income ? page.SelectedOption() : "";
        _checks.Check(question == Q.Income && DemographicsPage.Same(shown, _changedIncome), () =>
            $"Back shows {(question is { } q ? $"'{EmploymentPage.Questions[q]}'" : "no question")} with '{shown}' instead of the income question with '{_changedIncome}' (evidence {page.SaveEvidence("employment_back_income")})");
    }

    [Then("^the top back arrow without changes should return to My Profile without asking$")]
    public void ThenTopBackWithoutChanges()
    {
        var section = Work.SurveyState().Section;
        Require(section is not null, () => $"No My Profile section is open (evidence {Work.SaveEvidence("top_back")})");
        var page = Section(section!);
        page.TapTopBack();
        _checks.Check(!page.AsksToLeave(), () =>
            $"The top back arrow on {section} without changes asked '{DemographicsPage.LeaveTitle}' (evidence {page.SaveEvidence("leave_no_changes")})");
        LeaveSections();
        CheckOnMyProfile($"The top back arrow on {section} without changes");
        OpenSection(section!);
    }

    [Then("^the top back arrow should ask \"Leave this survey\\?\"$")]
    public void ThenTopBackAsks()
    {
        var section = Work.SurveyState().Section;
        Require(section is not null, () => $"No My Profile section is open (evidence {Work.SaveEvidence("top_back")})");
        var page = Section(section!);
        page.TapTopBack();
        CheckLeaveQuestion(page, $"The top back arrow on {section}");
    }

    // ---------- Known defects ----------

    [When("^user picks a chief income earner$")]
    public void WhenPickAChief()
    {
        var page = Work;
        var other = page.Options().FirstOrDefault(o => !DemographicsPage.Same(o, _employmentNow.Chief));
        Require(other is not null, () => "Household has no other adult to pick as chief income earner");
        page.Choose(other!);
    }

    [Then("^the button should show Next$")]
    public void ThenButtonNext()
    {
        var page = Work;
        var label = page.PrimaryLabel();
        _checks.Check(label == "Next", () => $"The chief income earner question shows '{label}' instead of Next (evidence {page.SaveEvidence("employment_chief_label")})");
        LeaveSections();
        _checks.AssertAll();
    }

    [Given("^user is logged in with the profile account and on the Employment question \"(.+)\"$")]
    public void GivenOnEmploymentQuestion(string text)
    {
        GivenOnSection("Employment");
        var target = _employmentNow.IsEmployed ? NoChange : EmployedAnswers("") with { Income = "" };
        GoToEmploymentQuestion(QuestionOf(text), target);
    }

    [Then("^an answer of only spaces should be refused$")]
    public void ThenSpacesRefused()
    {
        var page = Work;
        page.EnterText("   ");
        var refused = !page.IsEnabled("Next") || page.Messages().Count > 0;
        _checks.Check(refused, () => $"An answer of only spaces is accepted (evidence {page.SaveEvidence("employment_spaces")})");
    }

    [Then("^an answer of 300 characters should be refused$")]
    public void ThenLongRefused()
    {
        var page = Work;
        var shown = page.EnterText(new string('a', 300));
        var refused = shown.Length < 300 || !page.IsEnabled("Next") || page.Messages().Count > 0;
        _checks.Check(refused, () => $"An answer of 300 characters is accepted (evidence {page.SaveEvidence("employment_300")})");
        LeaveSections();
        _checks.AssertAll();
    }
}
