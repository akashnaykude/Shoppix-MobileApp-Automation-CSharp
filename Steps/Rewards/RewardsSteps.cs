using System.Globalization;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Pages.Rewards;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Rewards;

/// <summary>
/// Rewards steps, one partial file per area. This file: accounts and their test data (tokens, scratchcards), navigation
/// between the Rewards screens, the Given steps and the cleanup. Screens are read with one page source each
/// (<see cref="RewardsSnapshot"/>). Checks are recorded (<see cref="SoftChecks"/>) and reported after the scenario.
/// </summary>
[Binding]
[Scope(Tag = "rewards")]
public sealed partial class RewardsSteps
{
    private const string Accounts = "rewards|empty|unconfirmed email|tokens history";

    private const string Screens = "Home|Rewards|Tokens history|Scratchcards|Store|Vouchers|Prize draw";

    // The rewards account is topped up below this balance (each run spends a few vouchers).
    private const int RewardsMinTokens = 30000;
    private const int RewardsTopUp = 200000;

    // The empty account stays able to afford the cheapest voucher but not the £20 Apple voucher (11,500).
    private const int EmptyMinTokens = 3300;
    private const int EmptyTarget = 3400;

    // The account whose first Rewards visit after its login was checked for the introduction.
    private static string? _introCheckedFor;

    private readonly SoftChecks _checks;
    private readonly ScenarioContext _scenario;

    private RewardsAccountKind _kind;
    private (string Email, string Password) _account;
    private FreshAccount? _newAccount;

    // What the scenario compares against later.
    private int? _homeBalance;
    private int _homeCards;
    private RewardsSnapshot? _current;

    public RewardsSteps(SoftChecks checks, ScenarioContext scenario) => (_checks, _scenario) = (checks, scenario);

    /// <summary>Used by the sanity steps, which log in their own account.</summary>
    internal void UseAccount(string email, string password) => _account = (email, password);

    private static RewardsPage R => PageFactory.Rewards();

    private static HomePage Home => PageFactory.Home();

    private static MenuPage Menu => PageFactory.Menu();

    private static string Today => DeviceClock.UkNow.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static RewardsAccountKind KindOf(string account) => account switch
    {
        "rewards" => RewardsAccountKind.Rewards,
        "empty" => RewardsAccountKind.Empty,
        "tokens history" => RewardsAccountKind.History,
        _ => RewardsAccountKind.Unconfirmed,
    };

    /// <summary>Stops the scenario when <paramref name="passed"/> is false; the message (with evidence) is only built then.</summary>
    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    private static string Evidence(string name) => R.SaveEvidence("rw_" + name);

    // ---------- Navigation ----------

    /// <summary>
    /// Back to Home from any Rewards screen (dialogs closed, the camera left); one read per screen. Without
    /// <paramref name="require"/> (cleanup, logged out) it does not fail the scenario when Home cannot be reached.
    /// </summary>
    private static RewardsSnapshot GoHome(bool require = true)
    {
        for (var i = 0; i < 8; i++)
        {
            var s = R.Read();
            switch (s.Screen)
            {
                case RewardsScreen.Home:
                    // iOS keeps Home scrolled: its token card is only read at the top.
                    if (R.HomeBalance(s) is null)
                    {
                        R.FlingToTop();
                    }

                    // Home refreshes after returning to it: the scratchcard button is empty and taps are lost meanwhile.
                    return R.WaitFor(x => x.Screen == RewardsScreen.Home && R.HomeBalance(x) is not null &&
                                          R.HomeScratchButton(x) != "", 6) ?? s;
                case RewardsScreen.Message:
                    R.TapOk(s);
                    break;
                case RewardsScreen.RedeemDialog:
                    R.TapText("Cancel", s);
                    break;
                case RewardsScreen.Camera:
                    LeaveCamera();
                    break;
                case RewardsScreen.Unknown when R.TapHomeTab(s):
                    // Another tab (e.g. Surveys after earning a scratchcard).
                    break;
                case RewardsScreen.Unknown:
                    // Not a Rewards screen (login, another app, a dialog): the shared flow knows those.
                    Require(AccountFlows.ReturnToHome() || !require, () => $"Home could not be reached (evidence {Evidence("no_home")})");
                    return R.Read();
                default:
                    R.Back();
                    break;
            }

            R.WaitFor(x => x.Screen != s.Screen || x.Screen == RewardsScreen.Home, 4);
        }

        Require(AccountFlows.ReturnToHome() || !require, () => $"Home could not be reached (evidence {Evidence("no_home")})");
        return R.Read();
    }

    /// <summary>The Rewards landing page from wherever the app is (Home's Rewards button; the introduction is closed).</summary>
    private static RewardsSnapshot OpenLanding()
    {
        var s = R.Read();
        if (s.Screen == RewardsScreen.Landing)
        {
            return s;
        }

        if (s.Screen != RewardsScreen.Home)
        {
            // Sub-screens go back to the landing page.
            for (var i = 0; i < 5 && s.Screen is not (RewardsScreen.Landing or RewardsScreen.Home or RewardsScreen.Unknown); i++)
            {
                if (s.Screen == RewardsScreen.Message)
                {
                    R.TapOk(s);
                }
                else if (s.Screen == RewardsScreen.RedeemDialog)
                {
                    R.TapText("Cancel", s);
                }
                else
                {
                    R.Back();
                }

                var before = s.Screen;
                s = R.WaitFor(x => x.Screen != before, 4) ?? R.Read();
            }

            if (s.Screen == RewardsScreen.Landing)
            {
                return s;
            }

            s = GoHome();
        }

        R.TapHome(HomeEntry.Rewards, s);
        var landing = R.WaitForAny(12, RewardsScreen.Landing, RewardsScreen.Intro);

        // After a login the introduction opens once more, a moment after the landing page (runs rw_and_3/4).
        if (landing?.Screen == RewardsScreen.Landing && AccountFlows.LoggedInEmail != _introCheckedFor)
        {
            landing = R.WaitFor(RewardsScreen.Intro, 4) ?? landing;
        }

        _introCheckedFor = AccountFlows.LoggedInEmail;
        if (landing?.Screen == RewardsScreen.Intro)
        {
            landing = BackFrom(RewardsScreen.Intro, RewardsScreen.Landing);
        }

        Require(landing is not null, () => $"The Rewards landing page did not open from Home (evidence {Evidence("no_landing")})");
        return landing!;
    }

    /// <summary>
    /// Taps a landing page section and waits for one of its screens. The "Get rewards" introduction (by design: the first
    /// Rewards visit of an account, and once after a login) can open a moment after the landing page, so it covers the
    /// tap (run fr_and_rest3, "Check now"): it is closed and the section tapped again.
    /// </summary>
    private static RewardsSnapshot? OpenFromLanding(string section, params RewardsScreen[] screens)
    {
        var landing = OpenLanding();
        if (section == R.StoreSection)
        {
            section = R.StoreSectionIn(landing) ?? section;
        }

        for (var attempt = 0; ; attempt++)
        {
            Require(R.TapText(section, landing), () => $"Rewards has no \"{section}\" (evidence {Evidence("no_section")})");
            var opened = R.WaitForAny(12, screens.Append(RewardsScreen.Intro).ToArray());
            if (opened?.Screen != RewardsScreen.Intro || screens.Contains(RewardsScreen.Intro) || attempt > 0)
            {
                return opened is not null && screens.Contains(opened.Screen) ? opened : null;
            }

            var back = BackFrom(RewardsScreen.Intro, RewardsScreen.Landing);
            Require(back is not null, () => $"Back from the introduction did not show Rewards (evidence {Evidence("intro_back")})");
            landing = back!;
        }
    }

    /// <summary>
    /// Back from <paramref name="from"/>, waiting for one of <paramref name="expected"/>. A back right after a screen opened
    /// can be ignored by the app (run rw_and_1: the landing page stayed): when the screen did not change within 3 s, back is
    /// pressed once more.
    /// </summary>
    private static RewardsSnapshot? BackFrom(RewardsScreen from, params RewardsScreen[] expected)
    {
        R.Back();
        var s = R.WaitFor(x => x.Screen != from, 3);
        if (s is null)
        {
            R.Back();
            s = R.WaitFor(x => x.Screen != from, 5);
        }

        return s is not null && expected.Contains(s.Screen) ? s : R.WaitForAny(5, expected);
    }

    /// <summary>Back from a screen until <paramref name="screen"/> shows (null when it did not within a few backs).</summary>
    private static RewardsSnapshot? BackTo(RewardsScreen screen, int maxBacks = 3)
    {
        for (var i = 0; i < maxBacks; i++)
        {
            var before = R.Read();
            if (before.Screen == screen)
            {
                return before;
            }

            R.Back();
            var after = R.WaitFor(x => x.Screen != before.Screen, 5);
            if (after?.Screen == screen)
            {
                return after;
            }
        }

        var last = R.Read();
        return last.Screen == screen ? last : null;
    }

    // ---------- Accounts and test data ----------

    private void UseAccount(RewardsAccountKind kind)
    {
        _kind = kind;
        _newAccount = null;
        _account = RewardsAccounts.Load(kind);
    }

    /// <summary>
    /// Logged in with the stored unconfirmed-email account, or with a new one registered and stored when there is none or
    /// it cannot log in. It is kept for later runs (one login instead of a registration and a deletion every run).
    /// </summary>
    private void LoginUnconfirmed(RewardsSnapshot s)
    {
        if (_account.Email.Length > 0)
        {
            if ((string.Equals(AccountFlows.LoggedInEmail, _account.Email, StringComparison.OrdinalIgnoreCase) && s.Screen == RewardsScreen.Home) ||
                AccountFlows.AdoptSessionIfLoggedInAs(_account.Email))
            {
                return;
            }

            if (AccountFlows.TryLogin(_account.Email, _account.Password, out var detail))
            {
                return;
            }

            Console.WriteLine($"The unconfirmed-email account {_account.Email} could not log in ({detail}): registering a new one");
        }

        // A Gmail alias: nobody opens its confirmation email, so it stays unconfirmed. An @test.com address got "Oops | We
        // apologize but an error occured" on the waiting list + SHOPTEST registration (Android 14.0.0, runs rw_and_reg2 and
        // rw_and_unc2, 18/12/2026).
        AccountFlows.RegisterFreshAccount("rwu", "Rewards*Pass1",
            account => RewardsAccounts.SaveUnconfirmed(account.Email, account.Password));
        _account = RewardsAccounts.Load(RewardsAccountKind.Unconfirmed);
    }

    /// <summary>Logged in with the scenario's account, on Home; its balance and scratchcards are remembered.</summary>
    private RewardsSnapshot LoginAndGoHome()
    {
        var s = GoHome(require: false);
        if (_kind == RewardsAccountKind.Unconfirmed)
        {
            LoginUnconfirmed(s);
        }
        else if (!string.Equals(AccountFlows.LoggedInEmail, _account.Email, StringComparison.OrdinalIgnoreCase) ||
                 s.Screen != RewardsScreen.Home)
        {
            AccountFlows.EnsureLoggedInAs(_account.Email, _account.Password);
        }

        s = GoHome();
        s = R.WaitFor(x => R.HomeBalance(x) is not null, 10) ?? s;
        _homeBalance = R.HomeBalance(s);
        _homeCards = RewardsPage.CardsAnnounced(R.HomeScratchButton(s));
        return s;
    }

    /// <summary>Tops up tokens the account's scenarios need (Manage Shoppix), then relaunches so Home shows them.</summary>
    private RewardsSnapshot EnsureTokens(RewardsSnapshot home)
    {
        if (_homeBalance is not { } balance)
        {
            return home;
        }

        long add = _kind switch
        {
            RewardsAccountKind.Rewards when balance < RewardsMinTokens => RewardsTopUp,
            RewardsAccountKind.Empty or RewardsAccountKind.Unconfirmed when balance < EmptyMinTokens => EmptyTarget - balance,
            _ => 0,
        };
        if (_kind == RewardsAccountKind.Empty && balance >= 11500)
        {
            Assert.Warn($"The empty account {_account.Email} has {balance} tokens: the £20 Apple voucher (11,500) no longer shows \"Get snapping\"");
        }

        if (add == 0)
        {
            return home;
        }

        RewardsData.AddTokens(_account.Email, add);
        StepHelpers.SoftRelaunchApp();
        AccountFlows.ReturnToHomeAfterRelaunch();
        var s = R.WaitFor(x => R.HomeBalance(x) >= balance + add, 20) ?? R.Read();
        _homeBalance = R.HomeBalance(s);
        return s;
    }

    /// <summary>
    /// The rewards account has at least <paramref name="min"/> scratchcards: completes surveys (1 card each), assigning 10
    /// new ones (Manage Shoppix + Tivian 5465) when none is left.
    /// </summary>
    private RewardsSnapshot EnsureScratchcards(int min, RewardsSnapshot home)
    {
        var assigned = false;
        for (var round = 0; _homeCards < min && round < min + 6; round++)
        {
            if (!R.CompleteFirstAvailableSurvey(out var detail))
            {
                Require(detail == "no Available survey" && !assigned,
                    () => $"No scratchcards could be earned for {_account.Email}: {detail} (evidence {Evidence("earn_cards")})");
                GoHome();
                RewardsData.AssignSurveys(_account.Email, 10);
                assigned = true;
                Thread.Sleep(3000);
                continue;
            }

            home = GoHome();
            home = R.WaitFor(x => RewardsPage.CardsAnnounced(R.HomeScratchButton(x)) > _homeCards, 8) ?? R.Read();
            _homeCards = RewardsPage.CardsAnnounced(R.HomeScratchButton(home));
            _homeBalance = R.HomeBalance(home);
            Console.WriteLine($"Survey completed: {_account.Email} has {_homeCards} scratchcards");
        }

        Require(_homeCards >= min, () => $"{_account.Email} has {_homeCards} scratchcards, {min} needed");
        return home;
    }

    // ---------- Given ----------

    [Given($"^user is logged in with the ({Accounts}) account and on ({Screens})$")]
    public void GivenOn(string account, string screen)
    {
        UseAccount(KindOf(account));
        var home = EnsureTokens(LoginAndGoHome());
        if (_kind == RewardsAccountKind.Rewards && screen is "Home" or "Rewards" or "Scratchcards")
        {
            // Entry points need the scratchcard button; Rewards and Scratchcards scenarios scratch cards.
            home = EnsureScratchcards(screen == "Home" ? 1 : 3, home);
        }

        _current = screen switch
        {
            "Home" => home,
            "Rewards" => OpenLanding(),
            "Tokens history" => OpenTokensHistory(),
            "Scratchcards" => OpenScratchcardsFromHome(home),
            "Store" => OpenFromLanding(R.StoreSection, RewardsScreen.Store),
            "Vouchers" => OpenFromLanding("View vouchers", RewardsScreen.Vouchers, RewardsScreen.NoVouchers),
            _ => OpenFromLanding("View prize draw", RewardsScreen.PrizeDraw),
        };
        Require(_current is not null, () => $"{screen} did not open (evidence {Evidence("given_" + screen.Replace(' ', '_'))})");
    }

    private RewardsSnapshot? OpenScratchcardsFromHome(RewardsSnapshot home)
    {
        Require(R.TapHome(HomeEntry.Scratchcards, home),
            () => $"Home shows no scratchcard button (evidence {Evidence("no_card_button")})");
        var list = R.WaitForAny(12, RewardsScreen.Scratchcards, RewardsScreen.NoScratchcards);
        return list is null ? null : WaitForCards(list);
    }

    // ---------- Cleanup ----------

    /// <summary>
    /// A scenario tagged with only one platform (@android: e.g. the phone's back button, which iOS has not) is skipped on
    /// the other one (run rw_ios_f1 ran the Android back button scenario on iOS).
    /// </summary>
    [BeforeScenario(Order = 100)]
    public void SkipOtherPlatform(ScenarioContext scenario)
    {
        var tags = scenario.ScenarioInfo.CombinedTags;
        var ios = TestHost.Platform == MobilePlatform.Ios;
        if (tags.Contains("android") != tags.Contains("ios") && tags.Contains("ios") != ios)
        {
            Assert.Ignore($"{(ios ? "Android" : "iOS")} only");
        }
    }

    /// <summary>Reports the checks of a scenario whose steps passed.</summary>
    [AfterScenario(Order = 9500)]
    public void ReportChecks(ScenarioContext scenario)
    {
        if (scenario.TestError is null)
        {
            _checks.AssertAll();
        }
    }

    /// <summary>Deletes a registered account and leaves the app on Home for the next scenario.</summary>
    [AfterScenario(Order = 9000)]
    public void Cleanup()
    {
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
            // the delete flow starts from home itself
        }

        if (AccountFlows.DeleteAccount(account, out var detail))
        {
            Console.WriteLine($"New account deleted: {account.Email}");
            return;
        }

        var message = $"New account {account.Email} (password {account.Password}) could not be deleted: {detail}";
        Console.WriteLine("WARNING: " + message);
        Assert.Warn(message);
    }
}
