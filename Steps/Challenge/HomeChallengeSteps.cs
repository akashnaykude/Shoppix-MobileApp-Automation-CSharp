using System.Globalization;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Challenge;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Challenge;

/// <summary>
/// Home and Weekly challenge steps, one partial file per feature. This file: the account, navigation between Home, the
/// challenge and the screens they open, the shared steps and the cleanup. Screens are read with one page source each
/// (<see cref="HcSnapshot"/>). Checks are recorded (<see cref="SoftChecks"/>) and reported after the scenario.
/// </summary>
[Binding]
[Scope(Tag = "home")]
[Scope(Tag = "weekly_challenge")]
public sealed partial class HomeChallengeSteps
{
    // The account whose guide was seen during this session.
    private static string? _guideSeenFor;

    private readonly SoftChecks _checks;

    private (string Email, string Password) _account;
    private FreshAccount? _newAccount;
    private HcSnapshot? _current;
    private int? _homeBalance;
    private string? _homeAddress;

    public HomeChallengeSteps(SoftChecks checks) => _checks = checks;

    private static ChallengePage C => PageFactory.Challenge();

    private static bool Ios => TestHost.Platform == MobilePlatform.Ios;

    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    private static string Evidence(string name) => C.SaveEvidence("hc_" + name);

    private void Check(bool passed, Func<string> failure) => _checks.Check(passed, failure);

    private HcSnapshot Current => _current ??= C.Read();

    private HcSnapshot Wait(string what, double timeout, params HcScreen[] screens)
    {
        var s = C.WaitForAny(timeout, screens);
        Require(s is not null, () => $"{what} was not shown (shown: {C.Read().Screen}; evidence {Evidence(what.Replace(' ', '_'))})");
        _current = s;
        return s!;
    }

    /// <summary>Today in India (the local device and the stage server) and on the iPhone (UTC on BrowserStack).</summary>
    private static IEnumerable<DateTime> Todays()
    {
        var india = TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time")).Date;
        return new[] { india, DateTime.UtcNow.Date }.Distinct();
    }

    // ---------- Navigation ----------

    /// <summary>Home from any screen of these features (dialogs, the mail app and the scanner flow left).</summary>
    private static HcSnapshot GoHome(bool require = true)
    {
        var c = C;
        for (var i = 0; i < 10; i++)
        {
            var s = c.Read();
            switch (s.Screen)
            {
                case HcScreen.Home:
                    return s;
                case HcScreen.MailSheet:
                    c.TapText("Cancel", s);
                    break;
                case HcScreen.MailApp:
                    StepHelpers.ActivateApp();
                    break;
                case HcScreen.Tutorial:
                    c.TapText("Skip", s);
                    break;
                case HcScreen.Camera when s.Raw.Screen == ReceiptScreen.Thanks:
                    c.R.TapControl(ScanControl.ThanksDone, s.Raw);
                    break;
                case HcScreen.Camera when s.Raw.Screen == ReceiptScreen.RetakeDialog:
                    c.R.TapControl(ScanControl.DialogYes, s.Raw);
                    break;
                case HcScreen.Camera when s.Raw.Screen == ReceiptScreen.Permission:
                    c.R.TapControl(ScanControl.PermissionAllow, s.Raw);
                    break;
                case HcScreen.History or HcScreen.Online or HcScreen.Surveys:
                    // First visits open an introduction without the tabs ("Sending receipts", "Send your email receipts").
                    if (HasHomeTab(s))
                    {
                        c.R.TapTab("Home", s.Raw);
                    }
                    else
                    {
                        c.Back(s);
                    }

                    break;
                case HcScreen.Unknown:
                    if (!AccountFlows.ReturnToHome() && require)
                    {
                        Assert.Fail($"Home could not be reached (evidence {Evidence("no_home")})");
                    }

                    return c.Read();
                default:
                    c.Back(s);
                    break;
            }

            c.WaitFor(x => x.Screen != s.Screen, 4);
        }

        Require(AccountFlows.ReturnToHome() || !require, () => $"Home could not be reached (evidence {Evidence("no_home")})");
        return c.Read();
    }

    /// <summary>The read shows the bottom tabs (the Home tab can be tapped).</summary>
    private static bool HasHomeTab(HcSnapshot s)
    {
        var (_, h) = C.ScreenSize();
        return s.Nodes.Any(n => (n.Id.EndsWith("id/main_button_action_home_layout", StringComparison.Ordinal) ||
                                 (n.Class == "Button" && n.Label == "Home")) && n.Y1 > h * 3 / 4);
    }

    /// <summary>Home once its token card has loaded (Home refreshes after coming back to it; a new account's shows 0 first).</summary>
    private HcSnapshot HomeLoaded(double timeout = 12)
    {
        var c = C;
        var s = c.WaitFor(x => x.Screen == HcScreen.Home && c.TokenCard(x).Balance > 0, timeout);
        if (s is null)
        {
            // Run sanity_v14_1229(b) S04: ~14 s here on the Realme after the Home walk; the last read tells why.
            var last = c.Read();
            Console.WriteLine($"Home not recognised as loaded in {timeout} s: screen {last.Screen}, balance {c.TokenCard(last).Balance?.ToString() ?? "none"} (evidence {Evidence("home_not_loaded")})");
            s = c.WaitFor(x => x.Screen == HcScreen.Home && c.TokenCard(x).Balance is not null, 2) ?? last;
        }

        _current = s;
        return s;
    }

    /// <summary>Home scrolled to its top (the challenge card and the token card on screen and laid out).</summary>
    private HcSnapshot HomeTop()
    {
        var c = C;
        var s = HomeLoaded();
        for (var i = 0; i < 3; i++)
        {
            // iOS gives the cells scrolled away a zero frame (x 0, y 0, 0 x 0).
            var view = s.Node("View challenge");
            var card = c.HomePart("token card", s);
            var top = view ?? card;
            if (top is null || (top.Width > 0 && c.OnScreen(top)))
            {
                break;
            }

            c.ScrollToTop();
            s = HomeLoaded();
        }

        return s;
    }

    private void LoginChallengeAccount()
    {
        _account = ChallengeAccounts.Load();
        var s = GoHome(require: false);
        if (!string.Equals(AccountFlows.LoggedInEmail, _account.Email, StringComparison.OrdinalIgnoreCase) || s.Screen != HcScreen.Home)
        {
            var before = AccountFlows.LoggedInEmail;
            AccountFlows.EnsureLoggedInAs(_account.Email, _account.Password);
            if (!string.Equals(before, _account.Email, StringComparison.OrdinalIgnoreCase))
            {
                // Another account was logged in: the next "View challenge" shows the guide.
                _guideSeenFor = null;
            }
        }

        var home = HomeTop();
        _homeBalance = C.TokenCard(home).Balance;
    }

    /// <summary>
    /// After "View challenge": the challenge or the guide. iOS opens the challenge and shows the guide over it a moment
    /// later (run hc_ios1): wait briefly for it when it has not yet been seen in this session.
    /// </summary>
    private HcSnapshot ChallengeOrGuide()
    {
        var s = Wait("The Weekly challenge", 15, HcScreen.Challenge, HcScreen.Guide);
        if (s.Screen == HcScreen.Challenge && Ios && _guideSeenFor != AccountFlows.LoggedInEmail && !GuideShownThisInstall)
        {
            s = C.WaitFor(x => x.Screen == HcScreen.Guide, 4) ?? s;
            _current = s;
        }

        if (s.Screen == HcScreen.Guide)
        {
            NoteGuideShown();
        }

        return s;
    }

    // Tracks guides observed during this session; it does not establish a product rule for when they appear.
    private static readonly HashSet<string> s_guideShown = new();

    private static string GuideKey => $"{TestHost.Driver?.SessionId}|{AccountFlows.LoggedInEmail}";

    private static bool GuideShownThisInstall => Ios && s_guideShown.Contains(GuideKey);

    private static void NoteGuideShown()
    {
        if (Ios)
        {
            s_guideShown.Add(GuideKey);
        }
    }

    [Given("^user is logged in with the challenge account and on Home$")]
    public void GivenOnHome() => LoginChallengeAccount();

    // ---------- Sanity (Features/Sanity/Sanity.feature) ----------

    /// <summary>The sanity flow's own account (a new account: its first challenge open can show the guide).</summary>
    internal void UseAccount(string email, string password)
    {
        _account = (email, password);
        _guideSeenFor = null;
        _homeReads = null;
        _current = null;
    }

    /// <summary>Home shows the Weekly challenge card (from the Home walk).</summary>
    internal bool HasChallengeCard() => HomeReads.Any(s => ChallengePage.HomeChallengeCard(s) is not null);

    /// <summary>The screen after "View challenge" is the guide.</summary>
    internal bool OnGuide => Current.Screen == HcScreen.Guide;

    /// <summary>The four cards of this week as last read.</summary>
    internal IReadOnlyList<ChallengeCard> Cards => _cards;

    [Given("^user is logged in with the challenge account and on the challenge$")]
    public void GivenOnChallenge()
    {
        LoginChallengeAccount();
        OpenChallenge();
    }

    /// <summary>The challenge from Home ("View challenge"); the guide of the first open after a login is passed.</summary>
    private HcSnapshot OpenChallenge()
    {
        var c = C;
        var home = HomeTop();
        var view = home.Node("View challenge");
        Require(view is not null, () => $"Home shows no Weekly challenge card for {_account.Email} (evidence {Evidence("no_challenge_card")})");
        c.Tap(view!);
        var s = ChallengeOrGuide();
        if (s.Screen == HcScreen.Guide)
        {
            _guideSeenFor = AccountFlows.LoggedInEmail;
            s = StartChallenge(s);
        }

        _guideSeenFor = AccountFlows.LoggedInEmail;
        return s;
    }

    /// <summary>"Start the challenge" at the bottom of the guide.</summary>
    private HcSnapshot StartChallenge(HcSnapshot guide)
    {
        var c = C;
        var s = c.ScrollUntil(x => x.Node("Start the challenge"));
        Require(c.TapText("Start the challenge", s), () => $"The guide has no \"Start the challenge\" (evidence {Evidence("no_start")})");
        // A tap while the guide still scrolls is lost on the Galaxy S23 (run fx1_B_home_wc: the guide stayed): tap again,
        // the button of test id tutorial_weekly_challenge_bonus_button when the build has it.
        var opened = c.WaitFor(x => x.Screen == HcScreen.Challenge, 6);
        if (opened is null && C.Read() is { Screen: HcScreen.Guide } still)
        {
            var button = still.Nodes.FirstOrDefault(n => n.Desc == "tutorial_weekly_challenge_bonus_button" && n.Clickable);
            if (button is not null)
            {
                c.Tap(button);
            }
            else
            {
                c.TapText("Start the challenge", still);
            }
        }

        return opened ?? Wait("The challenge", 12, HcScreen.Challenge);
    }

    /// <summary>The forward address of the Home "Shoppix Online" card (Home scrolled to it and back to its top).</summary>
    private string? HomeAddress()
    {
        var c = C;
        var s = HomeLoaded();
        for (var i = 0; i < 6; i++)
        {
            var address = ChallengePage.AddressIn(s.Texts);
            if (address is not null)
            {
                c.ScrollToTop();
                _current = HomeLoaded();
                return address;
            }

            if (Remember(s) is { } end && c.OnScreen(end))
            {
                break;
            }

            c.ScrollContent();
            s = c.Read();
        }

        c.ScrollToTop();
        _current = HomeLoaded();
        return null;
    }

    [When("^user goes back$")]
    public void WhenBack()
    {
        var before = Current;
        C.Back(before);
        _current = C.WaitFor(x => x.Screen != before.Screen, 8) ?? C.Read();
    }

    [Then("^Home should be shown$")]
    public void ThenHomeShown() => Wait("Home", 10, HcScreen.Home);

    // ---------- Cleanup ----------

    [BeforeScenario(Order = 100)]
    public void Prepare(ScenarioContext scenario)
    {
        var tags = scenario.ScenarioInfo.CombinedTags;
        if (tags.Contains("android") != tags.Contains("ios") && tags.Contains("ios") != Ios)
        {
            Assert.Ignore($"{(Ios ? "Android" : "iOS")} only");
        }

        C.R.StartSession();
    }

    [AfterFeature]
    public static void EndSession()
    {
        try
        {
            if (TestHost.Driver is not null)
            {
                C.R.EndSession();
            }
        }
        catch (Exception)
        {
            // no session
        }
    }

    [AfterScenario(Order = 9500)]
    public void ReportChecks(ScenarioContext scenario)
    {
        if (scenario.TestError is null)
        {
            _checks.AssertAll();
        }
    }

    [AfterScenario(Order = 9000)]
    public void Cleanup()
    {
        AccountFlows.StopAtTutorial = false;
        if (_newAccount is { } account)
        {
            _newAccount = null;
            DeleteNewAccount(account);
            return;
        }

        try
        {
            GoHome(require: false);
        }
        catch (Exception)
        {
            // the next scenario finds its way from wherever the app is
        }
    }

    private static void DeleteNewAccount(FreshAccount account)
    {
        try
        {
            GoHome(require: false);
        }
        catch (Exception)
        {
            // the delete flow starts from Home itself
        }

        if (AccountFlows.DeleteAccount(account, out var detail))
        {
            Console.WriteLine($"New account deleted: {account.Email}");
            return;
        }

        Assert.Fail($"New account {account.Email} could not be deleted: {detail}");
    }

    private static string Join(IEnumerable<string> items) => string.Join(", ", items);

    private static int ParseInt(string text) => int.Parse(text.Replace(",", ""), CultureInfo.InvariantCulture);
}
