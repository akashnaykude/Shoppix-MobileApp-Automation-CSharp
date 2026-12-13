using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>The Employment questions, in the order the survey asks them.</summary>
public enum EmploymentQuestion
{
    Chief,
    Income,
    Status,
    Working,
    Benefits,
    Occupation,
    Company,
    Manual,
    Qualification,
    Workforce,
    Staff,
}

/// <summary>
/// Employment answers; "" for a question the survey does not ask (or, as a target, a question whose shown answer is kept).
/// </summary>
public sealed record EmploymentAnswers(
    string Chief,
    string Income,
    string Status,
    string Working = "",
    string Benefits = "",
    string Occupation = "",
    string Company = "",
    string Manual = "",
    string Qualification = "",
    string Workforce = "",
    string Staff = "")
{
    public string Get(EmploymentQuestion question) => question switch
    {
        EmploymentQuestion.Chief => Chief,
        EmploymentQuestion.Income => Income,
        EmploymentQuestion.Status => Status,
        EmploymentQuestion.Working => Working,
        EmploymentQuestion.Benefits => Benefits,
        EmploymentQuestion.Occupation => Occupation,
        EmploymentQuestion.Company => Company,
        EmploymentQuestion.Manual => Manual,
        EmploymentQuestion.Qualification => Qualification,
        EmploymentQuestion.Workforce => Workforce,
        _ => Staff,
    };

    public EmploymentAnswers With(EmploymentQuestion question, string answer) => question switch
    {
        EmploymentQuestion.Chief => this with { Chief = answer },
        EmploymentQuestion.Income => this with { Income = answer },
        EmploymentQuestion.Status => this with { Status = answer },
        EmploymentQuestion.Working => this with { Working = answer },
        EmploymentQuestion.Benefits => this with { Benefits = answer },
        EmploymentQuestion.Occupation => this with { Occupation = answer },
        EmploymentQuestion.Company => this with { Company = answer },
        EmploymentQuestion.Manual => this with { Manual = answer },
        EmploymentQuestion.Qualification => this with { Qualification = answer },
        EmploymentQuestion.Workforce => this with { Workforce = answer },
        _ => this with { Staff = answer },
    };

    /// <summary>Only the answers of these questions (the others "").</summary>
    public EmploymentAnswers Only(IEnumerable<EmploymentQuestion> questions)
    {
        var kept = questions.ToHashSet();
        var result = new EmploymentAnswers("", "", "");
        foreach (var question in Enum.GetValues<EmploymentQuestion>().Where(kept.Contains))
        {
            result = result.With(question, Get(question));
        }

        return result;
    }

    public bool IsEmployed => Status.StartsWith("Employed", StringComparison.Ordinal);

    public override string ToString() => string.Join("; ", Enum.GetValues<EmploymentQuestion>()
        .Where(q => Get(q).Length > 0).Select(q => $"{q} '{Get(q)}'"));
}

/// <summary>One question of the survey as shown.</summary>
public sealed record EmploymentScreen(
    EmploymentQuestion Question,
    string QuestionText,
    (int Number, int Total) Counter,
    bool IsText,
    IReadOnlyList<string> Options,
    string Placeholder,
    string Answer,
    string Button);

/// <summary>
/// My Profile &gt; Employment survey (discovery dp/e*, E*, B25; ip/iz0-jd0). Question 1 is the chief income earner (only
/// when Household has two or more adults; its options are those adults), then income and employment status. Employed:
/// 11 questions; Full time education / Not working: the status is the last question; Retired: the state benefits question
/// follows (Yes: last, No: 10 questions). Occupation, company type and qualification are free text (iOS suggests answers);
/// the others are choice cards. Each screen is recognised by its question text, as iOS keeps "out of 11" on short surveys.
/// Android shows "Done" on the chief income earner question although more questions follow (known defect).
/// </summary>
public abstract class EmploymentPage : DemographicsPage
{
    public const string ChiefEarnerQuestion = "Who is the chief income earner in your household?";
    public const string AtLeast2 = "Please enter at least 2 characters";
    public const string Retired = "Retired";

    public static readonly IReadOnlyDictionary<EmploymentQuestion, string> Questions = new Dictionary<EmploymentQuestion, string>
    {
        [EmploymentQuestion.Chief] = ChiefEarnerQuestion,
        [EmploymentQuestion.Income] = "What is your combined household income per annum?",
        [EmploymentQuestion.Status] = "What is the Highest Earner's employment status?",
        [EmploymentQuestion.Working] = "Is the Highest Earner currently working, or have they worked in the last 6 months?",
        [EmploymentQuestion.Benefits] = "Is the Highest Earner on state benefits or state pension only?",
        [EmploymentQuestion.Occupation] = "What is the Highest Earner's most recent or current occupation?",
        [EmploymentQuestion.Company] = "What type of company does the Highest Earner work for?",
        [EmploymentQuestion.Manual] = "Is the Highest Earner's job manual or non-manual?",
        [EmploymentQuestion.Qualification] = "Does the Highest Earner have any qualifications?",
        [EmploymentQuestion.Workforce] = "What is the size of the workforce at the Highest Earner's place of work?",
        [EmploymentQuestion.Staff] = "How many staff is the Highest Earner responsible for?",
    };

    public static readonly IReadOnlySet<EmploymentQuestion> TextQuestions = new HashSet<EmploymentQuestion>
    {
        EmploymentQuestion.Occupation, EmploymentQuestion.Company, EmploymentQuestion.Qualification,
    };

    public static readonly string[] StatusOptions =
    {
        "Employed - over 30 hours a week", "Employed - 8-29 hours a week", "Employed - under 8 hours a week",
        "Full time education", Retired, "Not working - looking for work", "Not working - not looking for work",
    };

    protected EmploymentPage(AppiumDriver driver) : base(driver)
    {
    }

    protected override string Title => "Employment";

    /// <summary>
    /// iOS: a question with its choice cards or text field is shown (the screen can show its title and Next before the
    /// cards: run dm_ios_eh1 read no chief income earner options right after opening).
    /// </summary>
    public override bool WaitUntilLoaded(double timeout) => !IsIos || WaitForCondition(() =>
    {
        var screen = ReadIosScreen();
        return QuestionIn(screen.Texts) is not null && (screen.HasTextField || screen.Cards.Count > 0);
    }, timeout);

    /// <summary>The answer field of a text question.</summary>
    protected abstract By TextField { get; }

    /// <summary>The placeholder of the empty answer field ("" when not shown).</summary>
    protected abstract string PlaceholderOf(AppiumElement field);

    public bool AsksChiefEarner(double timeout = 3) => ShowsText(ChiefEarnerQuestion, timeout);

    public static bool IsTextQuestion(EmploymentQuestion question) => TextQuestions.Contains(question);

    /// <summary>The question shown, by its text (null when none of the Employment questions is shown).</summary>
    public EmploymentQuestion? CurrentQuestion()
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var texts = Texts();
            foreach (var (question, text) in Questions)
            {
                if (texts.Contains(Norm(text)))
                {
                    return question;
                }
            }

            if (IsIos)
            {
                break;
            }

            ScrollQuestionToTop();
        }

        return null;
    }

    /// <summary>The answer the question shows: the typed text or the selected option ("" when none).</summary>
    public string Answer(EmploymentQuestion question) => IsTextQuestion(question) ? TextAnswer() : SelectedOption();

    public string TextAnswer()
    {
        CloseKeyboard();
        var field = FindAll(TextField).FirstOrDefault();
        return field is null ? "" : FieldValue(field).Trim();
    }

    public string Placeholder()
    {
        CloseKeyboard();
        var field = FindAll(TextField).FirstOrDefault();
        return field is null ? "" : PlaceholderOf(field).Trim();
    }

    /// <summary>
    /// Types the answer of a text question (replacing what it shows) and returns what the field shows. Android: without a
    /// click (no keyboard; probe 11/12/2026 on the occupation field: same message "Please enter at least 2 characters",
    /// same Next state and placeholder as typing after a click); iOS: focused first.
    /// </summary>
    public string EnterText(string text)
    {
        TypeText(TextField, text);
        if (!IsIos)
        {
            return BasePage.LastTypedValue;
        }

        CloseKeyboard();
        var field = FindAll(TextField).FirstOrDefault();
        return field is null ? "" : FieldValue(field);
    }

    /// <summary>Picks a choice card; the label is matched whatever apostrophe or dash the app uses.</summary>
    public void Choose(string option)
    {
        CloseKeyboard();
        if (IsIos)
        {
            // A card is found by its label at once; the page texts are only read when the label is written differently
            // (dash or apostrophe). No fixed wait afterwards: the next tap waits for its button to be enabled.
            var locator = new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label == {PredicateLiteral(option)}");
            var card = FindAll(locator).FirstOrDefault();
            if (card is null)
            {
                PickIos(ReadIosScreen(), option);
                return;
            }

            if (!card.Displayed)
            {
                ScrollIntoViewIos(locator);
                card = Find(locator, 6);
            }

            card.Click();
            return;
        }

        var exact = PageTexts().FirstOrDefault(t => Same(t, option));
        if (exact is null && option.IndexOfAny(new[] { '-', '\'' }) >= 0)
        {
            // Off screen with a dash or apostrophe the app may write differently: the whole list is read once.
            exact = Options().FirstOrDefault(o => Same(o, option));
        }

        Pick(exact ?? option);
    }

    /// <summary>Gives the question this answer when it shows another one.</summary>
    public void SetAnswer(EmploymentQuestion question, string answer)
    {
        if (Same(Answer(question), answer))
        {
            return;
        }

        if (IsTextQuestion(question))
        {
            EnterText(answer);
        }
        else
        {
            Choose(answer);
        }
    }

    /// <summary>The question is the last one: it shows Done (the chief income earner question shows Done on Android anyway).</summary>
    public bool IsLastQuestion(EmploymentQuestion question) => question != EmploymentQuestion.Chief && PrimaryLabel() == "Done";

    /// <summary>Goes to the next question with the bottom button (Next, or Done on the Android chief income earner question).</summary>
    public void Next()
    {
        var label = PrimaryLabel();
        Tap(label.Length > 0 ? label : "Next");
    }

    /// <summary>Taps the bottom Back until <paramref name="question"/> is shown; false when it is not reached.</summary>
    public bool BackTo(EmploymentQuestion question)
    {
        if (IsIos)
        {
            // One page source per question and no fixed wait after each bottom Back (it waits for the question to change).
            CloseKeyboard();
            var (_, current) = NextIosScreen(null);
            for (var i = 0; i < 12 && current is { } q; i++)
            {
                if (q == question)
                {
                    return true;
                }

                if (q < question)
                {
                    return false;
                }

                Find(BottomBack, 8).Click();
                var (_, after) = NextIosScreen(q);
                if (after is null)
                {
                    // A text question can take the tap for its keyboard or suggestions (run dm_ios_em4, qualification):
                    // the keyboard is closed and Back tapped once more.
                    ForgetKeyboardState();
                    CloseKeyboard();
                    Find(BottomBack, 8).Click();
                    (_, after) = NextIosScreen(q);
                }

                current = after;
            }

            return false;
        }

        for (var i = 0; i < 12; i++)
        {
            var current = CurrentQuestion();
            if (current == question)
            {
                return true;
            }

            if (current is null || current < question)
            {
                return false;
            }

            TapBottomBack();
        }

        return false;
    }

    /// <summary>
    /// From the question shown to the last question (Done is not tapped): each question gets the answer of
    /// <paramref name="target"/> (kept as shown when "") and is recorded in <paramref name="screens"/> (when
    /// <paramref name="record"/>: what it shows before it is answered, with the counter and button after). With
    /// <paramref name="stopAt"/> it stops on that question instead (not answered, not recorded). Returns false (with the
    /// reason) when a question is missing or cannot be left.
    /// </summary>
    public bool Walk(EmploymentAnswers target, out List<EmploymentScreen> screens, out string failure, bool record = false, EmploymentQuestion? stopAt = null)
    {
        if (IsIos)
        {
            return WalkIos(target, out screens, out failure, record, stopAt);
        }

        screens = new List<EmploymentScreen>();
        failure = "";
        for (var i = 0; i < 13; i++)
        {
            if (CurrentQuestion() is not { } question)
            {
                return Fail(out failure, $"No Employment question is shown (evidence {SaveEvidence("employment_question")})");
            }

            if (question == stopAt)
            {
                return true;
            }

            if (record)
            {
                // The options are recorded, not the picked card: every question gets its answer tapped below anyway.
                screens.Add(Read(question, withSelection: false));
            }
            else
            {
                screens.Add(new EmploymentScreen(question, "", (0, 0), IsTextQuestion(question), Array.Empty<string>(), "", "", ""));
            }

            var answer = target.Get(question);
            if (answer.Length > 0)
            {
                if (IsTextQuestion(question))
                {
                    if (!Same(TextAnswer(), answer))
                    {
                        EnterText(answer);
                    }
                }
                else if (!record || !Same(screens[^1].Answer, answer))
                {
                    // Tapping the picked card again keeps it picked: cheaper than reading the selection (screenshot scan).
                    Choose(answer);
                }
            }

            var (label, enabled) = PrimaryState();
            if (record)
            {
                // The counter and the button follow the answer (e.g. the employment status sets the number of questions).
                screens[^1] = screens[^1] with { Counter = Counter(), Button = label };
            }

            if (question != EmploymentQuestion.Chief && label == "Done")
            {
                return stopAt is null || Fail(out failure, $"'{Questions[stopAt.Value]}' was not reached (the survey ends at '{Questions[question]}')");
            }

            if (!enabled)
            {
                return Fail(out failure, $"'{Questions[question]}' cannot be left: the button is disabled with the answer '{Answer(question)}' (evidence {SaveEvidence("employment_blocked")})");
            }

            Tap(label.Length > 0 ? label : "Next");
        }

        return Fail(out failure, "The Employment survey did not end within 13 questions");
    }

    private static bool Fail(out string failure, string message)
    {
        failure = message;
        return false;
    }

    private static EmploymentQuestion? QuestionIn(List<string> texts)
    {
        foreach (var (question, text) in Questions)
        {
            if (texts.Contains(Norm(text)))
            {
                return question;
            }
        }

        return null;
    }

    /// <summary>
    /// iOS: the screen once it shows a question other than <paramref name="previous"/> (after Next the old question can
    /// still show for a moment: this replaces the fixed 600 ms after each tap).
    /// </summary>
    private (IosScreen Screen, EmploymentQuestion? Question) NextIosScreen(EmploymentQuestion? previous)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var screen = ReadIosScreen();
            var question = QuestionIn(screen.Texts);
            if ((question is not null && question != previous) || watch.Elapsed.TotalSeconds > 6)
            {
                return (screen, question == previous && previous is not null ? null : question);
            }
        }
    }

    private static string ShownAnswer(IosScreen screen, bool isText) =>
        isText ? screen.TextValue : screen.Cards.FirstOrDefault(c => c.Selected)?.Label ?? "";

    /// <summary>
    /// iOS <see cref="Walk"/>: one page source per question shown and one after it is answered (selection, counter and
    /// button), the answer tapped only when another one shows (run dm_ios_em1: ~20 commands and ~7 s a question).
    /// </summary>
    private bool WalkIos(EmploymentAnswers target, out List<EmploymentScreen> screens, out string failure, bool record, EmploymentQuestion? stopAt)
    {
        screens = new List<EmploymentScreen>();
        failure = "";
        CloseKeyboard();
        EmploymentQuestion? previous = null;
        for (var i = 0; i < 13; i++)
        {
            var (screen, shown) = NextIosScreen(previous);
            if (shown is not { } question)
            {
                return Fail(out failure, $"No Employment question is shown{(previous is { } p ? $" after '{Questions[p]}'" : "")} (evidence {SaveEvidence("employment_question")})");
            }

            if (question == stopAt)
            {
                return true;
            }

            var isText = IsTextQuestion(question);
            var current = ShownAnswer(screen, isText);
            screens.Add(record
                ? new EmploymentScreen(question, Norm(Questions[question]), (0, 0), screen.HasTextField,
                    isText ? Array.Empty<string>() : screen.Cards.Select(c => c.Label).ToList(),
                    isText && current.Length == 0 ? screen.TextPlaceholder : "", current, "")
                : new EmploymentScreen(question, "", (0, 0), isText, Array.Empty<string>(), "", "", ""));

            var answer = target.Get(question);
            var after = screen;
            if (answer.Length > 0 && !Same(current, answer))
            {
                if (isText)
                {
                    EnterText(answer);
                    after = ReadIosScreen();
                }
                else
                {
                    PickIos(screen, answer);
                    after = ReadIosScreen();
                    if (!Same(ShownAnswer(after, false), answer))
                    {
                        // A tap made while the screen still moved was lost: once more.
                        PickIos(after, answer);
                        after = ReadIosScreen();
                    }
                }
            }

            if (record)
            {
                screens[^1] = screens[^1] with { Counter = after.Counter, Button = after.Primary };
            }

            if (question != EmploymentQuestion.Chief && after.Primary == "Done")
            {
                return stopAt is null || Fail(out failure, $"'{Questions[stopAt.Value]}' was not reached (the survey ends at '{Questions[question]}')");
            }

            if (!after.PrimaryEnabled)
            {
                return Fail(out failure, $"'{Questions[question]}' cannot be left: the button is disabled with the answer '{ShownAnswer(after, isText)}' (evidence {SaveEvidence("employment_blocked")})");
            }

            TapPrimaryIos(after.Primary.Length > 0 ? after.Primary : "Next");
            previous = question;
        }

        return Fail(out failure, "The Employment survey did not end within 13 questions");
    }

    /// <summary>iOS <see cref="ReadAnswers"/>: one page source per question.</summary>
    private EmploymentAnswers ReadAnswersIos()
    {
        CloseKeyboard();
        var answers = new EmploymentAnswers("", "", "");
        EmploymentQuestion? previous = null;
        for (var i = 0; i < 13; i++)
        {
            var (screen, shown) = NextIosScreen(previous);
            if (shown is not { } question)
            {
                break;
            }

            answers = answers.With(question, ShownAnswer(screen, IsTextQuestion(question)));
            if ((question != EmploymentQuestion.Chief && screen.Primary == "Done") || !screen.PrimaryEnabled)
            {
                break;
            }

            TapPrimaryIos(screen.Primary);
            previous = question;
        }

        return answers;
    }

    /// <summary>The question as shown before it is answered: text, options or placeholder and answer.</summary>
    /// <summary>
    /// What a question shows. <paramref name="withSelection"/> false: the picked choice card is not read (Android reads it
    /// from a screenshot per screen of the list, ~0.5 s each: run dm_and_emp1, 3 per question).
    /// </summary>
    public EmploymentScreen Read(EmploymentQuestion question, bool withSelection = true)
    {
        var text = Texts().FirstOrDefault(t => t == Norm(Questions[question])) ?? "";
        var isText = FindAll(TextField).Count > 0;
        var (options, selected) = isText ? (new List<string>(), new List<string>())
            : withSelection ? OptionsAndSelection() : (Options(), new List<string>());
        var answer = isText ? TextAnswer() : selected.FirstOrDefault() ?? "";
        var placeholder = isText && answer.Length == 0 ? Placeholder() : "";
        return new EmploymentScreen(question, text, (0, 0), isText, options, placeholder, answer, "");
    }

    /// <summary>Reads the answers from the question shown to the last one (the survey is left on it).</summary>
    public EmploymentAnswers ReadAnswers()
    {
        if (IsIos)
        {
            return ReadAnswersIos();
        }

        var answers = new EmploymentAnswers("", "", "");
        for (var i = 0; i < 13 && CurrentQuestion() is { } question; i++)
        {
            answers = answers.With(question, Answer(question));
            var (label, enabled) = PrimaryState();
            if ((question != EmploymentQuestion.Chief && label == "Done") || !enabled)
            {
                break;
            }

            Tap(label);
        }

        return answers;
    }

    /// <summary>
    /// Answers the survey from the question shown with <paramref name="target"/> (every question it asks needs an answer)
    /// and saves it. Returns false (with the reason) when Employment was not saved.
    /// </summary>
    public bool Apply(EmploymentAnswers target, out string failure)
    {
        if (!Walk(target, out _, out failure))
        {
            return false;
        }

        Tap("Done");
        if (!IsCompletedDialogShown(SaveTimeout))
        {
            failure = $"Employment was not saved: no 'Employment completed' after Done (evidence {SaveEvidence("employment_save")})";
            return false;
        }

        TapDialog("Continue");
        return true;
    }
}
