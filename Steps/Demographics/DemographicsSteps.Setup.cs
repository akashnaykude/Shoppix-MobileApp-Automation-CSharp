using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>
/// My Profile account setup: gives a profile account (e.g. of a new run target) the answers every My Profile feature starts
/// from. Sections already answered that way are left as they are, so the scenario costs one My Profile read otherwise.
/// </summary>
public sealed partial class DemographicsSteps
{
    /// <summary>Shared with a partner and a child (Household needs another adult and a child; Employment a chief earner).</summary>
    private static HouseholdAnswers SetupHousehold => new(
        HouseholdPage.ShareFamily, 3, 2, 1,
        new[] { new PersonCard("Person 2", "Partner", "Female", "1995", "3", true) },
        new[] { new PersonCard("Child 1", "Kid", "Male", "2020", "5", true) },
        HouseholdPage.Me);

    [Given("^the profile account has every My Profile section answered$")]
    public void GivenEverySectionAnswered()
    {
        UseProfileAccount();
        _setupStatuses = null;
        Require(Status("Your details") == MyProfilePage.Completed, () =>
            $"Your details of {_account.Email} is not completed: run the Your details feature or complete it in the app first");

        var stored = ProfileAccount.LoadBaseline<HouseholdAnswers>("household");
        var household = Status("Household") != MyProfilePage.Completed ? null
            : stored is { IsSingle: false, Children: > 0 } && stored.People.Count > 0 ? stored
            : ReadSection("Household", () => House.ReadAnswers());
        if (household is null || household.IsSingle || household.People.Count == 0 || household.Children == 0)
        {
            Console.WriteLine($"Household of {_account.Email} is {(household?.ToString() ?? "not completed")}: answering {SetupHousehold}");
            SetUp("Household", () => House.Apply(SetupHousehold, HouseholdPage.RestoreEthnicity, out var failure) ? "" : failure);
            ProfileAccount.SaveBaseline("household", SetupHousehold);
        }
        else if (!DemographicsPage.Same(household.Shopper, HouseholdPage.Me))
        {
            // The main shopper scenarios pick "another adult" than the saved shopper and the user: with two adults that
            // needs the user as saved shopper (Android BrowserStack account had its other adult, run dm_abs_hh1).
            var withMe = household with { Shopper = HouseholdPage.Me };
            Console.WriteLine($"Household of {_account.Email} has the main shopper '{household.Shopper}': answering '{HouseholdPage.Me}'");
            SetUp("Household", () =>
            {
                _householdNow = household;
                WalkTo("shopper");
                return House.ApplyFromShopper(withMe, HouseholdPage.RestoreEthnicity, out var failure) ? "" : failure;
            });
            ProfileAccount.SaveBaseline("household", withMe);
            HouseholdBaselines.Remove(_account.Email);
        }
        else if (stored is null)
        {
            ProfileAccount.SaveBaseline("household", household);
        }

        if (Status("Employment") != MyProfilePage.Completed)
        {
            var employment = new EmploymentAnswers(HouseholdPage.Me, "£0 - £9,999", "Full time education");
            Console.WriteLine($"Employment of {_account.Email} is not completed: answering {employment}");
            SetUp("Employment", () => Work.Apply(employment, out var failure) ? "" : failure);
        }

        if (Status("Pets") != MyProfilePage.Completed)
        {
            Console.WriteLine($"Pets of {_account.Email} is not completed: answering 0 dogs and 0 cats");
            SetUp("Pets", () => Pet.Apply(new PetsAnswers("0", Array.Empty<PetAnswer>(), "0", Array.Empty<PetAnswer>()), out var failure) ? "" : failure);
        }

        if (Status("Shopping details") != MyProfilePage.Completed)
        {
            Console.WriteLine($"Shopping details of {_account.Email} is not completed: answering Tesco");
            SetUp("Shopping details", () => Shop.Apply(new[] { "Tesco" }, out var failure) ? "" : failure);
        }

        Status("Your details");
        var statuses = _setupStatuses!.Select(s => (Title: s.Key, Status: s.Value)).ToList();
        Require(statuses.Count == MyProfilePage.Sections.Length && statuses.All(s => s.Status == MyProfilePage.Completed), () =>
            $"My Profile of {_account.Email} shows [{string.Join(", ", statuses.Select(s => $"{s.Title}: {s.Status}"))}] after the setup (evidence {Profile.SaveEvidence("setup_statuses")})");
    }

    // The section statuses read once (read again after a section was answered).
    private Dictionary<string, string>? _setupStatuses;

    private string Status(string section)
    {
        if (_setupStatuses is null)
        {
            OpenMyProfile();
            _setupStatuses = Profile.SectionStatuses().ToDictionary(s => s.Title, s => s.Status);
        }

        return _setupStatuses.GetValueOrDefault(section, "");
    }

    private T ReadSection<T>(string section, Func<T> read)
    {
        OpenSection(section);
        var value = read();
        LeaveSections();
        return value;
    }

    /// <summary>Opens the section, answers and saves it (<paramref name="apply"/> returns "" or the failure).</summary>
    private void SetUp(string section, Func<string> apply)
    {
        LeaveSections();
        OpenSection(section);
        var failure = apply();
        Require(failure.Length == 0, () => failure);
        LeaveSections();
        _setupStatuses = null;
    }
}
