using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>My Profile screen: banner, privacy note, section cards and their locked / completed state.</summary>
public sealed partial class DemographicsSteps
{
    private bool _invisibleElementsIncluded;

    [Then("^My Profile should show the \"([^\"]+)\" banner$")]
    public void ThenBannerOnly(string title) => ThenBanner(title, "");

    // Reqnroll drops an optional group that did not match (fewer arguments), so the banner without ticks has its own binding.
    [Then("^My Profile should show the \"([^\"]+)\" banner with (all five steps|the first step) ticked$")]
    public void ThenBanner(string title, string ticked)
    {
        var page = Profile;
        var shown = page.BannerTitle();
        _checks.Check(shown == title, () => $"My Profile shows the banner '{shown}' instead of '{title}' (evidence {page.SaveEvidence("banner")})");
        if (MyProfilePage.Banners.TryGetValue(title, out var text))
        {
            _checks.Check(page.ShowsText(text), () => $"The '{title}' banner does not say '{text}' (evidence {page.SaveEvidence("banner_text")})");
        }

        var expected = ticked switch
        {
            "all five steps" => 5,
            "the first step" => 1,
            _ => 0,
        };
        var steps = page.TickedSteps();
        _checks.Check(steps == expected, () => $"The banner shows {steps} ticked steps instead of {expected} (evidence {page.SaveEvidence("banner_steps")})");
    }

    [Then("^My Profile should show the privacy note with the \"Privacy policy\" link$")]
    public void ThenPrivacyNote()
    {
        var page = Profile;
        _checks.Check(page.ShowsText(MyProfilePage.PrivacyNote), () => $"My Profile does not show '{MyProfilePage.PrivacyNote}'");
        _checks.Check(page.ShowsText(MyProfilePage.PrivacyLink), () => $"My Profile does not show the '{MyProfilePage.PrivacyLink}' link (evidence {page.SaveEvidence("privacy_link")})");
    }

    [Then("^My Profile should show the five sections in order, each marked \"Completed\"$")]
    public void ThenSectionsCompleted() => CheckSectionStatuses(_ => MyProfilePage.Completed);

    [Then("^every section should be marked \"Completed\"$")]
    public void ThenEverySectionCompleted()
    {
        CheckSectionStatuses(_ => MyProfilePage.Completed);
        _checks.AssertAll();
    }

    [Then("^My Profile should show every section with its subtitle$")]
    public void ThenSubtitles(Table table)
    {
        var expected = table.Rows.ToDictionary(r => r["Section"], r => r["Subtitle"]);
        CheckSectionStatuses(s => expected[s]);
    }

    /// <summary>The five sections in order, each with the expected text under its title.</summary>
    private void CheckSectionStatuses(Func<string, string> expected)
    {
        var page = Profile;
        var shown = page.SectionStatuses();
        var titles = shown.Select(s => s.Title).ToList();
        _checks.Check(titles.SequenceEqual(MyProfilePage.Sections), () =>
            $"My Profile shows the sections '{string.Join(" | ", titles)}' instead of '{string.Join(" | ", MyProfilePage.Sections)}' " +
            $"(evidence {page.SaveEvidence("sections")})");
        foreach (var (title, status) in shown)
        {
            var want = expected(title);
            _checks.Check(DemographicsPage.Same(status, want), () => $"{title} shows '{status}' instead of '{want}'");
        }
    }

    [Then("^every section should open its own screen and back should return to My Profile$")]
    public void ThenEverySectionOpens()
    {
        foreach (var section in MyProfilePage.Sections)
        {
            Profile.Open(section);
            var page = Section(section);
            if (!page.IsDisplayed(12))
            {
                _checks.Fail($"{section} did not open from My Profile (evidence {page.SaveEvidence("section_open")})");
                CheckOnMyProfile($"After tapping {section}", 2);
                continue;
            }

            page.TapTopBack();
            _checks.Check(!page.AsksToLeave(), () => $"Back from {section} without changes asked '{DemographicsPage.LeaveTitle}'");
            LeaveSections();
            CheckOnMyProfile($"Back from {section}");
        }
    }

    [Then("^only Your details should be open and the other four sections should be locked$")]
    public void ThenOnlyYourDetailsOpen() => CheckUnlocked(1);

    [Then("^Household should be unlocked and Employment, Pets and Shopping details should still be locked$")]
    public void ThenHouseholdUnlocked() => CheckUnlocked(2);

    [Then("^Employment should be unlocked and Pets and Shopping details should still be locked$")]
    public void ThenEmploymentUnlocked() => CheckUnlocked(3);

    [Then("^Pets should be unlocked and Shopping details should still be locked$")]
    public void ThenPetsUnlocked() => CheckUnlocked(4);

    [Then("^Shopping details should be unlocked$")]
    public void ThenShoppingUnlocked() => CheckUnlocked(5);

    /// <summary>The first <paramref name="open"/> sections can be opened, the others are locked.</summary>
    private void CheckUnlocked(int open)
    {
        var page = Profile;
        CheckOnMyProfile("Before checking the locked sections", 4);
        for (var i = 0; i < MyProfilePage.Sections.Length; i++)
        {
            var section = MyProfilePage.Sections[i];
            var unlocked = page.IsUnlocked(section);
            var want = i < open;
            _checks.Check(unlocked == want, () =>
                $"{section} is {(unlocked ? "open" : "locked")} instead of {(want ? "open" : "locked")} (evidence {page.SaveEvidence("locked_" + i)})");
        }
    }

    [Then("^tapping a locked section should keep the user on My Profile$")]
    public void ThenLockedSectionStays()
    {
        var page = Profile;
        var locked = MyProfilePage.Sections.Skip(1).FirstOrDefault(s => !page.IsUnlocked(s));
        if (locked is null)
        {
            _checks.Fail("No locked section to tap");
            return;
        }

        page.Open(locked, expectOpen: false);
        _checks.Check(!Section(locked).IsDisplayed(2), () => $"Tapping the locked {locked} opened it (evidence {page.SaveEvidence("locked_open")})");
        LeaveSections();
        CheckOnMyProfile($"After tapping the locked {locked}", 4);
    }

    // ---------- Privacy policy ----------

    [When("^user opens \"Privacy policy\" from My Profile$")]
    public void WhenOpenPrivacyPolicy() => Profile.OpenPrivacyPolicy();

    [Then("^Privacy Policy page should be displayed$")]
    public void ThenPrivacyPolicyShown()
    {
        var page = PageFactory.Legal(LegalPage.FromMenuRow("Privacy Policy"));
        var shown = page.IsDisplayed(10);
        if (!shown && !Profile.IsDisplayed(0) && page.IsWebContentHiddenFromAutomation("Privacy Policy"))
        {
            // BrowserStack Samsung marks the web content not visible to the user (see MenuSteps.WebContentShown).
            page.IncludeInvisibleElements(true);
            _invisibleElementsIncluded = true;
            shown = page.IsDisplayed(15);
        }

        _checks.Check(shown, () => $"'Privacy policy' did not open the Privacy Policy page (evidence {page.SaveEvidence("privacy_policy")})");
        _checks.Check(page.IsAppInForeground(), "'Privacy policy' left the app");
    }

    [Then("^back should return to My Profile$")]
    public void ThenBackToMyProfile()
    {
        var page = PageFactory.Legal(LegalPage.FromMenuRow("Privacy Policy"));
        ExcludeInvisibleElements();
        try
        {
            page.TapBack();
        }
        catch (OpenQA.Selenium.WebDriverException)
        {
            // the check below records where the user is
        }

        CheckOnMyProfile("Back from Privacy Policy", 10);
        _checks.AssertAll();
    }

    [AfterScenario(Order = 8000)]
    public void ExcludeInvisibleElements()
    {
        if (!_invisibleElementsIncluded)
        {
            return;
        }

        try
        {
            Profile.IncludeInvisibleElements(false);
        }
        catch (OpenQA.Selenium.WebDriverException)
        {
            Core.Waits.InvisibleElementsIncluded = false;
        }

        _invisibleElementsIncluded = false;
    }

    // ---------- Known defects ----------

    [Then("^the top bar of My Profile should have no text$")]
    public void ThenMyProfileTopBarBlank()
    {
        var page = Profile;
        page.ScrollToTop();
        var title = page.TopBarTitle();
        _checks.Check(title.Length == 0, () => $"My Profile shows '{title}' at the top where nothing should be written (evidence {page.SaveEvidence("my_profile_top_bar")})");
        _checks.AssertAll();
    }
}
