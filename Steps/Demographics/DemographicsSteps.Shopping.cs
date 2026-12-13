using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>
/// My Profile > Shopping details. The saved loyalty cards of the account are read once per run (the first time a scenario
/// opens Shopping details, kept in the baseline file of the run target) and every scenario that saves them puts them back.
/// A saved "None of them" opens with nothing picked (as designed), so an empty page of a completed section means "None of
/// them".
/// </summary>
public sealed partial class DemographicsSteps
{
    private static ShoppingDetailsPage Shop => PageFactory.ShoppingDetails();

    // The saved loyalty cards of each account when the run started.
    private static readonly Dictionary<string, List<string>> ShoppingBaselines = new(StringComparer.OrdinalIgnoreCase);

    private List<string> _stores = new();
    private List<string> _storesNow = new();
    private List<string>? _storesPending;

    /// <summary>The picked cards as saved: nothing picked means "None of them" (see the class remarks).</summary>
    private static List<string> AsSaved(List<string> picked) =>
        picked.Count == 0 ? new List<string> { ShoppingDetailsPage.NoneOfThem } : picked;

    /// <summary>What the page shows for saved cards: nothing for "None of them".</summary>
    private static List<string> AsShown(List<string> saved) =>
        saved.Contains(ShoppingDetailsPage.NoneOfThem) ? new List<string>() : saved;

    private static bool SameStores(IEnumerable<string> a, IEnumerable<string> b) =>
        a.Select(DemographicsPage.Norm).OrderBy(s => s).SequenceEqual(b.Select(DemographicsPage.Norm).OrderBy(s => s));

    private void RememberShopping()
    {
        if (!ShoppingBaselines.TryGetValue(_account.Email, out var saved))
        {
            var stored = ProfileAccount.LoadBaseline<List<string>>("shopping");
            var shown = AsSaved(Shop.Picked());
            if (stored is null)
            {
                saved = shown;
                ProfileAccount.SaveBaseline("shopping", saved);
            }
            else
            {
                saved = stored;
                if (!SameStores(shown, saved))
                {
                    Console.WriteLine($"Shopping details of {_account.Email} differ from the baseline ({string.Join(", ", shown)}): putting back {string.Join(", ", saved)}");
                    Require(Shop.Apply(saved, out var failure), () => failure);
                    OpenSection("Shopping details");
                }
            }

            ShoppingBaselines[_account.Email] = saved;
            Console.WriteLine($"Shopping details of {_account.Email}: {string.Join(", ", saved)}");
        }

        _stores = saved;
        _storesNow = saved;
    }

    private void NeedsShoppingRestore() => NeedsRestore("Shopping details", RestoreShopping);

    private void RestoreShopping()
    {
        OpenSection("Shopping details");
        if (!Shop.Apply(_stores, out var failure))
        {
            throw new InvalidOperationException(failure);
        }
    }

    /// <summary>Two stores the saved cards do not have.</summary>
    private List<string> TwoOtherStores()
    {
        var candidates = new[] { "Asda", "Lidl", "Boots", "Ocado" };
        return candidates.Where(s => !_storesNow.Any(n => DemographicsPage.Same(n, s))).Take(2).ToList();
    }

    private void CheckPicked(IEnumerable<string> expected, List<string> shown, string context)
    {
        var want = expected.ToList();
        _checks.Check(SameStores(shown, want), () =>
            $"{context}: Shopping details shows {Show(shown)} picked instead of {Show(want)} (evidence {Shop.SaveEvidence("shopping_picked")})");
    }

    /// <summary>Checks the picked cards (shown as saved), opening Shopping details when it is not open; left afterwards.</summary>
    private void CheckSavedShopping(string context)
    {
        if (!Shop.IsDisplayed(1))
        {
            LeaveSections();
            OpenSection("Shopping details");
        }

        CheckPicked(AsShown(_storesNow), Shop.Picked(), context);
        RestoreInPlaceAfterLastCheck("Shopping details", () => Shop.Apply(_stores, out _));
        LeaveSections();
    }

    // ---------- Options ----------

    [Then("^Shopping details should ask \"(.+)\" with these options in order$")]
    public void ThenShoppingOptions(string question, Table table)
    {
        var page = Shop;
        _checks.Check(page.ShowsText(question), () => $"Shopping details does not ask '{question}' (evidence {page.SaveEvidence("shopping_question")})");
        var expected = table.Rows.Select(r => r["Option"].Trim()).ToList();
        var shown = page.Cards().Options;
        _checks.Check(shown.Count == expected.Count && shown.Zip(expected).All(p => DemographicsPage.Same(p.First, p.Second)), () =>
            $"Shopping details offers {Show(shown)} instead of {Show(expected)} (evidence {page.SaveEvidence("shopping_options")})");
    }

    [Then("^several stores should be selectable together$")]
    public void ThenSeveralStores()
    {
        var page = Shop;
        var stores = TwoOtherStores();
        foreach (var store in stores)
        {
            page.Toggle(store);
        }

        var picked = page.Picked();
        _checks.Check(stores.All(s => picked.Contains(s)) && !picked.Contains(ShoppingDetailsPage.NoneOfThem), () =>
            $"After picking {Show(stores)} Shopping details shows {Show(picked)} picked (evidence {page.SaveEvidence("shopping_several")})");
    }

    [Then("^picking \"None of them\" should clear every store$")]
    public void ThenNoneClears()
    {
        var page = Shop;
        page.Toggle(ShoppingDetailsPage.NoneOfThem);
        CheckPicked(new[] { ShoppingDetailsPage.NoneOfThem }, page.Picked(), "After picking 'None of them'");
    }

    [Then("^picking a store should clear \"None of them\"$")]
    public void ThenStoreClearsNone()
    {
        var page = Shop;
        page.Toggle("Tesco");
        CheckPicked(new[] { "Tesco" }, page.Picked(), "After picking 'Tesco' with 'None of them' picked");
        _lastPicked = "Tesco";
    }

    /// <summary>iOS disables the stores while "None of them" is picked (known defect candidate): only Android is checked.</summary>
    [Then("^picking a store should clear \"None of them\" on Android$")]
    public void ThenStoreClearsNoneOnAndroid()
    {
        if (IsAndroid)
        {
            ThenStoreClearsNone();
        }
    }

    // The option the scenario picked last ("None of them" until a store is picked over it).
    private string _lastPicked = ShoppingDetailsPage.NoneOfThem;

    [Then("^nothing selected should keep Done disabled$")]
    public void ThenNothingDisablesDone()
    {
        var page = Shop;
        page.Toggle(_lastPicked);
        var picked = page.Picked();
        var enabled = page.IsPrimaryEnabled();
        _checks.Check(picked.Count == 0 && !enabled, () =>
            $"With {Show(picked)} picked Done is {(enabled ? "enabled" : "disabled")} (evidence {page.SaveEvidence("shopping_nothing")})");
        LeaveSections();
        _checks.AssertAll();
    }

    // ---------- Saving and navigation ----------

    [When("^user picks two stores and taps Done$")]
    public void WhenPickTwoStoresAndDone()
    {
        var stores = TwoOtherStores();
        Shop.PickOnly(stores);
        _storesPending = stores;
        WhenTapDone("Shopping details");
    }

    [When("^user picks \"None of them\" and taps Done$")]
    public void WhenPickNoneAndDone()
    {
        var page = Shop;
        if (_storesNow.Contains(ShoppingDetailsPage.NoneOfThem))
        {
            // Saved "None of them" opens with nothing picked: pick it again.
            page.Toggle(ShoppingDetailsPage.NoneOfThem);
        }
        else
        {
            page.PickOnly(new[] { ShoppingDetailsPage.NoneOfThem });
        }

        _storesPending = new List<string> { ShoppingDetailsPage.NoneOfThem };
        WhenTapDone("Shopping details");
    }

    /// <summary>Cards picked before Done count as saved (put back after the scenario).</summary>
    private void OnShoppingDone()
    {
        if (_storesPending is { } pending)
        {
            NeedsShoppingRestore();
            _storesNow = pending;
            _storesPending = null;
        }
    }

    [Then("^Shopping details should show the two stores selected$")]
    public void ThenTwoStoresSaved()
    {
        CheckSavedShopping(_persistenceContext);
        AssertIfLastPersistenceCheck();
    }

    [Then("^Shopping details should open with nothing selected and Done disabled$")]
    public void ThenOpensEmpty()
    {
        LeaveSections();
        OpenSection("Shopping details");
        var page = Shop;
        var picked = page.Picked();
        var enabled = page.IsPrimaryEnabled();
        _checks.Check(picked.Count == 0 && !enabled, () =>
            $"After saving 'None of them' Shopping details opens with {Show(picked)} picked and Done {(enabled ? "enabled" : "disabled")} (evidence {page.SaveEvidence("shopping_none_saved")})");
        if (page.Apply(_stores, out _))
        {
            NoRestoreNeeded("Shopping details");
        }

        LeaveSections();
        _checks.AssertAll();
    }

    [When("^user picks another store without saving$")]
    public void WhenPickAnotherStore() => Shop.Toggle(TwoOtherStores()[0]);

    [Then("^reopening Shopping details should show the saved stores$")]
    public void ThenReopenShopping()
    {
        CheckSavedShopping("Opened again after leaving");
        _checks.AssertAll();
    }

    // ---------- Known defects ----------

    [Then("^the completed message should be \"(.+)\"$")]
    public void ThenCompletedMessage(string message)
    {
        var page = Shop;
        Require(page.IsCompletedDialogShown(DemographicsPage.SaveTimeout), () => $"'Shopping details completed' was not shown (evidence {page.SaveEvidence("shopping_completed")})");
        var shown = page.CompletedDialogText().Trim();
        _checks.Check(shown == message, () => $"The completed message is '{shown}' instead of '{message}' (evidence {page.SaveEvidence("shopping_message")})");
        page.TapDialog("Continue");
        _checks.AssertAll();
    }
}
