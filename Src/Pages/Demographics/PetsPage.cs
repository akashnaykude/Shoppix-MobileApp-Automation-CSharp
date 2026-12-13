using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

public enum PetKind
{
    Dog,
    Cat,
}

/// <summary>One follow-up answer of the dogs or cats question (a number or a list choice; "" when not answered).</summary>
public sealed record PetAnswer(string Question, string Answer);

/// <summary>The Pets answers: number of dogs and cats with their follow-up answers in the order the survey asks them.</summary>
public sealed record PetsAnswers(string Dogs, IReadOnlyList<PetAnswer> DogDetails, string Cats, IReadOnlyList<PetAnswer> CatDetails)
{
    public IReadOnlyList<PetAnswer> Details(PetKind kind) => kind == PetKind.Dog ? DogDetails : CatDetails;

    public string Count(PetKind kind) => kind == PetKind.Dog ? Dogs : Cats;

    public override string ToString() =>
        $"dogs {Show(Dogs)} [{string.Join("; ", DogDetails.Select(d => $"{d.Question} '{d.Answer}'"))}], " +
        $"cats {Show(Cats)} [{string.Join("; ", CatDetails.Select(d => $"{d.Question} '{d.Answer}'"))}]";

    private static string Show(string count) => count.Length == 0 ? "(empty)" : count;
}

/// <summary>
/// My Profile &gt; Pets survey (discovery dp/p*, P*; ip/je0-jg1): question 1 dogs, question 2 cats. Each is a number field
/// with up / down arrows; the number decides the follow-up questions below it: one pet asks its age (and, for a dog, its
/// size), more pets ask the youngest and oldest age (dogs: also the smallest and largest size and, for three or more, how
/// many are under 18 months, a number field). Ages and sizes are lists that open below their field. Every question and its
/// answer is read from one page source (Android: dragged only while the content goes on below the screen).
/// </summary>
public abstract class PetsPage : DemographicsPage
{
    public const string DogsQuestion = "How many dogs are in your household?";
    public const string CatsQuestion = "How many cats are in your household?";
    public const string YoungDogsQuestion = "How many of your dogs are less than 18 months old?";
    public const string DogAge = "How old is your dog?";
    public const string DogSize = "What size/weight is your dog?";
    public const string YoungestDog = "What is the age of your youngest dog?";
    public const string OldestDog = "What is the age of your oldest dog?";
    public const string SmallestDog = "What size/weight is your smallest dog?";
    public const string LargestDog = "What size/weight is your largest dog?";
    public const string CatAge = "How old is your cat?";
    public const string YoungestCat = "What is the age of your youngest cat?";
    public const string OldestCat = "What is the age of your oldest cat?";

    /// <summary>Dog ages for three or more dogs (the under-18-months question tells the young ones apart).</summary>
    public static readonly string[] DogAges =
    {
        "Less than 1 year", "From 1 to 3 years", "From 4 to 7 years", "From 8 to 9 years", "From 10 to 13 years", "14 years and older",
    };

    /// <summary>Dog ages for one or two dogs (no under-18-months question: the ages split at 18 months; probe pp 10/12/2026).</summary>
    public static readonly string[] FewDogAges =
    {
        "Less than 1 year", "From 1 year to 18 months", "From 18 months to 3 years", "From 4 to 7 years", "From 8 to 9 years",
        "From 10 to 13 years", "14 years and older",
    };

    public static readonly string[] DogSizes =
    {
        "Toy — Up to 4.9 kgs", "Small — 5 to 10.9 kgs", "Medium — 11 to 25.9 kgs", "Large — 26 to 44.9 kgs", "Very Large — Over 45 kgs",
    };

    public static readonly string[] CatAges = { "Less than 1 year", "From 1 to 3 years", "From 4 to 7 years", "8 years and older" };

    /// <summary>Questions answered with a number (the others are lists).</summary>
    public static readonly IReadOnlySet<string> NumberQuestions = new HashSet<string> { DogsQuestion, CatsQuestion, YoungDogsQuestion };

    protected static readonly string[] KnownQuestions =
    {
        DogsQuestion, YoungDogsQuestion, DogAge, DogSize, YoungestDog, OldestDog, SmallestDog, LargestDog,
        CatsQuestion, CatAge, YoungestCat, OldestCat,
    };

    protected PetsPage(AppiumDriver driver) : base(driver)
    {
    }

    protected override string Title => "Pets";

    public static string CountQuestion(PetKind kind) => kind == PetKind.Dog ? DogsQuestion : CatsQuestion;

    /// <summary>The known question matching a shown text (null when none).</summary>
    protected static string? KnownQuestion(string text) => KnownQuestions.FirstOrDefault(q => Same(q, text));

    protected abstract By NumberField(string question);

    protected abstract By Arrow(string question, bool up);

    /// <summary>The field showing the choice of a list question.</summary>
    protected abstract By ListField(string question);

    /// <summary>The choice shown by a list field ("" when none is picked).</summary>
    protected abstract string ListValue(AppiumElement field);

    /// <summary>Every known question on the page with its answer, top to bottom.</summary>
    protected abstract List<PetAnswer> ReadQuestionValues();

    /// <summary>Brings the question on screen (with room below it for an open list when <paramref name="roomBelow"/>).</summary>
    protected abstract bool RevealQuestion(string question, bool roomBelow);

    protected abstract bool IsListOpen(string question);

    protected abstract void ToggleList(string question);

    /// <summary>The options of the open list, in order.</summary>
    protected abstract List<string> OpenListOptions(string question);

    /// <summary>Taps an option of the open list (exact label).</summary>
    protected abstract void TapListOption(string question, string option);

    /// <summary>The pet question shown (dogs or cats), null when neither.</summary>
    public PetKind? CurrentKind()
    {
        var texts = Texts();
        return texts.Contains(Norm(DogsQuestion)) ? PetKind.Dog : texts.Contains(Norm(CatsQuestion)) ? PetKind.Cat : null;
    }

    /// <summary>The questions on the page with their answers (the dogs or cats question first).</summary>
    public List<PetAnswer> Values()
    {
        CloseKeyboard();
        return ReadQuestionValues();
    }

    /// <summary>The follow-up questions of the shown pet question, in order.</summary>
    public List<string> FollowUps() => Values().Select(v => v.Question).Where(q => q != DogsQuestion && q != CatsQuestion).ToList();

    public string NumberValue(string question)
    {
        CloseKeyboard();
        RevealQuestion(question, roomBelow: false);
        var field = FindAll(NumberField(question)).FirstOrDefault();
        return field is null ? "" : FieldValue(field).Trim();
    }

    /// <summary>Types a number (replacing what the field shows; "" empties it) and returns what it shows.</summary>
    public string EnterNumber(string question, string text)
    {
        CloseKeyboard();
        if (!RevealQuestion(question, roomBelow: false))
        {
            throw new InvalidOperationException($"'{question}' is not shown (evidence {SaveEvidence("pets_question")})");
        }

        TypeText(NumberField(question), text);
        CloseKeyboard();
        var field = FindAll(NumberField(question)).FirstOrDefault();
        return field is null ? "" : FieldValue(field).Trim();
    }

    /// <summary>Taps an arrow of a number field; returns the number once it changed (at most 1.5 s, e.g. down at 0).</summary>
    public string TapArrow(string question, bool up)
    {
        var before = NumberValue(question);
        PressArrow(question, up);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var now = before;
        while (watch.Elapsed.TotalSeconds < 1.5 && (now = ShownNumber(question)) == before)
        {
            Thread.Sleep(100);
        }

        return now;
    }

    /// <summary>The number of a field already on screen (no scrolling).</summary>
    private string ShownNumber(string question)
    {
        var field = FindAll(NumberField(question)).FirstOrDefault();
        return field is null ? "" : FieldValue(field).Trim();
    }

    protected abstract void PressArrow(string question, bool up);

    public bool ArrowEnabled(string question, bool up)
    {
        CloseKeyboard();
        RevealQuestion(question, roomBelow: false);
        var arrow = FindAll(Arrow(question, up)).FirstOrDefault();
        return arrow is not null && AttrLower(arrow, "enabled") == "true";
    }

    /// <summary>The choice a list question shows ("" when none).</summary>
    public string ListChoice(string question)
    {
        CloseKeyboard();
        RevealQuestion(question, roomBelow: false);
        var field = FindAll(ListField(question)).FirstOrDefault();
        return field is null ? "" : ListValue(field).Trim();
    }

    /// <summary>The options a list question offers (the list is opened and closed again without a change).</summary>
    public List<string> ListOptions(string question)
    {
        CloseKeyboard();
        RevealQuestion(question, roomBelow: true);
        var options = OpenList(question);
        if (IsOpenAfterRead(question, options))
        {
            ToggleList(question);
        }

        return options;
    }

    /// <summary>Opens the list of a question (unless it is open) and returns its options.</summary>
    protected virtual List<string> OpenList(string question)
    {
        if (!IsListOpen(question))
        {
            ToggleList(question);
        }

        return OpenListOptions(question);
    }

    /// <summary>The list is still open after its options were read.</summary>
    protected virtual bool IsOpenAfterRead(string question, List<string> options) => IsListOpen(question);

    /// <summary>Picks an option of a list question (matched whatever dash the app uses); returns the options it offered.</summary>
    public List<string> Choose(string question, string option)
    {
        CloseKeyboard();
        RevealQuestion(question, roomBelow: true);
        var options = OpenList(question);
        var exact = options.FirstOrDefault(o => Same(o, option))
            ?? throw new InvalidOperationException($"'{question}' does not offer '{option}' (offers {string.Join(" | ", options)}; evidence {SaveEvidence("pets_option")})");
        TapListOption(question, exact);
        return options;
    }

    /// <summary>Gives a follow-up question this answer when it shows another one.</summary>
    public void SetAnswer(string question, string answer)
    {
        if (NumberQuestions.Contains(question))
        {
            if (!SameCount(NumberValue(question), answer))
            {
                EnterNumber(question, answer);
            }
        }
        else if (!Same(ListChoice(question), answer))
        {
            Choose(question, answer);
        }
    }

    public static bool SameCount(string a, string b) =>
        int.TryParse(a.Trim(), out var x) && int.TryParse(b.Trim(), out var y) ? x == y : a.Trim() == b.Trim();

    /// <summary>Answers the shown pet question (number first, then the follow-ups in order).</summary>
    public void Answer(PetKind kind, string count, IEnumerable<PetAnswer> details)
    {
        SetAnswer(CountQuestion(kind), count);
        foreach (var detail in details)
        {
            SetAnswer(detail.Question, detail.Answer);
        }
    }

    private (string Count, List<PetAnswer> Details) ReadShown(PetKind kind)
    {
        var values = Values();
        var count = values.FirstOrDefault(v => v.Question == CountQuestion(kind))?.Answer ?? "";
        return (count, values.Where(v => v.Question != CountQuestion(kind)).ToList());
    }

    /// <summary>Reads both questions from question 1 (the survey is left on question 2).</summary>
    public PetsAnswers ReadAnswers()
    {
        var (dogs, dogDetails) = ReadShown(PetKind.Dog);
        var (label, enabled) = PrimaryState();
        if (!enabled)
        {
            return new PetsAnswers(dogs, dogDetails, "", Array.Empty<PetAnswer>());
        }

        Tap(label);
        var (cats, catDetails) = ReadShown(PetKind.Cat);
        return new PetsAnswers(dogs, dogDetails, cats, catDetails);
    }

    /// <summary>
    /// From question 1: answers both questions with <paramref name="target"/> and stops on question 2 (Done not tapped).
    /// Returns false (with the reason) when a question cannot be left.
    /// </summary>
    public bool Fill(PetsAnswers target, out string failure)
    {
        failure = "";
        Answer(PetKind.Dog, target.Dogs, target.DogDetails);
        var (label, enabled) = PrimaryState();
        if (!enabled)
        {
            failure = $"The dogs question keeps {label} disabled with {target} (evidence {SaveEvidence("pets_dogs_blocked")})";
            return false;
        }

        Tap(label);
        if (CurrentKind() != PetKind.Cat)
        {
            failure = $"The cats question was not shown after the dogs question (evidence {SaveEvidence("pets_cats_missing")})";
            return false;
        }

        Answer(PetKind.Cat, target.Cats, target.CatDetails);
        return true;
    }

    /// <summary>Answers and saves Pets from question 1; false (with the reason) when it was not saved.</summary>
    public bool Apply(PetsAnswers target, out string failure)
    {
        if (!Fill(target, out failure))
        {
            return false;
        }

        if (!IsPrimaryEnabled())
        {
            failure = $"Done stays disabled with {target} (evidence {SaveEvidence("pets_done_blocked")})";
            return false;
        }

        Tap("Done");
        if (!IsCompletedDialogShown(SaveTimeout))
        {
            failure = $"Pets was not saved: no 'Pets completed' after Done (evidence {SaveEvidence("pets_save")})";
            return false;
        }

        TapDialog("Continue");
        return true;
    }
}
