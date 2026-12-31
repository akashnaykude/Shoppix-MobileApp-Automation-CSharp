using System.Diagnostics;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.ManageShoppix;
using Shoppix.MobileApp.Automation.Pages.Notifications;
using Shoppix.MobileApp.Automation.Pages.Surveys;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Surveys;

/// <summary>
/// Surveys steps (Features/Surveys/Surveys.feature). Each screen is checked from one page source read
/// (<see cref="SvSnapshot"/>); the survey data comes from Manage Shoppix (Tivian 5465) and is assigned in the background
/// while the app logs in / moves where it can. Checks are recorded (<see cref="SoftChecks"/>) and reported by the last step.
/// </summary>
[Binding]
[Scope(Tag = "surveys")]
public sealed class SurveysSteps
{
    private readonly SoftChecks _checks;

    private (string Email, string Password) _account;
    private Task<SurveyAssignment>? _assigning;
    private SurveyValues _values = new();
    private string _name = SurveyAssigner.InAppName;
    private (long? Tokens, int? Scratchcards) _homeBefore;
    private int _completedBefore;
    private bool _offline;
    private bool _stillTicked;

    public SurveysSteps(SoftChecks checks) => _checks = checks;

    private static SurveysPage S => PageFactory.Surveys();

    private static NotificationsPage N => PageFactory.Notifications();

    private static readonly string[] TabNames = { "Home", "History", "Receipt", "Online", "Surveys" };

    private static bool TabBar(SvSnapshot s) => TabNames.Count(s.Has) >= 4;

    private static string Evidence(string name) => S.SaveEvidence("sv_" + name);

    private void Check(bool passed, Func<string> failure) => _checks.Check(passed, failure);

    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    // ---------- Data ----------

    /// <summary>Starts a 5465 assignment for the surveys account in the background (about 15-20 s).</summary>
    private void StartAssign(int count, SurveyValues values)
    {
        _values = values;
        _name = values.Name ?? SurveyAssigner.InAppName;
        var email = _account.Email;
        _assigning = Task.Run(() => SurveyAssigner.AssignAsync(new[] { email }, count, values));
    }

    private void AwaitAssign()
    {
        if (_assigning is null)
        {
            return;
        }

        var assignment = RateLimit.KeepAliveWhile(_assigning);
        _assigning = null;
        Console.WriteLine($"Assigned {assignment.CountPerUser} survey(s) ({_values}) in {assignment.Elapsed.TotalSeconds:0} s");
    }

    // ---------- Navigation ----------

    private void UseAccount(bool relogin = false)
    {
        _account = SurveysAccounts.LoadOrRegister();
        if (relogin)
        {
            AccountFlows.LoginAs(_account.Email, _account.Password);
            return;
        }

        AccountFlows.EnsureLoggedInAs(_account.Email, _account.Password);
    }

    /// <summary>Home from wherever the Surveys flow is (dialogs answered, survey left, tabs used).</summary>
    private static SvSnapshot GoHome()
    {
        for (var i = 0; i < 6; i++)
        {
            var s = S.Read();
            switch (s.Screen)
            {
                case SvScreen.Home:
                    return s;
                case SvScreen.CompletedPopup:
                    S.TapText("Continue", s);
                    break;
                case SvScreen.AlreadyCompleted:
                    S.TapText("OK", s);
                    break;
                case SvScreen.LeaveDialog:
                    S.TapText("Leave", s);
                    break;
                case SvScreen.SubmitSheet:
                    S.PhoneBack();
                    break;
                case SvScreen.Unknown when CameraPermission(s):
                    AllowPermission(s);
                    break;
                default:
                    if (TabBar(s))
                    {
                        S.TapTab("Home", s);
                    }
                    else
                    {
                        S.BackArrowOrPhone(s);
                    }

                    break;
            }

            if (S.WaitFor(x => x.Screen == SvScreen.Home || x.Raw.Source != s.Raw.Source, 4) is { Screen: SvScreen.Home } home)
            {
                return home;
            }
        }

        Require(AccountFlows.ReturnToHome(), () => $"Home could not be reached (evidence {Evidence("no_home")})");
        return S.Read();
    }

    /// <summary>The Surveys list (the tutorial is closed when it shows).</summary>
    private static SvSnapshot OpenList()
    {
        var s = S.Read();
        if (s.Screen == SvScreen.List)
        {
            return s;
        }

        if (!TabBar(s))
        {
            s = GoHome();
        }

        S.TapTab("Surveys", s);
        var list = S.WaitFor(x => x.Screen is SvScreen.List or SvScreen.Tutorial, 10);
        Require(list is not null, () => $"The Surveys tab did not open (evidence {Evidence("no_list")})");
        if (list!.Screen == SvScreen.Tutorial)
        {
            S.BackArrowOrPhone(list);
            list = S.WaitFor(SvScreen.List, 8);
            Require(list is not null, () => $"Back from the Surveys tutorial did not show the list (evidence {Evidence("tutorial_back")})");
        }

        return list!;
    }

    /// <summary>Home, scrolled down once when its survey card is below the screen.</summary>
    private static (SvSnapshot Home, (string Title, string Text, Pages.Receipts.RcNode Begin)? Card) HomeWithCard()
    {
        var home = GoHome();
        var card = S.HomeSurveyCard(home);
        // Also when Begin reaches into the tab bar: with invisible elements (S23) its bounds go under the bar and the tap
        // opened the Receipt tab (camera permission, run sv_abs1).
        var bar = home.Nodes.FirstOrDefault(n => n.Id.EndsWith("id/bottomLayout", StringComparison.Ordinal))?.Y1 ?? int.MaxValue;
        if (card is null || card.Value.Begin.Y2 > bar - 8)
        {
            S.R.SwipeUp();
            // Wait until the list stops (same Begin position twice): a tap during the fling missed Begin (run sv_abs3).
            int? lastY = -1;
            home = S.WaitFor(x =>
            {
                var y = S.HomeSurveyCard(x)?.Begin.Y1;
                var still = y == lastY;
                lastY = y;
                return still;
            }, 4) ?? S.Read();
            card = S.HomeSurveyCard(home);
        }

        return (home, card);
    }

    private static SvSnapshot HomeTop()
    {
        var home = GoHome();
        if (S.HomeCounts(home).Tokens is null || S.HomeCounts(home).Scratchcards is null)
        {
            S.R.SwipeDown();
            // The scratchcard button shows a moment after the token counter (run sv_and4: read without it).
            home = S.WaitFor(x => S.HomeCounts(x) is { Tokens: not null, Scratchcards: not null }, 4) ?? S.Read();
        }

        return home;
    }

    /// <summary>The list with its cards loaded (a pull down when the tab shows them late).</summary>
    private static SvSnapshot ListWith(Func<SvSnapshot, bool> ready, double timeout = 6)
    {
        var list = OpenList();
        return ready(list) ? list : S.WaitFor(x => x.Screen == SvScreen.List && ready(x), timeout) ?? S.Read();
    }

    private static int Count(string? tab) =>
        tab is not null && System.Text.RegularExpressions.Regex.Match(tab, @"\((\d+)\)") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;

    // ---------- Sanity (Features/Sanity/Sanity.feature) ----------

    /// <summary>
    /// The sanity account's survey (assigned by the sanity flow with <paramref name="values"/>) on the list: pulled down once
    /// when it is not there yet; the Home counts before taking it are read.
    /// </summary>
    internal void UseSanitySurvey(string email, string password, SurveyValues values, int count)
    {
        _account = (email, password);
        _values = values;
        _name = values.Name ?? SurveyAssigner.InAppName;
        var wanted = $"Available ({count:00})";
        var list = ListWith(x => x.AvailableTab == wanted, 4);
        if (list.AvailableTab != wanted)
        {
            S.PullDown(list);
            list = S.WaitFor(x => x.AvailableTab == wanted, 10) ?? S.Read();
        }

        Require(list.AvailableTab == wanted, () => $"The Surveys list shows {list.AvailableTab}, expected {wanted}: {list}");
        Check(list.Cards.All(c => c.Tokens == $"{values.Tokens} tokens"), () => $"The survey card does not show \"{values.Tokens} tokens\": {list}");
        ScenarioEvidence.AttachScreen("1. The new survey on the Surveys list");
        _completedBefore = Count(list.CompletedTab);
        _homeBefore = S.HomeCounts(HomeTop());
        Console.WriteLine($"Before: {list.AvailableTab} / {list.CompletedTab}, Home {_homeBefore.Tokens} tokens, {_homeBefore.Scratchcards} scratchcards");
    }

    /// <summary>The Home tokens and scratchcards against the counts before the survey (recorded, not asserted).</summary>
    internal void CheckHomeCounts(int tokens, int cards)
    {
        // A Home without a scratchcard button (a new account after its welcome card) reads no count: 0.
        var expectedTokens = (_homeBefore.Tokens ?? 0) + tokens;
        var expectedCards = (_homeBefore.Scratchcards ?? 0) + cards;
        HomeTop();
        var home = S.WaitFor(x => x.Screen == SvScreen.Home && (S.HomeCounts(x).Tokens ?? 0) == expectedTokens && (S.HomeCounts(x).Scratchcards ?? 0) == expectedCards, 8) ?? S.Read();
        var now = S.HomeCounts(home);
        ScenarioEvidence.AttachScreen("After: Home balance after the survey");
        Check((now.Tokens ?? 0) == expectedTokens, () => $"Home shows {now.Tokens} tokens, expected {_homeBefore.Tokens ?? 0} + {tokens}");
        Check((now.Scratchcards ?? 0) == expectedCards, () => $"Home shows {now.Scratchcards} scratchcards, expected {_homeBefore.Scratchcards ?? 0} + {cards}");
    }

    // ---------- 1. Empty list and tutorial ----------

    [Given(@"the surveys account got 1 survey that is already over")]
    public void GivenSurveyAlreadyOver()
    {
        _account = SurveysAccounts.LoadOrRegister();
        StartAssign(1, new SurveyValues(DurationDays: 0, DurationHours: 0));
    }

    [Given(@"user logs in with the other account and then with the surveys account")]
    public void GivenLogsInAfterOtherAccount()
    {
        var other = SurveysAccounts.LoadOther();
        AccountFlows.LoginAs(other.Email, other.Password);
        UseAccount(relogin: true);
        AwaitAssign();
    }

    [When(@"user opens the Surveys tab")]
    public void WhenOpensSurveysTab()
    {
        var s = GoHome();
        S.TapTab("Surveys", s);
        Require(S.WaitFor(x => x.Screen is SvScreen.Tutorial or SvScreen.List, 10) is not null,
            () => $"The Surveys tab did not open (evidence {Evidence("tab")})");
    }

    [Then(@"the Surveys tutorial should show ""(.*)"", ""(.*)"", its text and the steps ""(.*)"", ""(.*)"" and ""(.*)"", without the bottom bar")]
    public void ThenTutorialShows(string heading, string subtitle, string step1, string step2, string step3)
    {
        // The tutorial slides in: wait until its back arrow is in place (S23 read it mid-animation, run sv_abs2).
        var s = S.WaitFor(x => x.Screen == SvScreen.Tutorial && S.BackArrow(x) is not null, 3) ?? S.Read();
        ScenarioEvidence.AttachScreen("1. Tutorial after the login");
        Check(s.Screen == SvScreen.Tutorial, () => $"The Surveys tab opened {s.Screen}, not the tutorial, after a login: {s}");
        foreach (var text in new[] { heading, subtitle, SurveysPage.TutorialText, step1, step2, step3 })
        {
            Check(s.Has(text), () => $"Tutorial: \"{text}\" is missing: {s}");
        }

        Check(!TabBar(s), () => $"The tutorial shows the bottom bar: {s}");
        Check(S.BackArrow(s) is not null, () => $"The tutorial has no back arrow: {s}");
    }

    [When(@"user goes back from the tutorial")]
    public void WhenBackFromTutorial()
    {
        S.BackArrowOrPhone(S.Read());
        Require(S.WaitFor(SvScreen.List, 8) is not null, () => $"Back from the tutorial did not show the list (evidence {Evidence("tutorial_back")})");
    }

    [Then(@"the Surveys list should show the title ""(.*)"", Info, ""(.*)"", ""(.*)"" and ""(.*)"", without the Available and Completed tabs")]
    public void ThenEmptyList(string title, string empty, string text, string button)
    {
        // The over survey must never show, also not after a pull down.
        var s = S.Read();
        S.PullDown(s);
        s = S.WaitFor(x => x.Screen == SvScreen.List && (x.Has(empty) || x.Cards.Count > 0), 8) ?? S.Read();
        ScenarioEvidence.AttachScreen("2. Empty list (the survey that is over is not listed)");
        var titleNode = s.Node(title);
        Check(titleNode is not null && titleNode.Y2 < 300, () => $"The list title \"{title}\" is missing: {s}");
        Check(s.Nodes.Any(n => n.Desc == "Info" || n.Label == "Info"), () => $"The list has no Info button: {s}");
        foreach (var t in new[] { empty, text, button })
        {
            Check(s.Has(t), () => $"Empty list: \"{t}\" is missing: {s}");
        }

        Check(s.Cards.Count == 0, () => $"The survey that is already over (Duration 0) is listed: {string.Join("; ", s.Cards)}");
        Check(s.AvailableTab is null && s.CompletedTab is null, () => $"The empty list shows the tabs {s.AvailableTab} / {s.CompletedTab}");
        Check(TabBar(s), () => $"The Surveys list has no bottom bar: {s}");
    }

    [Then(@"Home should show no survey card")]
    public void ThenNoHomeCard()
    {
        var (home, card) = HomeWithCard();
        if (card is not null)
        {
            // Home may refresh its cards a moment later (run sv_and6: the card of the survey just completed was still shown).
            var later = S.WaitFor(x => x.Screen == SvScreen.Home && S.HomeSurveyCard(x) is null, 5);
            if (later is null)
            {
                ScenarioEvidence.AttachScreen("Home still shows the survey card");
                var after = S.HomeSurveyCard(S.Read());
                if (after is { } c)
                {
                    S.Tap(c.Begin);
                    var opened = S.WaitFor(x => x.Screen is SvScreen.Survey or SvScreen.AlreadyCompleted or SvScreen.List, 8) ?? S.Read();
                    Console.WriteLine($"Begin on the stale Home card -> {opened}");
                    GoHome();
                }
            }

            card = later is null ? card : null;
            home = later ?? S.Read();
        }

        Check(card is null, () => $"Home shows a survey card without an Available survey: {card?.Title} / {card?.Text}");
        _homeBefore = S.HomeCounts(home.Screen == SvScreen.Home && S.HomeCounts(home).Tokens is not null ? home : HomeTop());
    }

    [When(@"user opens the Surveys tab again")]
    public void WhenOpensSurveysTabAgain()
    {
        var s = GoHome();
        S.TapTab("Surveys", s);
        S.WaitFor(x => x.Screen is SvScreen.Tutorial or SvScreen.List, 10);
    }

    [Then(@"the tutorial should not show again")]
    public void ThenNoTutorialAgain()
    {
        var s = S.Read();
        Check(s.Screen == SvScreen.List, () => $"The second Surveys visit shows {s.Screen}, not the list: {s}");
        if (s.Screen == SvScreen.Tutorial)
        {
            S.BackArrowOrPhone(s);
            S.WaitFor(SvScreen.List, 6);
        }
    }

    [Then(@"Info should open the tutorial and its back should return to the Surveys list")]
    public void ThenInfoOpensTutorial()
    {
        var s = OpenList();
        var info = s.Nodes.FirstOrDefault(n => n.Desc == "Info" || n.Label == "Info");
        Require(info is not null, () => $"The list has no Info button: {s}");
        S.Tap(info!);
        var tutorial = S.WaitFor(SvScreen.Tutorial, 6);
        Check(tutorial is not null, () => $"Info did not open the tutorial (evidence {Evidence("info")})");

        // The phone's back here (the tutorial's own back arrow was checked after the login).
        S.PhoneBack();
        Check(S.WaitFor(SvScreen.List, 6) is not null, () => $"The phone's back on the tutorial did not return to the list (evidence {Evidence("info_back")})");
    }

    [Then(@"the notification of the survey that is over should not open a survey")]
    public void ThenOverNotificationOpensNoSurvey()
    {
        GoHome();
        var list = N.Open();
        Require(list is not null, () => $"Notifications did not open (evidence {Evidence("bell")})");
        var found = N.Bring(i => i.Heading.StartsWith("Earn 10 tokens", StringComparison.Ordinal) && i.Button == "Start now", button: true, list);
        Check(found is not null, () => $"The notification \"Earn 10 tokens! ✨\" of the survey that is over is not listed (evidence {Evidence("bell_over")})");
        if (found is not { } f)
        {
            return;
        }

        N.Tap(f.Item.ButtonNode!);
        var after = S.WaitFor(x => x.Screen is SvScreen.List or SvScreen.AlreadyCompleted or SvScreen.Survey, 10) ?? S.Read();
        
        Check(after.Screen != SvScreen.Survey, () => $"Start now of a survey that is already over opened a survey: {after}");
        Check(after.Screen is SvScreen.List or SvScreen.AlreadyCompleted,
            () => $"Start now of a survey that is already over shows {after.Screen}: {after}");
        Console.WriteLine($"Start now of the survey that is over -> {after.Screen}");
        if (after.Screen == SvScreen.AlreadyCompleted)
        {
            S.TapText("OK", after);
        }
    }

    [Then(@"""Submit receipt now"" should open ""(.*)"" with ""(.*)"", ""(.*)"" and ""(.*)"", and a tap outside should close it")]
    public void ThenSubmitSheet(string title, string o1, string o2, string o3)
    {
        var sheet = OpenSheet();
        if (sheet is null)
        {
            return;
        }

        foreach (var t in new[] { title, o1, o2, o3 })
        {
            Check(sheet.Has(t), () => $"Submit a receipt: \"{t}\" is missing: {sheet}");
        }

        S.TapOutside(300);
        Check(S.WaitFor(SvScreen.List, 5) is not null, () => $"A tap outside did not close \"{title}\" (evidence {Evidence("sheet_outside")})");
    }

    private SvSnapshot? OpenSheet()
    {
        var list = OpenList();
        var button = list.Node(SurveysPage.SubmitNow);
        Check(button is not null, () => $"\"{SurveysPage.SubmitNow}\" is missing: {list}");
        if (button is null)
        {
            return null;
        }

        S.Tap(button);
        // The sheet slides up: wait until every option shows and stands still (S23 drops taps during the animation, sv_abs1).
        int? lastY = null;
        var sheet = S.WaitFor(x =>
        {
            if (x.Screen != SvScreen.SubmitSheet || !SurveysPage.SheetOptions.All(x.Has))
            {
                lastY = null;
                return false;
            }

            var y = x.Node(SurveysPage.SheetOptions[0])?.Y1;
            var still = y == lastY;
            lastY = y;
            return still;
        }, 6);
        Check(sheet is not null, () => $"\"{SurveysPage.SubmitNow}\" did not open \"{SurveysPage.SheetTitle}\" (evidence {Evidence("sheet")})");
        return sheet;
    }

    [Then(@"each option of ""Submit a receipt"" should open its screen")]
    public void ThenEachOption(Table table)
    {
        foreach (var row in table.Rows)
        {
            var option = row["Option"];
            var expected = row["Opens"] == "Online" ? SvScreen.Online : SvScreen.Camera;
            var sheet = OpenSheet();
            if (sheet is null || !S.TapText(option, sheet))
            {
                Check(false, () => $"\"{option}\" could not be tapped");
                continue;
            }

            var opened = S.WaitFor(x => x.Screen == expected || CameraPermission(x), 8);
            if (opened is not null && CameraPermission(opened))
            {
                AllowPermission(opened);
                opened = S.WaitFor(x => x.Screen == expected, 6);
            }

            Check(opened is not null, () => $"\"{option}\" did not open {row["Opens"]}: {S.Read()}");
            if (expected == SvScreen.Online)
            {
                Check(opened?.Has("Online") == true, () => $"\"{option}\" opened Online without its title: {opened}");
            }
        }
    }

    private static bool CameraPermission(SvSnapshot s) =>
        s.Texts.Any(t => t.Contains("to take pictures and record", StringComparison.OrdinalIgnoreCase));

    /// <summary>The Android camera permission dialog (buttons "While using the app" / "ALLOW", by Android version).</summary>
    private static void AllowPermission(SvSnapshot s) =>
        _ = new[] { "While using the app", "WHILE USING THE APP", "Only this time", "Allow", "ALLOW" }.Any(b => S.TapText(b, s));

    [Then(@"back from the Surveys list should go to Home")]
    public void ThenBackFromListGoesHome()
    {
        var list = OpenList();
        S.BackArrowOrPhone(list);
        var home = S.WaitFor(SvScreen.Home, 6);
        Check(home is not null, () => $"Back from the Surveys list did not go to Home: {S.Read()}");
        _checks.AssertAll();
    }

    // ---------- 2. New surveys ----------

    [Given(@"user is on the Surveys list of the surveys account")]
    public void GivenOnSurveysList()
    {
        UseAccount();
        OpenList();
    }

    [When(@"(\d+) surveys named ""(.*)"" of (\d+) tokens, (\d+) minutes? and (\d+) days are sent to the account")]
    public void WhenSurveysSent(int count, string name, int tokens, int minutes, int days)
    {
        StartAssign(count, new SurveyValues(tokens, minutes, days, 0, name));
        AwaitAssign();
    }

    [When(@"user opens Home and comes back to the Surveys tab")]
    public void WhenHomeAndBack()
    {
        var home = GoHome();
        S.TapTab("Surveys", home);
        S.WaitFor(x => x.Screen is SvScreen.List or SvScreen.Tutorial, 8);
    }

    [Then(@"the list should show ""(.*)"" and ""(.*)"" without a pull down")]
    public void ThenListWithoutPull(string available, string completed)
    {
        var s = S.WaitFor(x => x.Screen == SvScreen.List && x.AvailableTab == available, 6) ?? S.Read();
        ScenarioEvidence.AttachScreen("1. Surveys list right after the new surveys (no pull down)");
        Check(s.AvailableTab == available && s.CompletedTab == completed,
            () => $"The open app shows {s.AvailableTab ?? "no tabs"} / {s.CompletedTab}, expected {available} / {completed} without a pull down (SV-03)");
        if (s.AvailableTab != available)
        {
            S.PullDown(s);
            S.WaitFor(x => x.AvailableTab == available, 8);
        }
    }

    [Then(@"each card should show the whole name, ""(.*)"" on a light blue chip with navy text, ""(.*)"" and ""(.*)""")]
    public void ThenCardsShowValues(string days, string tokens, string minutes)
    {
        var s = S.Read();
        Check(s.Cards.Count >= 1, () => $"No survey card: {s}");
        foreach (var card in s.Cards)
        {
            Check(card.Name == SurveysPage.Norm(_name), () => $"Card name \"{card.Name}\", expected the whole \"{_name}\"");
            Check(card.DaysLeft == days, () => $"Card chip \"{card.DaysLeft}\", expected \"{days}\"");
            Check(card.Tokens == tokens, () => $"Card tokens \"{card.Tokens}\", expected \"{tokens}\"");
            Check(card.Minutes == minutes, () => $"Card time \"{card.Minutes}\", expected \"{minutes}\"");
        }

        if (s.Cards.FirstOrDefault()?.Chip is { } chip)
        {
            var (bg, text) = S.ChipColours(chip);
            Check(SurveysPage.IsLightBlue(bg) && SurveysPage.IsNavy(text),
                () => $"\"{days}\" chip is {bg} with text {text}, expected light blue with navy text (SV-10)");
        }
    }

    [Then(@"Home should show one survey card with the name, ""(.*)"" and ""(.*)""")]
    public void ThenHomeCard(string text, string begin)
    {
        var (_, card) = HomeWithCard();
        ScenarioEvidence.AttachScreen("2. Home survey card");
        Check(card is not null, () => $"Home shows no survey card (evidence {Evidence("home_card")})");
        if (card is { } c)
        {
            Check(c.Title == SurveysPage.Norm(_name), () => $"Home card title \"{c.Title}\", expected \"{_name}\"");
            Check(c.Text == SurveysPage.Norm(text), () => $"Home card text \"{c.Text}\", expected \"{text}\"");
            Check(SurveysPage.Norm(c.Begin.Label) == begin, () => $"Home card button \"{c.Begin.Label}\", expected \"{begin}\"");
        }

        var all = S.Read().Nodes.Count(n => n.Id.Contains("home_item_info_button", StringComparison.Ordinal) && SurveysPage.Norm(n.Text) == begin);
        Check(all <= 1, () => $"Home shows {all} survey cards, expected one");
    }

    [Then(@"Notifications should list ""([^""]*)"" with ""([^""]*)""$")]
    public void ThenNotificationListedNoButton(string heading, string message) => ThenNotificationListed(heading, message, "-");

    [Then(@"Notifications should list ""(.*)"" with ""(.*)"" and ""(.*)""")]
    public void ThenNotificationListed(string heading, string message, string button)
    {
        GoHome();
        var list = N.Open();
        Require(list is not null, () => $"Notifications did not open (evidence {Evidence("bell")})");
        var item = list!.Item(heading) ?? N.Bring(i => i.Heading == SurveysPage.Norm(heading), button: false, list)?.Item;
        
        Check(item is not null, () => $"Notifications does not list \"{heading}\": {string.Join(" | ", list.Items.Select(i => i.Heading).Take(6))}");
        if (item is not null)
        {
            Check(item.Message == SurveysPage.Norm(message), () => $"\"{heading}\" says \"{item.Message}\", expected \"{message}\"");
            if (button.Length > 0 && button != "-")
            {
                Check(item.Button == button, () => $"\"{heading}\" has the button \"{item.Button}\", expected \"{button}\"");
            }
        }

        GoHome();
        if (heading.StartsWith("Earn", StringComparison.Ordinal))
        {
            _checks.AssertAll();
        }
    }

    // ---------- 3. Take a survey ----------

    [Given(@"the surveys account has (\d+) Available surveys? of (\d+) tokens and user is on Home")]
    public void GivenAvailableSurveys(int count, int tokens)
    {
        UseAccount();
        var wanted = $"Available ({count:00})";
        var list = ListWith(x => x.AvailableTab == wanted, 3);
        if (list.AvailableTab != wanted || list.Cards.Any(c => c.Tokens != $"{tokens} tokens"))
        {
            // Run alone (or the chain broke): make the data.
            StartAssign(count, new SurveyValues(tokens, 1, 4, 0, "Automation survey with a very long in-app name to check the wrapping on cards"));
            AwaitAssign();
            // A pull down on the empty list did not reload it (run sv_abs2); a tab switch does (SV-03 fix).
            S.TapTab("Surveys", GoHome());
            list = S.WaitFor(x => x.AvailableTab == wanted, 10) ?? S.Read();
            if (list.AvailableTab != wanted && list.Screen == SvScreen.List)
            {
                S.PullDown(list);
                list = S.WaitFor(x => x.AvailableTab == wanted, 8) ?? S.Read();
            }
        }

        Require(list.AvailableTab == wanted, () => $"The account shows {list.AvailableTab}, expected {wanted}: {list}");
        _values = _values with { Tokens = tokens };
        _name = list.Cards.FirstOrDefault()?.Name ?? _name;
        _completedBefore = Count(list.CompletedTab);
        _homeBefore = S.HomeCounts(HomeTop());
        Console.WriteLine($"Before: {list.AvailableTab} / {list.CompletedTab}, Home {_homeBefore.Tokens} tokens, {_homeBefore.Scratchcards} scratchcards");
    }

    [When(@"user taps ""Begin"" on the Home survey card")]
    public void WhenTapsBegin()
    {
        var (_, card) = HomeWithCard();
        Require(card is not null, () => $"Home shows no survey card (evidence {Evidence("no_home_card")})");
        S.Tap(card!.Value.Begin);
        if (S.WaitFor(SvScreen.Survey, 5) is null && S.Read() is { Screen: SvScreen.Home } home &&
            S.HomeSurveyCard(home) is { } again)
        {
            Console.WriteLine("Begin: still on Home after 5 s, tapping once more");
            S.Tap(again.Begin);
        }

        Require(S.WaitFor(SvScreen.Survey, 6) is not null, () => $"Begin did not open the survey (evidence {Evidence("begin")})");
    }

    [Then(@"the survey should open with its whole name as the title and its question, without the bottom bar")]
    public void ThenSurveyOpens()
    {
        var s = S.WaitQuestion() ?? S.Read();
        
        Check(s.Screen == SvScreen.Survey, () => $"The survey did not open: {s}");
        Check(s.Has(_name), () => $"The survey title is not the whole name \"{_name}\": {s}");
        Check(S.SurveyControls(s).Answer is not null && s.Has(SurveysPage.Question), () => $"The survey question \"{SurveysPage.Question}\" did not show: {s}");
        Check(!TabBar(s), () => $"The survey shows the bottom bar: {s}");
    }

    [Then(@"the app's back and the phone's back should ask ""(.*)"" ""(.*)"" with ""(.*)"" and ""(.*)"", and Cancel or a tap outside should keep the survey")]
    public void ThenLeaveDialog(string title, string text, string leave, string cancel)
    {
        // App back -> Cancel; phone back -> tap outside. One dialog each time (two stacked dialogs were an old defect).
        for (var round = 0; round < 2; round++)
        {
            var s = S.Read();
            if (round == 0)
            {
                S.BackArrowOrPhone(s);
            }
            else
            {
                S.PhoneBack();
            }

            var dialog = S.WaitFor(SvScreen.LeaveDialog, 5);
            var how = round == 0 ? "The app's back" : "The phone's back";
            Check(dialog is not null, () => $"{how} on the survey did not ask \"{title}\": {S.Read()}");
            if (dialog is null)
            {
                continue;
            }

            foreach (var t in new[] { title, text, leave, cancel })
            {
                Check(dialog.Has(t), () => $"Leave dialog: \"{t}\" is missing: {dialog}");
            }

            if (round == 0)
            {
                S.TapText(cancel, dialog);
            }
            else
            {
                S.TapOutside(250);
            }

            var after = S.WaitFor(x => x.Screen != SvScreen.LeaveDialog, 4) ?? S.Read();
            Check(after.Screen == SvScreen.Survey, () => $"{(round == 0 ? cancel : "A tap outside")} did not keep the survey: {after}");
        }
    }

    [Then(@"CONTINUE without an answer should ask to answer the question")]
    public void ThenAnswerRequired()
    {
        Require(S.Answer(tick: false), () => $"CONTINUE could not be tapped (evidence {Evidence("continue")})");
        var s = S.WaitFor(x => x.Has(SurveysPage.AnswerNote) || x.Screen == SvScreen.CompletedPopup, 10) ?? S.Read();
        Check(s.Has(SurveysPage.AnswerNote) && s.Screen != SvScreen.CompletedPopup,
            () => $"CONTINUE without an answer did not ask for it: {s}");
    }

    [When(@"user answers the survey and taps CONTINUE")]
    public void WhenAnswers()
    {
        Require(S.Answer(), () => $"The survey could not be answered (evidence {Evidence("answer")})");
    }

    [Then(@"""Survey completed!"" should say ""(.*)"" with the whole ""Scratch now"" and ""Continue"" \(stacked or side by side by the screen size\)")]
    public void ThenPopup(string message)
    {
        var s = S.WaitFor(SvScreen.CompletedPopup, 20);
        Require(s is not null, () => $"\"{SurveysPage.DoneTitle}\" did not show (evidence {Evidence("no_popup")})");
        ScenarioEvidence.AttachScreen("3. Survey completed!");
        Check(s!.Has(message), () => $"The popup says \"{s.Texts.FirstOrDefault(t => t.StartsWith("Great job", StringComparison.Ordinal))}\", expected \"{message}\"");
        CheckPopupButtons(s);
    }

    private void CheckPopupButtons(SvSnapshot s)
    {
        var scratch = s.Node(SurveysPage.ScratchNow);
        var cont = s.Node("Continue");
        Check(scratch is not null && cont is not null, () => $"The popup misses \"Scratch now\" or \"Continue\": {s}");
        if (scratch is null || cont is null)
        {
            return;
        }

        // Whole label: one line like Continue, inside its button (the old build cut "now" at the button's bottom).
        var box = s.Nodes.Where(n => n.Clickable && n.X1 <= scratch.CenterX && n.X2 >= scratch.CenterX && n.Y1 <= scratch.CenterY && n.Y2 >= scratch.CenterY)
            .OrderBy(n => n.Width * n.Height).FirstOrDefault();
        Check(scratch.Height <= cont.Height * 1.3 && (box is null || (scratch.Y1 > box.Y1 && scratch.Y2 < box.Y2)),
            () => $"\"Scratch now\" is cut: text {scratch.Y1}-{scratch.Y2} (height {scratch.Height}) in button {box?.Y1}-{box?.Y2}, Continue text height {cont.Height}");
    }

    [Then(@"the phone's back and a tap outside should keep the popup")]
    public void ThenPopupModal()
    {
        S.PhoneBack();
        var s = S.WaitFor(SvScreen.CompletedPopup, 2);
        Check(s is not null, () => $"The phone's back closed the popup: {S.Read()}");
        S.TapOutside(250);
        Thread.Sleep(400);
        var after = S.Read();
        Check(after.Screen == SvScreen.CompletedPopup, () => $"A tap outside closed the popup: {after}");
    }

    [When(@"user taps ""Continue"" on the popup")]
    public void WhenTapsContinue()
    {
        var s = S.Read();
        Require(s.Screen == SvScreen.CompletedPopup && s.Node("Continue") is not null, () => $"The popup is not shown: {s}");
        var sw = Stopwatch.StartNew();
        S.Tap(s.Node("Continue")!);

        // Reads without the idle wait (~0.2 s each) catch the popup still lying over the Surveys list (old build: ~0.7 s).
        while (sw.Elapsed.TotalSeconds < 5)
        {
            var now = S.Read();
            var popup = now.Has(SurveysPage.DoneTitle);
            if (popup && (now.AvailableTab is not null || now.Has(SurveysPage.EmptyTitle)))
            {
                _popupOverList = true;
            }

            if (popup)
            {
                _popupGone = sw.Elapsed.TotalSeconds;
            }
            else if (now.Screen == SvScreen.List)
            {
                break;
            }
        }

        _listAfter = sw.Elapsed.TotalSeconds;
        Console.WriteLine($"Continue: popup last seen {_popupGone:0.00} s, over the list: {_popupOverList}, list after {_listAfter:0.00} s");
    }

    private bool _popupOverList;
    private double _popupGone;
    private double _listAfter;

    [Then(@"the popup should close at once and the Surveys list should show ""(.*)"" and ""(.*)""")]
    public void ThenPopupClosed(string available, string completed)
    {
        Check(!_popupOverList, () => "After Continue the popup stayed on top of the Surveys list (SV-12)");
        Check(_popupGone < 1.0, () => $"The popup was still shown {_popupGone:0.00} s after Continue (SV-12)");
        Check(_listAfter < 4, () => $"The Surveys list showed {_listAfter:0.0} s after Continue");
        var s = S.WaitFor(x => x.AvailableTab == available, 4) ?? S.Read();
        
        Check(s.Screen == SvScreen.List && s.AvailableTab == available && s.CompletedTab == completed,
            () => $"After Continue: {s.Screen} {s.AvailableTab} / {s.CompletedTab}, expected the list with {available} / {completed}");
    }

    [Then(@"the Completed tab should show the survey with ""(.*)"", ""(.*)"" and ""(.*)""")]
    public void ThenCompletedTab(string earned, string card, string note)
    {
        var s = S.Read();
        var tab = s.Node(s.CompletedTab ?? "Completed");
        Require(tab is not null, () => $"The Completed tab is missing: {s}");
        S.Tap(tab!);
        var done = S.WaitFor(x => x.Done.Count > 0, 6) ?? S.Read();
        ScenarioEvidence.AttachScreen("5. Completed tab");
        var item = done.Done.FirstOrDefault();
        Check(item is not null, () => $"The Completed tab shows no survey: {done}");
        if (item is not null)
        {
            Check(item.Name == SurveysPage.Norm(_name), () => $"Completed card name \"{item.Name}\", expected \"{_name}\"");
            Check(item.Earned == earned, () => $"Completed card says \"{item.Earned}\", expected \"{earned}\"");
            Check(item.Scratchcard == card, () => $"Completed card says \"{item.Scratchcard}\", expected \"{card}\"");
        }

        Check(done.Has(note), () => $"The Completed tab misses \"{note}\": {done}");
    }

    [Then(@"the completed survey should open Scratchcards and back should return to the Surveys list")]
    public void ThenCompletedOpensScratchcards()
    {
        var s = S.Read();
        var item = s.Done.FirstOrDefault();
        Require(item is not null, () => $"No completed survey to open: {s}");
        S.Tap(item!.Card);
        var cards = S.WaitFor(SvScreen.Scratchcards, 8);
        Check(cards is not null, () => $"The completed survey did not open Scratchcards: {S.Read()}");
        if (cards is not null)
        {
            S.BackArrowOrPhone(cards);
            Check(S.WaitFor(SvScreen.List, 6) is not null, () => $"Back from Scratchcards did not return to the Surveys list: {S.Read()}");
        }
    }

    [Then(@"Home should show (\d+) more tokens and (\d+) more scratchcards?")]
    public void ThenHomeCounts(int tokens, int cards)
    {
        var expectedTokens = _homeBefore.Tokens + tokens;
        var expectedCards = _homeBefore.Scratchcards + cards;
        HomeTop();
        var home = S.WaitFor(x => x.Screen == SvScreen.Home && S.HomeCounts(x).Tokens == expectedTokens && S.HomeCounts(x).Scratchcards == expectedCards, 8) ?? S.Read();
        var now = S.HomeCounts(home);
        ScenarioEvidence.AttachScreen("6. Home balance after the survey");
        Check(expectedTokens is not null && now.Tokens == expectedTokens, () => $"Home shows {now.Tokens} tokens, expected {_homeBefore.Tokens} + {tokens}");
        Check(expectedCards is not null && now.Scratchcards == expectedCards, () => $"Home shows {now.Scratchcards} scratchcards, expected {_homeBefore.Scratchcards} + {cards}");
        _checks.AssertAll();
    }

    // ---------- 4. From a notification ----------

    /// <summary>
    /// Each survey has its own notification (run sv_and2: the newest "Earn N tokens" belonged to the survey completed in
    /// scenario 3 and said "This survey is already completed"): tries them newest first until one opens a survey.
    /// </summary>
    [When(@"user taps ""Start now"" on the survey notification")]
    public void WhenStartNow()
    {
        GoHome();
        var list = N.Open();
        Require(list is not null, () => $"Notifications did not open (evidence {Evidence("bell")})");
        var heading = $"Earn {_values.Tokens} tokens";
        var tried = new HashSet<int>();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var found = N.Bring(i => i.Heading.StartsWith(heading, StringComparison.Ordinal) && i.Button == "Start now" &&
                                     !tried.Contains(i.Body.Y1), button: true, list);
            if (found is not { } f)
            {
                break;
            }

            tried.Add(f.Item.Body.Y1);
            N.Tap(f.Item.ButtonNode!);
            var after = S.WaitFor(x => x.Screen is SvScreen.Survey or SvScreen.AlreadyCompleted, 10);
            if (after?.Screen == SvScreen.Survey)
            {
                return;
            }

            if (after?.Screen == SvScreen.AlreadyCompleted)
            {
                // The notification of a survey completed earlier: OK, then the next one.
                S.TapText("OK", after);
                list = N.WaitFor(x => x.IsList, 5);
                continue;
            }

            break;
        }

        Assert.Fail($"No \"{heading}! ✨\" notification opened an Available survey: {S.Read()}");
    }

    [Then(@"the survey should open with its question")]
    public void ThenSurveyQuestion()
    {
        var s = S.WaitQuestion() ?? S.Read();
        Check(S.SurveyControls(s).Answer is not null, () => $"The survey question did not show: {s}");
    }

    [When(@"user ticks an answer and the app goes to the background and comes back")]
    public void WhenTickAndBackground()
    {
        Require(S.Answer(submit: false), () => $"The answer could not be ticked (evidence {Evidence("tick")})");
        StepHelpers.SendAppToBackground();
        StepHelpers.ResumeAppFromRecents();
    }

    [Then(@"the answer should still be ticked")]
    public void ThenStillTicked()
    {
        var s = S.WaitQuestion(8) ?? S.Read();
        ScenarioEvidence.AttachScreen("1. Survey after the background");
        Check(s.Screen == SvScreen.Survey, () => $"After the background the app shows {s.Screen}: {s}");
        _stillTicked = S.IsTicked(s);
        Check(_stillTicked, () => $"The ticked answer was lost after the background: {s}");
    }

    [When(@"user taps CONTINUE and then ""Scratch now"" on the popup")]
    public void WhenContinueAndScratch()
    {
        Require(S.Answer(tick: !_stillTicked), () => $"CONTINUE could not be tapped (evidence {Evidence("continue2")})");
        var popup = S.WaitFor(SvScreen.CompletedPopup, 20);
        Require(popup is not null, () => $"\"{SurveysPage.DoneTitle}\" did not show (evidence {Evidence("no_popup2")})");
        CheckPopupButtons(popup!);
        S.TapText(SurveysPage.ScratchNow, popup!);
    }

    [Then(@"Scratchcards should open with a new scratchcard and back should return to the Surveys list")]
    public void ThenScratchcardsFromPopup()
    {
        // The title shows before the cards load (run sv_and6: 0 cards read): wait for the cards' "Scratch now".
        var cards = S.WaitFor(x => x.Screen == SvScreen.Scratchcards && x.Texts.Contains(SurveysPage.ScratchNow), 8);
        
        Check(cards is not null, () => $"Scratch now did not open Scratchcards: {S.Read()}");
        if (cards is null)
        {
            return;
        }

        var count = cards.Texts.Count(t => t == SurveysPage.ScratchNow);
        Check(_homeBefore.Scratchcards is null || count >= Math.Min(_homeBefore.Scratchcards.Value + 1, 4),
            () => $"Scratchcards shows {count} cards to scratch, Home had {_homeBefore.Scratchcards} before the survey");
        S.BackArrowOrPhone(cards);
        Check(S.WaitFor(SvScreen.List, 6) is not null, () => $"Back from Scratchcards did not return to the Surveys list: {S.Read()}");
    }

    [Then(@"the Surveys list should show ""(.*)"", ""(.*)"" and ""(.*)""")]
    public void ThenListEndsEmpty(string available, string completed, string empty)
    {
        var expected = $"Completed ({_completedBefore + 1:00})";
        var s = S.WaitFor(x => x.Screen == SvScreen.List && x.AvailableTab == available, 6) ?? S.Read();
        Check(s.AvailableTab == available, () => $"The list shows {s.AvailableTab}, expected {available}");
        Check(s.CompletedTab == expected, () => $"The list shows {s.CompletedTab}, expected {expected} ({completed} in the full run)");
        Check(s.Has(empty), () => $"The empty Available tab misses \"{empty}\": {s}");
    }

    [Then(@"""Start now"" on the survey notification should say ""(.*)"" and OK should close it")]
    public void ThenAlreadyCompleted(string text)
    {
        GoHome();
        var list = N.Open();
        Require(list is not null, () => $"Notifications did not open (evidence {Evidence("bell2")})");
        var heading = $"Earn {_values.Tokens} tokens";
        var found = N.Bring(i => i.Heading.StartsWith(heading, StringComparison.Ordinal) && i.Button == "Start now", button: true, list);
        Check(found is not null, () => $"No \"{heading}! ✨\" notification with Start now");
        if (found is { } f)
        {
            N.Tap(f.Item.ButtonNode!);
            var popup = S.WaitFor(x => x.Screen is SvScreen.AlreadyCompleted or SvScreen.Survey or SvScreen.List, 10) ?? S.Read();
            ScenarioEvidence.AttachScreen("3. Start now of a completed survey");
            Check(popup.Screen == SvScreen.AlreadyCompleted && popup.Has(text), () => $"Start now of a completed survey shows {popup}, expected \"{text}\"");
            if (popup.Screen == SvScreen.AlreadyCompleted)
            {
                S.TapText("OK", popup);
                var after = S.WaitFor(x => x.Screen != SvScreen.AlreadyCompleted, 4) ?? S.Read();
                Check(after.Screen != SvScreen.AlreadyCompleted, () => "OK did not close \"This survey is already completed\"");
            }
        }

        GoHome();
        _checks.AssertAll();
    }

    // ---------- 5. Network and default survey ----------

    [When(@"1 default survey of 10 tokens, 1 minute and 1 day is sent to the account")]
    public void WhenDefaultSurvey()
    {
        StartAssign(1, new SurveyValues());
        AwaitAssign();
    }

    [When(@"user pulls the Surveys list down")]
    public void WhenPullDown()
    {
        var s = OpenList();
        S.PullDown(s);
        if (_offline)
        {
            return;
        }

        // The new copy replaces the old surveys: wait for cards with the new values (a second pull when the first was early).
        var tokens = $"{_values.Tokens} tokens";
        bool Fresh(SvSnapshot x) => x.Cards.Count > 0 && x.Cards.All(c => c.Tokens == tokens);
        if (S.WaitFor(Fresh, 6) is null)
        {
            S.PullDown(S.Read());
            S.WaitFor(Fresh, 8);
        }
    }

    [Then(@"the card should show ""(.*)"" on a light chip with red text, ""(.*)"" and ""(.*)""")]
    public void ThenDefaultCard(string days, string tokens, string minutes)
    {
        var s = S.Read();
        ScenarioEvidence.AttachScreen("1. Default survey");
        var card = s.Cards.FirstOrDefault();
        Require(card is not null, () => $"The new survey is not listed: {s}");
        Check(card!.DaysLeft == days && card.Tokens == tokens && card.Minutes == minutes,
            () => $"Card shows \"{card.DaysLeft}\", \"{card.Tokens}\", \"{card.Minutes}\", expected \"{days}\", \"{tokens}\", \"{minutes}\"");
        if (card.Chip is { } chip)
        {
            var (bg, text) = S.ChipColours(chip);
            Check(SurveysPage.IsLight(bg) && SurveysPage.IsRed(text), () => $"\"{days}\" chip is {bg} with text {text}, expected a light chip with red text");
        }
    }

    [When(@"the phone loses its network and user pulls the Surveys list down")]
    public void WhenOffline()
    {
        _offline = S.SetNetwork(false);
        if (!_offline)
        {
            Console.WriteLine("NOT RUN: this target cannot switch the network off (Android local only)");
            return;
        }

        WhenPullDown();
    }

    [Then(@"the list should keep its survey and show ""(.*)"" with ""(.*)""")]
    public void ThenListError(string error, string retry)
    {
        if (!_offline)
        {
            return;
        }

        // The network goes off a moment after the switch: a pull that still reached the server is repeated.
        var s = S.WaitFor(x => x.Has(error), 5);
        for (var i = 0; i < 2 && s is null; i++)
        {
            WhenPullDown();
            s = S.WaitFor(x => x.Has(error), 6);
        }

        s ??= S.Read();
        ScenarioEvidence.AttachScreen("2. Pull down without network");
        Check(s.Has(error) && s.Has(retry), () => $"Without network the list shows {s}, expected \"{error}\" with \"{retry}\"");
        Check(s.Cards.Count == 1, () => $"Without network the list kept {s.Cards.Count} survey(s), expected 1");
    }

    [When(@"user opens the survey without network")]
    public void WhenOpenOffline()
    {
        if (!_offline)
        {
            return;
        }

        var s = S.Read();
        var card = s.Cards.FirstOrDefault();
        Require(card is not null, () => $"No survey card to open: {s}");
        S.Tap(card!.Card);
    }

    [Then(@"the survey should show ""(.*)"" with ""(.*)""")]
    public void ThenSurveyError(string error, string retry)
    {
        if (!_offline)
        {
            return;
        }

        var s = S.WaitFor(x => x.Has(error), 12) ?? S.Read();
        ScenarioEvidence.AttachScreen("3. Survey without network");
        Check(s.Screen == SvScreen.Survey && s.Has(error) && s.Has(retry), () => $"The survey without network shows {s}, expected \"{error}\" with \"{retry}\"");
    }

    [When(@"the network is back and user taps ""Retry""")]
    public void WhenOnlineRetry()
    {
        if (!_offline)
        {
            return;
        }

        Check(S.SetNetwork(true), () => "The phone did not get its network back within 10 s");
        _offline = false;
        var s = S.Read();
        Check(S.TapText("Retry", s), () => $"\"Retry\" is missing: {s}");
    }

    [Then(@"the survey question should show")]
    public void ThenQuestionAfterRetry()
    {
        var s = S.WaitQuestion(8);
        if (s is null && S.Read() is { } now && now.Has("Retry"))
        {
            // The network came back a moment after the Retry tap: Retry once more.
            Console.WriteLine("Retry: the survey still shows the error, tapping Retry once more");
            S.TapText("Retry", now);
            s = S.WaitQuestion(10);
        }

        s ??= S.Read();
        Check(S.SurveyControls(s).Answer is not null, () => $"Retry with network did not load the survey: {s}");
    }

    [Then(@"Leave should return to the Surveys list")]
    public void ThenLeaveReturnsToList()
    {
        var s = S.Read();
        if (s.Screen != SvScreen.Survey)
        {
            var list = OpenList();
            var card = list.Cards.FirstOrDefault();
            Require(card is not null, () => $"No survey card to open: {list}");
            S.Tap(card!.Card);
            S.WaitFor(SvScreen.Survey, 8);
        }

        Check(LeaveSurvey(), () => $"Leave did not return to the Surveys list: {S.Read()}");
    }

    private static bool LeaveSurvey()
    {
        S.BackArrowOrPhone(S.Read());
        var dialog = S.WaitFor(SvScreen.LeaveDialog, 5);
        if (dialog is null)
        {
            return false;
        }

        S.TapText("Leave", dialog);
        return S.WaitFor(SvScreen.List, 6) is not null;
    }

    [Then(@"a double tap on the card should open the survey only once")]
    public void ThenDoubleTap()
    {
        var list = OpenList();
        var card = list.Cards.FirstOrDefault();
        Require(card is not null, () => $"No survey card to open: {list}");
        S.DoubleTap(card!.Card);
        Check(S.WaitFor(SvScreen.Survey, 8) is not null, () => $"The double tap did not open the survey: {S.Read()}");

        // Count the survey screens: each Leave closes one (run sv_and4: one Leave still showed a survey).
        var screens = 0;
        while (screens < 4 && S.Read().Screen == SvScreen.Survey)
        {
            screens++;
            if (screens == 2)
            {
                ScenarioEvidence.AttachScreen("5. Still a survey after one Leave (double tap)");
            }

            if (!LeaveSurvey() && S.Read().Screen != SvScreen.Survey)
            {
                break;
            }
        }

        Check(screens == 1, () => $"A double tap on the survey card opened {screens} survey screens: one Leave per screen was needed to return to the list");
        Check(S.WaitFor(SvScreen.List, 4) is not null, () => $"Leave did not return to the Surveys list: {S.Read()}");
        _checks.AssertAll();
    }

    /// <summary>Starts every scenario from Home when an earlier one stopped inside the Surveys flow (a survey, a dialog).</summary>
    [BeforeScenario(Order = 101)]
    public void LeaveSurveysFlow()
    {
        try
        {
            if (S.Read().Screen is SvScreen.Survey or SvScreen.LeaveDialog or SvScreen.CompletedPopup or SvScreen.AlreadyCompleted or SvScreen.SubmitSheet)
            {
                GoHome();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Surveys clean-up skipped: {ex.Message.Split('\n')[0]}");
        }
    }

    [BeforeScenario(Order = 100)]
    public void FastReads() => S.StartSession();

    [AfterScenario(Order = 0)]
    public void NetworkBack()
    {
        if (_offline)
        {
            S.SetNetwork(true);
            _offline = false;
        }

        _assigning?.Wait(TimeSpan.FromSeconds(60));
        S.EndSession();
    }
}
