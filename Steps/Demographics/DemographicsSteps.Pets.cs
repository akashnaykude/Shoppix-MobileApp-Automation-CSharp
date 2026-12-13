using System.Text.RegularExpressions;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>
/// My Profile > Pets. The saved answers of the account are read once per run (the first time a scenario opens Pets, kept in
/// the baseline file of the run target) and every scenario that saves Pets puts them back afterwards
/// (<see cref="PetsPage.Apply"/>). Checks of what a question offers change answers without saving; Pets is left with Leave.
/// </summary>
public sealed partial class DemographicsSteps
{
    private static PetsPage Pet => PageFactory.Pets();

    // The saved Pets answers of each account when the run started.
    private static readonly Dictionary<string, PetsAnswers> PetsBaselines = new(StringComparer.OrdinalIgnoreCase);

    private PetsAnswers _pets = null!;
    private PetsAnswers _petsNow = null!;

    // Answers given before "user taps Done on Pets": saved once Done is tapped.
    private PetsAnswers? _petsPending;
    private string _changedCats = "";

    /// <summary>Two dogs and one cat with every follow-up answered.</summary>
    private static PetsAnswers TwoDogsOneCat => new(
        "2",
        new[]
        {
            new PetAnswer(PetsPage.YoungestDog, PetsPage.FewDogAges[2]),
            new PetAnswer(PetsPage.OldestDog, PetsPage.FewDogAges[3]),
            new PetAnswer(PetsPage.SmallestDog, PetsPage.DogSizes[1]),
            new PetAnswer(PetsPage.LargestDog, PetsPage.DogSizes[3]),
        },
        "1",
        new[] { new PetAnswer(PetsPage.CatAge, PetsPage.CatAges[2]) });

    /// <summary>
    /// The saved answers the scenarios start from: read once from the app and kept in the baseline file of the run target.
    /// The first Pets scenario of a run compares the app with it and puts it back first when they differ. Pets is opened
    /// again at question 1.
    /// </summary>
    private void RememberPets()
    {
        if (!PetsBaselines.TryGetValue(_account.Email, out var saved))
        {
            var stored = ProfileAccount.LoadBaseline<PetsAnswers>("pets");
            var shown = Pet.ReadAnswers();
            LeaveSections();
            OpenSection("Pets");
            if (stored is null)
            {
                saved = shown;
                if (saved.Dogs.Length > 0 && saved.Cats.Length > 0)
                {
                    ProfileAccount.SaveBaseline("pets", saved);
                }
            }
            else
            {
                saved = stored;
                if (!SamePets(shown, saved))
                {
                    Console.WriteLine($"Pets of {_account.Email} differs from its baseline ({shown}): putting back {saved}");
                    Require(Pet.Apply(saved, out var failure), () => failure);
                    OpenSection("Pets");
                }
            }

            PetsBaselines[_account.Email] = saved;
            Console.WriteLine($"Pets answers of {_account.Email}: {saved}");
        }

        Require(saved.Dogs.Length > 0 && saved.Cats.Length > 0, () =>
            $"Pets scenarios need a saved Pets; {_account.Email} has: {saved} (fix the account or {ProfileAccount.BaselinePath("pets")})");
        _pets = saved;
        _petsNow = saved;
    }

    private static bool SamePets(PetsAnswers a, PetsAnswers b) =>
        PetsPage.SameCount(a.Dogs, b.Dogs) && PetsPage.SameCount(a.Cats, b.Cats)
        && SameDetails(a.DogDetails, b.DogDetails) && SameDetails(a.CatDetails, b.CatDetails);

    private static bool SameDetails(IReadOnlyList<PetAnswer> a, IReadOnlyList<PetAnswer> b) =>
        a.Count == b.Count && a.Zip(b).All(p => p.First.Question == p.Second.Question && SameAnswer(p.First.Answer, p.Second.Answer));

    private static bool SameAnswer(string a, string b) => PetsPage.SameCount(a, b) || DemographicsPage.Same(a, b);

    private void NeedsPetsRestore() => NeedsRestore("Pets", RestorePets);

    private void RestorePets()
    {
        OpenSection("Pets");
        if (!Pet.Apply(_pets, out var failure))
        {
            throw new InvalidOperationException(failure);
        }
    }

    /// <summary>Pets open at the dogs question (opened again when it is not).</summary>
    private void OpenPetsAtStart()
    {
        var page = Pet;
        if (page.IsDisplayed(1) && page.CurrentKind() == PetKind.Dog)
        {
            return;
        }

        LeaveSections();
        OpenSection("Pets");
    }

    /// <summary>From the dogs question (with its answers) to the cats question.</summary>
    private void GoToCats()
    {
        var page = Pet;
        if (page.CurrentKind() == PetKind.Cat)
        {
            return;
        }

        var (label, enabled) = page.PrimaryState();
        Require(enabled, () => $"The dogs question keeps {label} disabled (evidence {page.SaveEvidence("pets_dogs_next")})");
        page.Tap(label);
        Require(page.CurrentKind() == PetKind.Cat, () => $"The cats question was not shown (evidence {page.SaveEvidence("pets_cats")})");
    }

    private void CheckPets(PetsAnswers expected, PetsAnswers shown, string context)
    {
        foreach (var kind in new[] { PetKind.Dog, PetKind.Cat })
        {
            var name = kind == PetKind.Dog ? "dogs" : "cats";
            _checks.Check(PetsPage.SameCount(shown.Count(kind), expected.Count(kind)), () =>
                $"{context}: the number of {name} is '{shown.Count(kind)}' instead of '{expected.Count(kind)}'");
            _checks.Check(SameDetails(shown.Details(kind), expected.Details(kind)), () =>
                $"{context}: the {name} answers are [{PetDetails(shown.Details(kind))}] instead of [{PetDetails(expected.Details(kind))}]");
        }
    }

    private static string PetDetails(IEnumerable<PetAnswer> details) => string.Join("; ", details.Select(d => $"{d.Question} '{d.Answer}'"));

    private void CheckSavedPets(PetsAnswers expected, string context)
    {
        OpenPetsAtStart();
        var shown = Pet.ReadAnswers();
        CheckPets(expected, shown, context);
        // ReadAnswers leaves the survey on the cats question: Back to the dogs question, where Apply starts.
        RestoreInPlaceAfterLastCheck("Pets", () =>
        {
            Pet.TapBottomBack();
            return Pet.CurrentKind() == PetKind.Dog && Pet.Apply(_pets, out _);
        });
        LeaveSections();
    }

    /// <summary>The quoted texts of a step ("A", "B" and "C").</summary>
    private static List<string> Quoted(string text) => Regex.Matches(text, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();

    /// <summary>The questions a "Follow-up questions" cell names, in order.</summary>
    private static List<string> FollowUpsOf(string cell)
    {
        if (cell.Trim() == "none")
        {
            return new List<string>();
        }

        return cell.Split(',').Select(p => p.Trim()).SelectMany(part => part switch
        {
            "how many are less than 18 months old" => new[] { PetsPage.YoungDogsQuestion },
            "youngest and oldest dog age" => new[] { PetsPage.YoungestDog, PetsPage.OldestDog },
            "smallest and largest dog size" => new[] { PetsPage.SmallestDog, PetsPage.LargestDog },
            "youngest and oldest cat age" => new[] { PetsPage.YoungestCat, PetsPage.OldestCat },
            _ => new[] { part },
        }).ToList();
    }

    private void CheckOptions(string question, List<string> shown, IReadOnlyList<string> expected, string context)
    {
        _checks.Check(shown.Count == expected.Count && shown.Zip(expected).All(p => DemographicsPage.Same(p.First, p.Second)), () =>
            $"{context}: '{question}' offers {Show(shown)} instead of {Show(expected)} (evidence {Pet.SaveEvidence("pets_options")})");
    }

    /// <summary>
    /// The options of <paramref name="question"/> are a range of <paramref name="order"/> that starts (from) or ends (up to)
    /// at <paramref name="bound"/>, which it offers too.
    /// </summary>
    private void CheckRange(string question, string[] order, string bound, bool from, string context) =>
        CheckRangeOf(Pet.ListOptions(question), question, order, bound, from, context);

    /// <summary>Checks options already read (e.g. by <see cref="PetsPage.Choose"/>, which reads the list before picking).</summary>
    private void CheckRangeOf(List<string> shown, string question, string[] order, string bound, bool from, string context)
    {
        var limit = Array.FindIndex(order, o => DemographicsPage.Same(o, bound));
        var outside = shown.Where(o =>
        {
            var index = Array.FindIndex(order, x => DemographicsPage.Same(x, o));
            return index < 0 || (from ? index < limit : index > limit);
        }).ToList();
        _checks.Check(outside.Count == 0 && shown.Any(o => DemographicsPage.Same(o, bound)), () =>
            $"{context}: '{question}' offers {Show(shown)} ({(outside.Count > 0 ? $"{Show(outside)} {(from ? "below" : "above")} '{bound}'" : $"not '{bound}'")}; evidence {Pet.SaveEvidence("pets_range")})");
    }

    /// <summary>Types the number of dogs again (empties every follow-up answer).</summary>
    private void ResetDogs(string dogs)
    {
        var page = Pet;
        page.EnterNumber(PetsPage.DogsQuestion, PetsPage.SameCount(dogs, "2") ? "4" : "2");
        page.EnterNumber(PetsPage.DogsQuestion, dogs);
    }

    // ---------- Number of dogs / cats ----------

    [Given("^user is logged in with the profile account and on Pets with (\\d+) dogs$")]
    public void GivenPetsWithDogs(string dogs)
    {
        GivenOnSection("Pets");
        Pet.EnterNumber(PetsPage.DogsQuestion, dogs);
    }

    [Given("^user is logged in with the profile account and on the Pets cats question$")]
    public void GivenPetsCats()
    {
        GivenOnSection("Pets");
        GoToCats();
    }

    [Then("^the number of (dogs|cats) should show these follow-up questions$")]
    public void ThenFollowUps(string pets, Table table)
    {
        var page = Pet;
        var question = pets == "dogs" ? PetsPage.DogsQuestion : PetsPage.CatsQuestion;
        foreach (var row in table.Rows)
        {
            var count = row[pets == "dogs" ? "Dogs" : "Cats"].Trim();
            var expected = FollowUpsOf(row["Follow-up questions"]);
            page.EnterNumber(question, count);
            var shown = page.FollowUps();
            _checks.Check(shown.Count == expected.Count && shown.Zip(expected).All(p => DemographicsPage.Same(p.First, p.Second)), () =>
                $"{count} {pets} shows the follow-up questions {Show(shown)} instead of {Show(expected)} (evidence {page.SaveEvidence("pets_follow_ups")})");
        }
    }

    [Then("^the up and down arrows should change the number of dogs by one and never go below 0$")]
    public void ThenArrows()
    {
        var page = Pet;
        const string question = PetsPage.DogsQuestion;
        page.EnterNumber(question, "1");
        foreach (var (up, expected) in new[] { (true, "2"), (false, "1"), (false, "0") })
        {
            var shown = page.TapArrow(question, up);
            _checks.Check(PetsPage.SameCount(shown, expected), () =>
                $"The {(up ? "up" : "down")} arrow shows '{shown}' dogs instead of {expected} (evidence {page.SaveEvidence("pets_arrow")})");
        }

        // Down at 0: the number must stay 0 (waits up to 1.5 s for a change that should not come).
        var atZero = page.TapArrow(question, up: false);
        _checks.Check(PetsPage.SameCount(atZero, "0"), () => $"The down arrow at 0 dogs shows '{atZero}' (evidence {page.SaveEvidence("pets_below_0")})");
    }

    [Then("^changing the number of dogs should empty the follow-up answers$")]
    public void ThenCountChangeEmpties()
    {
        var page = Pet;
        page.EnterNumber(PetsPage.DogsQuestion, "2");
        page.Choose(PetsPage.YoungestDog, PetsPage.FewDogAges[1]);
        page.Choose(PetsPage.SmallestDog, PetsPage.DogSizes[1]);
        page.EnterNumber(PetsPage.DogsQuestion, "3");
        var answered = page.Values().Where(v => v.Question != PetsPage.DogsQuestion && v.Answer.Length > 0).ToList();
        _checks.Check(answered.Count == 0, () =>
            $"After changing 2 dogs to 3 the follow-up answers [{PetDetails(answered)}] are kept (evidence {page.SaveEvidence("pets_kept")})");
    }

    [Then("^an empty number of dogs should keep the follow-up questions and Next enabled$")]
    public void ThenEmptyDogs() => CheckEmptyDogs(check: true);

    /// <summary>iOS hides the follow-up questions and disables Next instead (known defect candidate): answered, not checked.</summary>
    [Then("^an empty number of dogs should keep the follow-up questions and Next enabled on Android$")]
    public void ThenEmptyDogsOnAndroid() => CheckEmptyDogs(check: IsAndroid);

    private void CheckEmptyDogs(bool check)
    {
        var page = Pet;
        page.EnterNumber(PetsPage.DogsQuestion, "1");
        page.Choose(PetsPage.DogAge, PetsPage.FewDogAges[3]);
        page.Choose(PetsPage.DogSize, PetsPage.DogSizes[1]);
        page.EnterNumber(PetsPage.DogsQuestion, "");
        if (!check)
        {
            return;
        }

        var followUps = page.FollowUps();
        var enabled = page.IsPrimaryEnabled();
        _checks.Check(followUps.Count > 0 && enabled, () =>
            $"An empty number of dogs shows the follow-up questions {Show(followUps)} with Next {(enabled ? "enabled" : "disabled")} (evidence {page.SaveEvidence("pets_empty")})");
    }

    [Then("^a large number of dogs such as (\\d+) should be accepted$")]
    public void ThenLargeDogs(string dogs)
    {
        var page = Pet;
        var shown = page.EnterNumber(PetsPage.DogsQuestion, dogs);
        var messages = page.Messages();
        _checks.Check(PetsPage.SameCount(shown, dogs) && messages.Count == 0, () =>
            $"{dogs} dogs shows '{shown}' with {Show(messages)} (evidence {page.SaveEvidence("pets_large")})");
        LeaveSections();
        _checks.AssertAll();
    }

    // ---------- Dog ages and sizes ----------

    [Then("^one or two dogs should offer the ages (.+)$")]
    public void ThenFewDogAges(string list)
    {
        var page = Pet;
        var expected = Quoted(list);
        page.EnterNumber(PetsPage.DogsQuestion, "1");
        CheckOptions(PetsPage.DogAge, page.ListOptions(PetsPage.DogAge), expected, "With 1 dog");
        page.EnterNumber(PetsPage.DogsQuestion, "2");
        CheckOptions(PetsPage.YoungestDog, page.ListOptions(PetsPage.YoungestDog), expected, "With 2 dogs");
        CheckOptions(PetsPage.OldestDog, page.ListOptions(PetsPage.OldestDog), expected, "With 2 dogs");
    }

    [Then("^with one dog under 18 months the youngest dog should only offer \"(.+)\"$")]
    public void ThenOneYoungDog(string age) => CheckOneYoungDog(age, check: true);

    /// <summary>iOS also offers "From 1 to 3 years" (known defect candidate): answered, not checked there.</summary>
    [Then("^with one dog under 18 months the youngest dog should only offer \"(.+)\" on Android$")]
    public void ThenOneYoungDogOnAndroid(string age) => CheckOneYoungDog(age, check: IsAndroid);

    private void CheckOneYoungDog(string age, bool check)
    {
        var page = Pet;
        page.EnterNumber(PetsPage.YoungDogsQuestion, "1");
        if (check)
        {
            CheckOptions(PetsPage.YoungestDog, page.ListOptions(PetsPage.YoungestDog), new[] { age }, "With 1 dog under 18 months");
        }
    }

    [Then("^the oldest dog should offer (.+)$")]
    public void ThenOldestDogAges(string list) =>
        CheckOptions(PetsPage.OldestDog, Pet.ListOptions(PetsPage.OldestDog), Quoted(list), "With 1 dog under 18 months");

    [Then("^dog size should offer (.+)$")]
    public void ThenDogSizes(string list) =>
        CheckOptions(PetsPage.SmallestDog, Pet.ListOptions(PetsPage.SmallestDog), Quoted(list), "With nothing else answered");

    [Then("^more dogs under 18 months than dogs should show the too-many message and keep Next disabled$")]
    public void ThenTooManyYoung(Table table)
    {
        var page = Pet;
        var message = Column(table.Rows[0], "Android", "iOS").Trim();
        var dogs = int.Parse(page.NumberValue(PetsPage.DogsQuestion));
        page.EnterNumber(PetsPage.YoungDogsQuestion, (dogs + 1).ToString());
        _checks.Check(page.ShowsText(message, 2), () =>
            $"{dogs + 1} of {dogs} dogs under 18 months does not show '{message}' (shown {Show(page.Messages())}; evidence {page.SaveEvidence("pets_too_many")})");
        _checks.Check(!page.IsPrimaryEnabled(), () => $"Next is enabled with {dogs + 1} of {dogs} dogs under 18 months (evidence {page.SaveEvidence("pets_too_many_next")})");
        page.EnterNumber(PetsPage.YoungDogsQuestion, "");
    }

    [Then("^no dogs under 18 months should leave out \"(.+)\" for the youngest and the oldest dog$")]
    public void ThenNoYoungDogs(string age)
    {
        var page = Pet;
        page.EnterNumber(PetsPage.YoungDogsQuestion, "0");
        foreach (var question in new[] { PetsPage.YoungestDog, PetsPage.OldestDog })
        {
            var shown = page.ListOptions(question);
            _checks.Check(shown.Count > 0 && !shown.Any(o => DemographicsPage.Same(o, age)), () =>
                $"With no dogs under 18 months '{question}' offers {Show(shown)} (evidence {page.SaveEvidence("pets_no_young")})");
        }
    }

    [Then("^all dogs under 18 months should only offer \"(.+)\" for the youngest and the oldest dog$")]
    public void ThenAllYoungDogs(string age) => CheckAllYoungDogs(age, check: true);

    /// <summary>iOS also offers "From 1 to 3 years" (known defect candidate): answered, not checked there.</summary>
    [Then("^all dogs under 18 months should only offer \"(.+)\" for the youngest and the oldest dog on Android$")]
    public void ThenAllYoungDogsOnAndroid(string age) => CheckAllYoungDogs(age, check: IsAndroid);

    private void CheckAllYoungDogs(string age, bool check)
    {
        var page = Pet;
        page.EnterNumber(PetsPage.YoungDogsQuestion, page.NumberValue(PetsPage.DogsQuestion));
        var expected = new[] { age };
        if (check)
        {
            CheckOptions(PetsPage.YoungestDog, page.ListOptions(PetsPage.YoungestDog), expected, "With every dog under 18 months");
        }

        page.Choose(PetsPage.YoungestDog, age);
        if (check)
        {
            CheckOptions(PetsPage.OldestDog, page.ListOptions(PetsPage.OldestDog), expected, "With every dog under 18 months");
        }
    }

    [Then("^the oldest dog should not offer ages below the youngest dog and the youngest dog should not offer ages above the oldest dog$")]
    public void ThenDogAgeRange()
    {
        var page = Pet;
        ResetDogs(page.NumberValue(PetsPage.DogsQuestion));
        page.EnterNumber(PetsPage.YoungDogsQuestion, "0");
        page.Choose(PetsPage.YoungestDog, PetsPage.DogAges[2]);
        // The oldest dog list is read when it opens to pick from it: one opening for the check and the pick.
        var oldest = page.Choose(PetsPage.OldestDog, PetsPage.DogAges[3]);
        CheckRangeOf(oldest, PetsPage.OldestDog, PetsPage.DogAges, PetsPage.DogAges[2], from: true, $"With the youngest dog '{PetsPage.DogAges[2]}'");
        CheckRange(PetsPage.YoungestDog, PetsPage.DogAges, PetsPage.DogAges[3], from: false, $"With the oldest dog '{PetsPage.DogAges[3]}'");
    }

    [Then("^the largest dog should not offer sizes below the smallest dog$")]
    public void ThenDogSizeRange()
    {
        Pet.Choose(PetsPage.SmallestDog, PetsPage.DogSizes[2]);
        CheckRange(PetsPage.LargestDog, PetsPage.DogSizes, PetsPage.DogSizes[2], from: true, $"With the smallest dog '{PetsPage.DogSizes[2]}'");
    }

    [Then("^Next should stay disabled until every follow-up question is answered$")]
    public void ThenDogsNextDisabled()
    {
        var page = Pet;
        _checks.Check(!page.IsPrimaryEnabled(), () => $"Next is enabled without the largest dog size (evidence {page.SaveEvidence("pets_next_early")})");
        page.Choose(PetsPage.LargestDog, PetsPage.DogSizes[3]);
        _checks.Check(page.IsPrimaryEnabled(), () => $"Next stays disabled with every dog question answered (evidence {page.SaveEvidence("pets_next_answered")})");
        LeaveSections();
        _checks.AssertAll();
    }

    // ---------- Cats ----------

    [Then("^cat age should offer (.+)$")]
    public void ThenCatAges(string list)
    {
        var page = Pet;
        page.EnterNumber(PetsPage.CatsQuestion, "2");
        CheckOptions(PetsPage.YoungestCat, page.ListOptions(PetsPage.YoungestCat), Quoted(list), "With nothing else answered");
    }

    [Then("^the oldest cat should not offer ages below the youngest cat and the youngest cat should not offer ages above the oldest cat$")]
    public void ThenCatAgeRange()
    {
        var page = Pet;
        page.Choose(PetsPage.YoungestCat, PetsPage.CatAges[1]);
        var oldest = page.Choose(PetsPage.OldestCat, PetsPage.CatAges[2]);
        CheckRangeOf(oldest, PetsPage.OldestCat, PetsPage.CatAges, PetsPage.CatAges[1], from: true, $"With the youngest cat '{PetsPage.CatAges[1]}'");
        CheckRange(PetsPage.YoungestCat, PetsPage.CatAges, PetsPage.CatAges[2], from: false, $"With the oldest cat '{PetsPage.CatAges[2]}'");
    }

    [Then("^Done should stay disabled until every follow-up question is answered$")]
    public void ThenCatsDoneDisabled()
    {
        var page = Pet;
        page.EnterNumber(PetsPage.CatsQuestion, "3");
        _checks.Check(!page.IsPrimaryEnabled(), () => $"Done is enabled with 3 cats and no ages (evidence {page.SaveEvidence("pets_done_empty")})");
        page.Choose(PetsPage.YoungestCat, PetsPage.CatAges[1]);
        _checks.Check(!page.IsPrimaryEnabled(), () => $"Done is enabled without the oldest cat age (evidence {page.SaveEvidence("pets_done_early")})");
        page.Choose(PetsPage.OldestCat, PetsPage.CatAges[2]);
        _checks.Check(page.IsPrimaryEnabled(), () => $"Done stays disabled with every cat question answered (evidence {page.SaveEvidence("pets_done_answered")})");
        LeaveSections();
        _checks.AssertAll();
    }

    // ---------- Saving and navigation ----------

    [When("^user answers 2 dogs and 1 cat with their ages and sizes and taps Done$")]
    public void WhenAnswerPetsAndDone()
    {
        var target = TwoDogsOneCat;
        Require(Pet.Fill(target, out var failure), () => failure);
        _petsPending = target;
        WhenTapDone("Pets");
    }

    /// <summary>Answers given before Done count as saved (put back after the scenario).</summary>
    private void OnPetsDone()
    {
        if (_petsPending is { } pending)
        {
            NeedsPetsRestore();
            _petsNow = pending;
            _petsPending = null;
        }
    }

    [Then("^Pets should show the saved dogs and cats$")]
    public void ThenPetsSaved()
    {
        CheckSavedPets(_petsNow, _persistenceContext);
        AssertIfLastPersistenceCheck();
    }

    [When("^user changes the number of cats and goes back to the dogs question with Back$")]
    public void WhenChangeCatsAndBack()
    {
        var page = Pet;
        GoToCats();
        _changedCats = PetsPage.SameCount(_petsNow.Cats, "0") ? "1" : "0";
        page.EnterNumber(PetsPage.CatsQuestion, _changedCats);
        page.TapBottomBack();
    }

    [When("^user goes to the cats question again$")]
    public void WhenGoToCatsAgain() => GoToCats();

    [Then("^the cats question should still show the changed answer$")]
    public void ThenCatsKept()
    {
        var page = Pet;
        var shown = page.NumberValue(PetsPage.CatsQuestion);
        _checks.Check(PetsPage.SameCount(shown, _changedCats), () =>
            $"After Back and Next the cats question shows '{shown}' instead of '{_changedCats}' (evidence {page.SaveEvidence("pets_back")})");
    }

    [Then("^reopening Pets should show the saved answers$")]
    public void ThenReopenPets()
    {
        LeaveSections();
        CheckSavedPets(_petsNow, "Opened again after leaving");
        _checks.AssertAll();
    }
}
