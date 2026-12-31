using System.Text.RegularExpressions;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>
/// My Profile update reminder popup (UpdateReminder.feature): the reminder row of the profile account is set in the stage DB
/// (<see cref="UserTriggers"/>), the app is started again and the popup, the section it opens, the DB row and the reward are
/// checked. The reminder is switched off after every scenario (other features must never see the popup).
/// </summary>
public sealed partial class DemographicsSteps
{
    private const string Reminders = "Household|Pets|ProfileUpdate|Employment|ShoppingDetails";

    private string? _triggerUser;
    private byte _triggerType;
    private UserTriggers.Reward? _rewardBefore;

    private static UpdateReminderPopup Popup => PageFactory.UpdateReminder();

    private static readonly Dictionary<string, int> DismissedAgo = new()
    {
        ["47 hours 50 minutes"] = 47 * 60 + 50,
        ["48 hours 10 minutes"] = 48 * 60 + 10,
        ["7 days"] = 7 * 24 * 60,
    };

    /// <summary>The popup button as written in the app (the feature may use a straight apostrophe).</summary>
    private static string PopupButton(string label) =>
        DemographicsPage.Same(label, UpdateReminderPopup.LetsCheck) ? UpdateReminderPopup.LetsCheck
        : DemographicsPage.Same(label, UpdateReminderPopup.RemindLater) ? UpdateReminderPopup.RemindLater
        : throw new ArgumentException($"The update reminder popup has no button '{label}'");

    /// <summary>Logs the profile account in (reminder off, so no popup is in the way) and leaves the app on Home.</summary>
    private void ProfileAccountOnHome()
    {
        UseProfileAccount();
        _triggerUser = RewardsData.AppUserId(_account.Email);
        UserTriggers.TurnOff(_triggerUser);

        // Usual case (the previous scenario ended on Home with this account): one read instead of the generic checks.
        if (string.Equals(AccountFlows.LoggedInEmail, _account.Email, StringComparison.OrdinalIgnoreCase) && Popup.HomeState() is (true, var shown))
        {
            if (shown is not null)
            {
                StartAppAgain();
            }

            _rewardBefore = UserTriggers.LastReward(_triggerUser);
            return;
        }

        LeaveSections();
        if (Popup.Read() is not null)
        {
            // Shown before the reminder was switched off (e.g. left by an earlier run): it blocks the menu, a new start
            // shows Home without it.
            SoftRelaunchApp();
            _ = Popup.WaitForHomeOrPopup(25) || AccountFlows.ReturnToHomeAfterRelaunch();
        }

        AccountFlows.EnsureLoggedInAs(_account.Email, _account.Password);
        Require(AccountFlows.ReturnToHome(), () => "Home screen could not be reached");
        if (Popup.Read() is not null)
        {
            // Came with the login of an account whose reminder was on.
            StartAppAgain();
        }

        _rewardBefore = UserTriggers.LastReward(_triggerUser);
    }

    private void StartAppAgain()
    {
        _afterRefresh = false;
        SoftRelaunchApp();
        if (Popup.WaitForHomeOrPopup(25))
        {
            return;
        }

        Require(AccountFlows.ReturnToHomeAfterRelaunch(), () => "Home was not displayed after starting the app again (logged out?)");
    }

    [Given("^the profile account is on Home$")]
    public void GivenProfileAccountOnHome() => ProfileAccountOnHome();

    [Given($"^the profile account has the \"({Reminders})\" update reminder on, never dismissed$")]
    public void GivenReminderNeverDismissed(string reminder) => ReminderOn(reminder, 0, null);

    [Given($"^the profile account has the \"({Reminders})\" update reminder on, dismissed (\\d+) times?, (just now|last 7 days ago)$")]
    public void GivenReminderDismissed(string reminder, int count, string when) =>
        ReminderOn(reminder, count, when == "just now" ? 0 : DismissedAgo["7 days"]);

    private void ReminderOn(string reminder, int count, int? minutesAgo)
    {
        ProfileAccountOnHome();
        _triggerType = UserTriggers.Types[reminder];
        UserTriggers.Set(_triggerUser!, _triggerType, true, count, minutesAgo);
    }

    [When("^the app is started again$")]
    public void WhenAppStartedAgain() => StartAppAgain();

    // Whether the popup was last looked for after a refresh (it comes ~2 s after the drag, later than after an app start).
    private bool _afterRefresh;

    /// <summary>Pull-to-refresh of Home (~3 s instead of ~7.5 s for an app start).</summary>
    private void RefreshHome()
    {
        _afterRefresh = true;
        UpdateReminderPopup.Shown? shown = null;
        var home = false;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!home && watch.Elapsed.TotalSeconds < 10)
        {
            (home, shown) = Popup.HomeState();
        }
        Require(home, () => $"Home was not shown to refresh it (evidence {Home.SaveEvidence("reminder_refresh")})");
        if (shown is not null)
        {
            // iOS shows the popup again at once after leaving a section unsaved, and Home checks the reminder by itself when
            // it comes back after a save (run ut_ios7): it already covers Home.
            Console.WriteLine("Home refresh: the update reminder popup is already shown");
            return;
        }

        Popup.RefreshHome();
    }

    [When("^Home is refreshed$")]
    public void WhenHomeRefreshed() => RefreshHome();

    [When("^the reminder was last dismissed (47 hours 50 minutes|48 hours 10 minutes|7 days) ago and (the app is started again|the app comes back from the background|Home is refreshed)$")]
    public void WhenDismissedAgo(string ago, string how)
    {
        var state = UserTriggers.Read(_triggerUser!)!;
        UserTriggers.Set(_triggerUser!, _triggerType, true, state.Dismissed, DismissedAgo[ago]);
        if (how == "the app is started again")
        {
            StartAppAgain();
            return;
        }

        if (how == "Home is refreshed")
        {
            RefreshHome();
            return;
        }

        SendAppToBackground();
        ActivateApp();
        Require(Home.IsHomeHeaderVisible(10), () => $"Home was not displayed after coming back from the background (evidence {Home.SaveEvidence("resume")})");
    }

    [When("^the reminder is switched off and Home is refreshed$")]
    public void WhenSwitchedOff()
    {
        var state = UserTriggers.Read(_triggerUser!)!;
        UserTriggers.Set(_triggerUser!, _triggerType, false, state.Dismissed, DismissedAgo["7 days"]);
        RefreshHome();
    }

    [Then("^the update reminder popup should show \"(.+)\" with (\\d+) bonus tokens, \"(.+)\" and \"(.+)\"$")]
    public void ThenPopupShowsTwo(string title, int tokens, string first, string second) =>
        CheckPopup(title, tokens, PopupButton(first), PopupButton(second));

    [Then("^the update reminder popup should show \"(.+)\" with (\\d+) bonus tokens and only \"(.+)\"$")]
    public void ThenPopupShowsOnly(string title, int tokens, string only) => CheckPopup(title, tokens, PopupButton(only));

    private void CheckPopup(string title, int tokens, params string[] expected)
    {
        var shown = Popup.WaitShown(12);
        if (shown is null)
        {
            _checks.Fail($"The update reminder popup was not shown (evidence {Popup.SaveEvidence("reminder_missing")})");
            return;
        }

        ScenarioEvidence.AttachScreen($"Result: update reminder popup ({string.Join(" + ", shown.Buttons)})");
        _checks.Check(DemographicsPage.Same(shown.Title, title), () => $"Popup title is '{shown.Title}' instead of '{title}'");
        _checks.Check(DemographicsPage.Same(shown.Text, UpdateReminderPopup.Text(tokens)), () =>
            $"Popup text is '{shown.Text}' instead of '{UpdateReminderPopup.Text(tokens)}'");
        _checks.Check(shown.Buttons.Count == expected.Length && shown.Buttons.Zip(expected).All(p => DemographicsPage.Same(p.First, p.Second)), () =>
            $"Popup buttons are [{string.Join(", ", shown.Buttons)}] instead of [{string.Join(", ", expected)}]");
        _checks.Check(shown.HasPicture != false, "The popup shows no picture");
    }

    [Then("^the phone back button and a tap outside should not close the popup$")]
    public void ThenPopupIsModal()
    {
        if (Popup.TapPhoneBack())
        {
            _checks.Check(Popup.WaitShown(1) is not null, () => $"Phone back closed the update reminder popup (evidence {Popup.SaveEvidence("reminder_back")})");
        }

        Popup.TapOutside();
        _checks.Check(Popup.WaitShown(1) is not null, () => $"A tap outside closed the update reminder popup (evidence {Popup.SaveEvidence("reminder_outside")})");
    }

    [When("^user taps \"(.+)\" on the popup$")]
    public void WhenTapPopup(string label)
    {
        Require(Popup.WaitShown(12) is not null, () => $"The update reminder popup was not shown (evidence {Popup.SaveEvidence("reminder_missing")})");
        _checks.Check(Popup.Tap(PopupButton(label)), () => $"'{label}' did not close the update reminder popup (evidence {Popup.SaveEvidence("reminder_tap")})");
    }

    [Then("^Home should be shown without the popup$")]
    public void ThenHomeWithoutPopup()
    {
        Require(Home.IsHomeHeaderVisible(10), () => $"Home was not shown (evidence {Home.SaveEvidence("reminder_home")})");
        _checks.Check(Popup.Read() is null, () => $"The update reminder popup is still shown (evidence {Popup.SaveEvidence("reminder_still")})");
    }

    /// <summary>
    /// After leaving the section unsaved: Android shows Home without the popup (until the next start or refresh), iOS shows
    /// the popup again at once (discovery ui/i13, i30: platform behaviour, not a defect).
    /// </summary>
    [Then("^Home should be shown, with the popup again at once only on iOS$")]
    public void ThenHomeAfterLeaving()
    {
        if (IsAndroid)
        {
            ThenHomeWithoutPopup();
            return;
        }

        _checks.Check(Popup.WaitShown(8) is not null, () => $"iOS: the update reminder popup did not show again after leaving the section (evidence {Popup.SaveEvidence("reminder_ios_back")})");
    }

    [Then("^the update reminder popup should not be shown$")]
    public void ThenNoPopup() =>
        // The popup came 0.9-1.4 s after Home in discovery (ut 29/12/2026).
        _checks.Check(Popup.StaysAway(_afterRefresh ? 4 : 3), () => $"The update reminder popup was shown (evidence {Popup.SaveEvidence("reminder_unexpected")})");

    [Then("^the update reminder popup should be shown$")]
    public void ThenPopupShown() =>
        _checks.Check(Popup.WaitShown(12) is not null, () => $"The update reminder popup was not shown (evidence {Popup.SaveEvidence("reminder_missing")})");

    /// <summary>
    /// After coming back from the background: Android shows no popup (by design, user 29/12/2026); iOS 13.0.0 shows it
    /// (run ut_ios1, evidence reminder_unexpected_164724). On iOS it is then snoozed with Remind me later so the next check
    /// starts from Home.
    /// </summary>
    [Then("^the update reminder popup should be shown only on iOS$")]
    public void ThenPopupOnlyIos()
    {
        if (IsAndroid)
        {
            ThenNoPopup();
            return;
        }

        if (Popup.WaitShown(6) is null)
        {
            _checks.Fail($"iOS: the update reminder popup was not shown after coming back from the background (evidence {Popup.SaveEvidence("reminder_ios_resume")})");
            return;
        }

        _checks.Check(Popup.Tap(UpdateReminderPopup.RemindLater), () => $"Remind me later did not close the popup (evidence {Popup.SaveEvidence("reminder_tap")})");
    }

    [Then("^the update reminder should be on, dismissed (\\d+) times?, (just now|7 days ago)$")]
    public void ThenReminderOn(int count, string when)
    {
        var state = UserTriggers.Read(_triggerUser!);
        var seconds = when == "just now" ? 0 : DismissedAgo["7 days"] * 60;
        _checks.Check(state is { Enabled: true } s && s.Type == _triggerType && s.Dismissed == count &&
                      s.SecondsSinceDismissed is { } ago && Math.Abs(ago - seconds) <= 180, () =>
            $"Update reminder in the DB is {state} instead of on, type {_triggerType}, dismissed {count}x, {when}");
    }

    [Then("^the update reminder should be off$")]
    public void ThenReminderOff()
    {
        var state = UserTriggers.Read(_triggerUser!);
        _checks.Check(state is { Enabled: false, Dismissed: 0, SecondsSinceDismissed: null }, () =>
            $"Update reminder in the DB is {state} instead of off (not enabled, dismissed 0x, no dismiss time)");
    }

    [Then($"^({Sections}) should be shown$")]
    public void ThenSectionShown(string section)
    {
        var page = Section(section);
        _checks.Check(page.IsDisplayed(12) && page.WaitUntilLoaded(25), () => $"{section} was not shown (evidence {page.SaveEvidence("reminder_section")})");
    }

    [When($"^user leaves ({Sections}) with the top back arrow without saving$")]
    public void WhenLeaveSectionUnsaved(string section) => Section(section).TapTopBack();

    [When($"^user saves \"({Sections})\" from My Profile without changes$")]
    public void WhenSaveFromMyProfile(string section)
    {
        OpenSection(section);
        var page = Section(section);
        if (SaveWithSavedAnswers(page, section) is { Length: > 0 } failure)
        {
            _checks.Fail(failure);
            return;
        }

        _checks.Check(page.CompletedDialogButton() == "Continue", () =>
            $"'{section} completed' opened from My Profile shows '{page.CompletedDialogButton()}' instead of Continue");
        page.TapDialog("Continue");
    }

    [Then("^no bonus tokens should be paid$")]
    public void ThenNoReward()
    {
        var last = UserTriggers.LastReward(_triggerUser!);
        _checks.Check(last?.Id == _rewardBefore?.Id, () => $"A token transaction was made: {last}");
    }

    [Then("^(\\d+) bonus tokens \"(.+)\" should be paid$")]
    public void ThenRewardPaid(int tokens, string reason)
    {
        CheckReward(tokens, reason, "");
        _checks.AssertAll();
    }

    /// <summary>The newest transaction is a new "<paramref name="reason"/>" of <paramref name="tokens"/>; it becomes the new baseline.</summary>
    private int? CheckReward(int tokens, string reason, string context)
    {
        var last = UserTriggers.LastReward(_triggerUser!);
        var expectedBalance = (_rewardBefore?.NewBalance ?? 0) + tokens;
        _checks.Check(last is not null && last.Id != _rewardBefore?.Id && last.Reason == reason && last.Value == tokens && last.NewBalance == expectedBalance, () =>
            $"{context}Newest token transaction is {last?.ToString() ?? "none"} instead of a new '{reason}' +{tokens} (balance {expectedBalance}; before: {_rewardBefore})");
        if (last is not null)
        {
            _rewardBefore = last;
        }

        return last?.NewBalance;
    }

    [Then("^for each update reminder Let's check! should open its section and saving it should pay the bonus and end the reminder$")]
    public void ThenEachReminderPays(Table table)
    {
        foreach (var row in table.Rows)
        {
            var (reminder, section, reason) = (row["Reminder"], row["Section"], row["Reason"]);
            var context = $"{reminder} reminder: ";
            _triggerType = UserTriggers.Types[reminder];
            UserTriggers.Set(_triggerUser!, _triggerType, true, 1, DismissedAgo["7 days"]);
            RefreshHome();
            if (ReminderSavesSection(section, context) is { Length: > 0 } failure)
            {
                _checks.Fail(context + failure);
                UserTriggers.TurnOff(_triggerUser!);
                LeaveSections();
                continue;
            }

            var balance = CheckReward(20, reason, context);
            var state = UserTriggers.Read(_triggerUser!);
            _checks.Check(state is { Enabled: false, Dismissed: 0, SecondsSinceDismissed: null }, () => $"{context}the DB row is {state} after saving instead of off");
            if (row != table.Rows[^1] || balance is null)
            {
                continue;
            }

            // Every reward is checked in the DB; Home is read once, after the last save (its balance holds every reward).
            // It shows the old balance for a moment after Done (run ut_and5: 520 instead of 540 at the first read).
            int? shown = null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                shown = Home.TokenBalance(2);
            }
            while (shown != balance && watch.Elapsed.TotalSeconds < 8);

            Console.WriteLine($"{context}Home shows {shown} tokens {watch.Elapsed.TotalSeconds:0.0} s after Done (expected {balance})");
            _checks.Check(shown == balance, () => $"{context}Home shows {shown?.ToString() ?? "no"} tokens instead of {balance} 8 s after Done (evidence {Home.SaveEvidence("reminder_balance")})");
        }

        _checks.AssertAll();
    }

    /// <summary>Popup -> Let's check! -> the section -> saved answers -> completed dialog with Done -> Home; "" or the failure.</summary>
    private string ReminderSavesSection(string section, string context)
    {
        var shown = Popup.WaitShown(12);
        if (shown is null)
        {
            return $"the popup was not shown (evidence {Popup.SaveEvidence("reminder_missing")})";
        }

        _checks.Check(DemographicsPage.Same(shown.Text, UpdateReminderPopup.Text(20)), () => $"{context}popup text is '{shown.Text}'");
        if (!Popup.Tap(UpdateReminderPopup.LetsCheck))
        {
            return $"Let's check! did not close the popup (evidence {Popup.SaveEvidence("reminder_tap")})";
        }

        var page = Section(section);
        if (!page.IsDisplayed(12) || !page.WaitUntilLoaded(IsAndroid ? 25 : 10))
        {
            if (IsAndroid)
            {
                return $"Let's check! did not open {section} (evidence {page.SaveEvidence("reminder_section")})";
            }

            // iOS: Employment opened at once after the popup showed was a page without its question in runs ut_ios2-5;
            // by hand (and in 2 of 3 probes) it opens normally (user, 29/12/2026). Back shows the popup again: one retry.
            Console.WriteLine($"{context}{section} did not load (evidence {page.SaveEvidence("reminder_section_first")}): Back and Let's check! once more");
            page.TapTopBack();
            if (Popup.WaitShown(8) is null || !Popup.Tap(UpdateReminderPopup.LetsCheck) || !page.IsDisplayed(12) || !page.WaitUntilLoaded(25))
            {
                return $"Let's check! did not open {section} (twice; evidence {page.SaveEvidence("reminder_section")})";
            }
        }

        if (SaveWithSavedAnswers(page, section) is { Length: > 0 } failure)
        {
            return failure;
        }

        var button = page.CompletedDialogButton();
        ScenarioEvidence.AttachScreen($"Result: {section} completed from the update reminder");
        // Android: Done (to Home); iOS 13.0.0: Continue, also to Home (discovery ui/i07).
        var expected = IsAndroid ? "Done" : "Continue";
        _checks.Check(button == expected, () => $"{context}'{section} completed' shows '{button}' instead of {expected}");
        page.TapCompletedDialogButton(button.Length > 0 ? button : expected);
        // Home, or (once, Android BrowserStack run ut_abs4) the popup shown again at once over it after the save: noted and
        // snoozed so the next reminder starts from Home; the DB checks that follow show whether the save ended it.
        var reached = false;
        UpdateReminderPopup.Shown? again = null;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!reached && watch.Elapsed.TotalSeconds < 10)
        {
            (reached, again) = Popup.HomeState();
        }

        if (reached && again is not null)
        {
            Console.WriteLine($"{context}OBSERVED: the update reminder popup showed again right after saving {section} (evidence {Popup.SaveEvidence("reminder_again")})");
            Popup.Tap(UpdateReminderPopup.RemindLater);
        }

        return reached ? "" : $"{expected} of '{section} completed' did not lead to Home (evidence {Home.SaveEvidence("reminder_after_done")})";
    }

    /// <summary>
    /// The saved answers keep the primary button disabled only in Shopping details saved as "None of them" (it opens with
    /// nothing picked, by design): "None of them" is picked again (the same answer). True when the button is enabled.
    /// </summary>
    private static bool EnabledWithSavedAnswers(DemographicsPage page, ref string label)
    {
        // The saved answers load a moment after the page (Pets Next was disabled at the first read, run ut_and2; iOS Your
        // details showed an empty gender ~4 s after Let's check!, discovery ui/i11).
        var (shownLabel, enabled) = page.PrimaryState();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!enabled && watch.Elapsed.TotalSeconds < (IsAndroid ? 4 : 10))
        {
            (shownLabel, enabled) = page.PrimaryState();
        }

        if (!enabled && page is ShoppingDetailsPage shop && shop.Picked().Count == 0)
        {
            Console.WriteLine("Shopping details opened with nothing picked (saved as 'None of them'): picking 'None of them' again");
            shop.Toggle(ShoppingDetailsPage.NoneOfThem);
            (shownLabel, enabled) = page.PrimaryState();
        }

        label = shownLabel;
        return enabled;
    }

    private static bool IsSizeConfirmation(DemographicsPage page) =>
        page is HouseholdPage house && house.ConfirmHasYesAndNo();

    /// <summary>
    /// Saves an open section with its saved answers: Next until Done (Household: Yes on the size confirmation), then waits for
    /// "&lt;Section&gt; completed". Returns "" or the failure.
    /// </summary>
    private static string SaveWithSavedAnswers(DemographicsPage page, string section)
    {
        for (var i = 0; i < 12; i++)
        {
            if (IsSizeConfirmation(page))
            {
                ((HouseholdPage)page).ConfirmSize(true);
                continue;
            }

            var label = "";
            if (!EnabledWithSavedAnswers(page, ref label))
            {
                return $"{section}: '{label}' is not enabled with the saved answers on question {page.Counter()} (evidence {page.SaveEvidence("reminder_disabled")})";
            }

            page.Tap(label);
            if (label == "Done")
            {
                return page.IsCompletedDialogShown(DemographicsPage.SaveTimeout)
                    ? ""
                    : $"{section} was not saved: no '{section} completed' after Done (evidence {page.SaveEvidence("reminder_save")})";
            }
        }

        return $"{section}: no Done after 12 pages (evidence {page.SaveEvidence("reminder_walk")})";
    }

    /// <summary>
    /// ProfileUpdate: "Let's check!" opens Your details and Next leads through Household, Employment, Pets and Shopping
    /// details (no dialog in between) to "Profile completed" (iOS discovery ui/i23-i26; Android since 14.0.0 (1798563578)).
    /// Every page is saved with its saved answers; checks the sections in order, the dialog and its button to Home.
    /// </summary>
    [Then("^Let's check! should lead through all five My Profile sections to \"Profile completed\"$")]
    public void ThenProfileJourney()
    {
        var reader = PageFactory.YourDetails();
        var visited = new List<string>();
        var done = false;
        for (var i = 0; i < 30 && !done; i++)
        {
            // One read a page: the section shown (its title with Next / Done) or the final dialog.
            var texts = reader.Texts();
            if (texts.Contains("Profile completed"))
            {
                done = true;
                break;
            }

            // During a page change both titles can be in the tree (Android BrowserStack, run ut_abs6): the journey only goes
            // forward, so the furthest section up to the next one wins.
            var maxIndex = visited.Count == 0 ? 0 : Array.IndexOf(MyProfilePage.Sections, visited[^1]) + 1;
            var sectionShown = texts.Contains("Next") || texts.Contains("Done")
                ? MyProfilePage.Sections.Take(maxIndex + 1).LastOrDefault(texts.Contains)
                : null;

            // The Household size confirmation covers the page (it is then not read as a section screen, run ut_ios2).
            if (visited.LastOrDefault() == "Household" && IsSizeConfirmation(Section("Household")))
            {
                ((HouseholdPage)Section("Household")).ConfirmSize(true);
                continue;
            }

            if (sectionShown is null)
            {
                Thread.Sleep(300);
                continue;
            }

            if (visited.LastOrDefault() != sectionShown)
            {
                visited.Add(sectionShown);
            }

            var page = Section(sectionShown);
            var label = texts.Contains("Done") ? "Done" : "Next";
            if (!page.TapWhenEnabled(label, 4))
            {
                // The previous Next may still be saving (Pets -> Shopping details took ~5 s, runs ut_abs7 / ut_and13): when
                // another section came meanwhile, read it as a new page.
                var now = reader.Texts();
                if (now.Contains("Profile completed") ||
                    MyProfilePage.Sections.Take(Array.IndexOf(MyProfilePage.Sections, sectionShown) + 2).LastOrDefault(now.Contains) is { } moved && moved != sectionShown)
                {
                    continue;
                }

                label = "";
                if (!EnabledWithSavedAnswers(page, ref label))
                {
                    _checks.Fail($"Profile update journey: '{label}' is not enabled with the saved answers in {sectionShown} (evidence {page.SaveEvidence("reminder_journey")})");
                    _checks.AssertAll();
                }

                page.Tap(label);
            }

            if (label == "Done")
            {
                done = page.ShowsText("Profile completed", DemographicsPage.SaveTimeout);
            }
        }

        _checks.Check(visited.SequenceEqual(MyProfilePage.Sections), () =>
            $"The profile update journey went through [{string.Join(", ", visited)}] instead of [{string.Join(", ", MyProfilePage.Sections)}]");
        Require(done, () => $"'Profile completed' was not shown at the end of the journey (evidence {reader.SaveEvidence("reminder_journey_end")})");
        ScenarioEvidence.AttachScreen("Result: Profile completed after the update reminder journey");
        _checks.Check(reader.ShowsText(DemographicsPage.ThanksText), () => $"'Profile completed' does not say '{DemographicsPage.ThanksText}'");
        var button = reader.CompletedDialogButton();
        reader.TapCompletedDialogButton(button == "" ? "Continue" : button);
        _checks.Check(Home.IsHomeHeaderVisible(10), () => $"{button} of 'Profile completed' did not lead to Home (evidence {Home.SaveEvidence("reminder_journey_home")})");
    }

    /// <summary>Platform-only scenarios (@android / @ios) skip on the other platform; page reads without the idle wait.</summary>
    [BeforeScenario("user_trigger")]
    public void FastReadsOn(ScenarioContext scenario)
    {
        var tags = scenario.ScenarioInfo.CombinedTags;
        if (tags.Contains("android") != tags.Contains("ios") && tags.Contains("ios") == IsAndroid)
        {
            Assert.Ignore($"{(IsAndroid ? "iOS" : "Android")} only");
        }

        Popup.FastReads(true);
    }

    /// <summary>Switches the reminder off after every scenario and removes a popup still on screen.</summary>
    [AfterScenario("user_trigger", Order = 8000)]
    public void TurnReminderOff()
    {
        if (_triggerUser is null)
        {
            Popup.FastReads(false);
            return;
        }

        try
        {
            UserTriggers.TurnOff(_triggerUser);
            if (Popup.Read() is not null)
            {
                SoftRelaunchApp();
                _ = Popup.WaitForHomeOrPopup(25) || AccountFlows.ReturnToHomeAfterRelaunch();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Update reminder cleanup of {_triggerUser} failed: {ex.Message}");
        }

        Popup.FastReads(false);
    }
}
