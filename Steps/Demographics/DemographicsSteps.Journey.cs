using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>
/// My Profile journeys across sections: a new account answering every section for the first time (each section opens
/// only after the one before it is submitted; the account is deleted afterwards) and Employment asking to be reconfirmed
/// when its chief income earner leaves the household.
/// </summary>
public sealed partial class DemographicsSteps
{
    private const string FirstTimeShopper = "Chinese";

    // ---------- New account: first submit of every section ----------

    /// <summary>Opens the section unless it is already open.</summary>
    private void EnsureSectionOpen(string section)
    {
        if (!Section(section).IsDisplayed(1))
        {
            LeaveSections();
            OpenSection(section);
        }
    }

    private void SaveOrFail(DemographicsPage page, string section)
    {
        Require(SaveSection(page, section, out var failure), () => failure);
        CheckOnMyProfile($"Continue on '{section} completed'", 12);
    }

    [When("^user completes Your details$")]
    public void WhenCompleteYourDetails()
    {
        EnsureSectionOpen("Your details");
        var page = Details;
        page.Enter(DetailField.FirstName, "Newbie");
        page.Enter(DetailField.LastName, "Tester");
        page.SelectGender("Male");
        page.Enter(DetailField.DateOfBirth, "15/06/1990");
        // No read-back: on iOS the address list opens about a second later and hides the postcode field.
        page.Enter(DetailField.Postcode, "E16AN", readBack: false);
        if (page.AddressListShown(3))
        {
            // iOS: the postcode opens the address list; the picked address fills Address Lines 1 and 4.
            page.PickFirstAddress();
        }
        else
        {
            page.Enter(DetailField.Address1, "1 Test Street");
        }

        SaveOrFail(page, "Your details");
    }

    [When("^user completes Household for the first time$")]
    public void WhenCompleteHouseholdFirstTime()
    {
        EnsureSectionOpen("Household");
        var page = House;
        _checks.Check(page.SelectedOption().Length == 0 && !page.IsPrimaryEnabled(), () =>
            $"The first Household starts with a household type picked or Next enabled (evidence {page.SaveEvidence("first_household_q1")})");
        page.Pick(HouseholdPage.ShareFamily);
        page.Tap("Next");
        page.EnterSize("2");
        page.Tap("Next");
        page.ConfirmSize(true);
        SetAgeGroups(2, 0, 2);
        page.Tap("Next");
        page.FillCard(HouseholdPage.AdultHeader(2), NewAdult);
        page.Tap("Next");
        Require(page.ShowsQuestion(HouseholdPage.ShopperQuestion, 5), () =>
            $"The main shopper question was not reached (evidence {page.SaveEvidence("first_household_shopper")})");

        // Android starts with no main shopper, iOS with "Me" (discovery 09/12/2026).
        var shopper = page.SelectedOption();
        var expected = IsAndroid ? "" : HouseholdPage.Me;
        _checks.Check(shopper == expected, () =>
            $"The first main shopper question shows '{shopper}' instead of '{expected}' (evidence {page.SaveEvidence("first_household_shopper_value")})");
        page.Pick(HouseholdPage.Me);
        var label = page.PrimaryLabel();
        _checks.Check(label == "Next", () => $"The first main shopper question shows '{label}': the ethnicity is not asked (evidence {page.SaveEvidence("first_household_ethnicity")})");
        page.Tap(label.Length > 0 ? label : "Next");
        _checks.Check(page.IsEthnicityShown(5), () => $"The first Household does not ask the main shopper's ethnicity (evidence {page.SaveEvidence("first_household_no_ethnicity")})");
        page.PickEthnicity(false, FirstTimeShopper);
        SaveOrFail(page, "Household");
    }

    [When("^user completes Employment for the first time$")]
    public void WhenCompleteEmploymentFirstTime()
    {
        EnsureSectionOpen("Employment");
        var page = Work;
        // Android starts with no chief income earner, iOS with "Me" (discovery 09/12/2026).
        var chief = page.AsksChiefEarner() ? page.SelectedOption() : "(not asked)";
        var expected = IsAndroid ? "" : HouseholdPage.Me;
        _checks.Check(chief == expected, () =>
            $"The first chief income earner question shows '{chief}' instead of '{expected}' (evidence {page.SaveEvidence("first_employment_chief")})");
        Require(page.Apply(new EmploymentAnswers(HouseholdPage.Me, "£0 - £9,999", "Full time education"), out var failure), () => failure);
        CheckOnMyProfile("Continue on 'Employment completed'", 12);
    }

    [When("^user completes Pets with no dogs and no cats$")]
    public void WhenCompletePetsFirstTime()
    {
        EnsureSectionOpen("Pets");
        var page = Pet;
        var dogs = page.NumberValue(PetsPage.DogsQuestion);
        _checks.Check(PetsPage.SameCount(dogs, "0") && page.IsPrimaryEnabled(), () =>
            $"The first Pets starts with '{dogs}' dogs or Next disabled instead of 0 and Next enabled (evidence {page.SaveEvidence("first_pets")})");
        Require(page.Apply(new PetsAnswers("0", Array.Empty<PetAnswer>(), "0", Array.Empty<PetAnswer>()), out var failure), () => failure);
        CheckOnMyProfile("Continue on 'Pets completed'", 12);
    }

    [When("^user completes Shopping details for the first time$")]
    public void WhenCompleteShoppingFirstTime()
    {
        EnsureSectionOpen("Shopping details");
        var page = Shop;
        var picked = page.Picked();
        var enabled = page.IsPrimaryEnabled();
        _checks.Check(picked.Count == 0 && !enabled, () =>
            $"The first Shopping details starts with {Show(picked)} picked and Done {(enabled ? "enabled" : "disabled")} (evidence {page.SaveEvidence("first_shopping")})");
        Require(page.Apply(new[] { "Tesco" }, out var failure), () => failure);
        CheckOnMyProfile("Continue on 'Shopping details completed'", 12);
    }

    // ---------- Employment reconfirm ----------

    [Given("^another adult of the household is the chief income earner$")]
    public void GivenOtherAdultIsChief()
    {
        if (!HouseholdBaselines.ContainsKey(_account.Email))
        {
            LeaveSections();
            OpenSection("Household");
        }

        RememberHousehold();
        Require(_household.People.Count > 0, () => $"The household of {_account.Email} has no other adult: {_household}");
        _otherPerson = _household.People[0].Name;

        // Household is put back before Employment: Employment's chief income earner must be in the household again.
        NeedsHouseholdRestore();
        LeaveSections();
        OpenSection("Employment");
        RememberEmployment();
        var target = _employment! with { Chief = _otherPerson };
        NeedsEmploymentRestore();
        Require(Work.Apply(target, out var failure), () => failure);
        _employmentNow = target;
    }

    [When("^user removes that adult from Household and saves it$")]
    public void WhenRemoveChiefFromHousehold()
    {
        WhenRemoveShopper();
        SaveHouseholdFromShopper();
        _householdNow = WithPeople(_householdNow, _householdNow.People.Where(p => !DemographicsPage.Same(p.Name, _otherPerson)).ToList());
    }

    [Then("^Employment should show \"(.+)\" instead of \"Completed\"$")]
    public void ThenEmploymentReconfirm(string text)
    {
        OpenMyProfile();
        var status = Profile.SectionStatuses().FirstOrDefault(s => s.Title == "Employment").Status ?? "";
        _checks.Check(DemographicsPage.Same(status, text), () =>
            $"Employment shows '{status}' instead of '{text}' after its chief income earner left the household (evidence {Profile.SaveEvidence("employment_reconfirm")})");
    }

    [When("^user answers Employment again$")]
    public void WhenAnswerEmploymentAgain()
    {
        OpenSection("Employment");
        var page = Work;
        _checks.Check(!page.AsksChiefEarner(1), () =>
            $"Employment still asks for the chief income earner of a one-adult household (evidence {page.SaveEvidence("employment_again_chief")})");
        var target = _employment! with { Chief = "" };
        Require(page.Apply(target, out var failure), () => failure);
        _employmentNow = target;
    }

    [Then("^Employment should be marked \"Completed\" again$")]
    public void ThenEmploymentCompletedAgain()
    {
        ThenStillCompleted("Employment");
        _checks.AssertAll();
    }
}
