using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Rewards;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Rewards;

/// <summary>Rewards landing page: entry points from Home and the menu, its content, the refresh icon and a new account.</summary>
public sealed partial class RewardsSteps
{
    private static (string Section, RewardsScreen[] Screens)[] Sections => new[]
    {
        ("Token history", new[] { RewardsScreen.TokensHistory }),
        ("Check now", new[] { RewardsScreen.Scratchcards, RewardsScreen.NoScratchcards }),
        ("View prize draw", new[] { RewardsScreen.PrizeDraw }),
        (R.StoreSection, new[] { RewardsScreen.Store }),
        ("View vouchers", new[] { RewardsScreen.Vouchers, RewardsScreen.NoVouchers }),
    };

    private int _balanceBefore;
    private int _won;
    private bool _introShown;

    // ---------- Entry points ----------

    [Then("^the Home \"Rewards\" button should open the Rewards landing page and back should return to Home$")]
    public void ThenHomeRewardsButton()
    {
        var home = GoHome();
        Require(R.TapHome(HomeEntry.Rewards, home), () => $"Home has no Rewards button (evidence {Evidence("no_rewards_button")})");
        var landing = R.WaitForAny(12, RewardsScreen.Landing, RewardsScreen.Intro);

        // The introduction opens on the first visit after a login (at once on iOS): its back shows the landing page.
        if (landing?.Screen == RewardsScreen.Intro)
        {
            _introCheckedFor = AccountFlows.LoggedInEmail;
            landing = BackFrom(RewardsScreen.Intro, RewardsScreen.Landing);
        }

        _checks.Check(landing?.Screen == RewardsScreen.Landing,
            () => $"The Home Rewards button opened {landing?.Screen.ToString() ?? "nothing"} (evidence {Evidence("home_rewards")})");
        _checks.Check(BackFrom(RewardsScreen.Landing, RewardsScreen.Home) is not null,
            () => $"Back from Rewards did not return to Home (evidence {Evidence("rewards_back_home")})");
    }

    [Then("^the menu \"Rewards\" option should open the Rewards landing page and back should return to the menu$")]
    public void ThenMenuRewards()
    {
        GoHome();
        Home.OpenMenuFromHome();
        Require(Menu.IsDisplayed(10), () => $"The menu did not open (evidence {Evidence("menu")})");
        Menu.Open("Rewards");
        var landing = R.WaitFor(RewardsScreen.Landing, 12);
        _checks.Check(landing is not null, () => $"The menu Rewards option did not open the landing page (evidence {Evidence("menu_rewards")})");
        _checks.Check(BackFrom(RewardsScreen.Landing, RewardsScreen.Menu) is not null || Menu.IsDisplayed(4), () => $"Back from Rewards did not return to the menu (evidence {Evidence("rewards_back_menu")})");
        GoHome();
    }

    [Then("^the Home token card should show the Rewards balance and open Tokens history$")]
    public void ThenTokenCard()
    {
        var home = GoHome();
        var balance = R.HomeBalance(home);
        _checks.Check(balance is not null, () => $"The Home token card shows no balance (evidence {Evidence("token_card")})");
        R.TapHome(HomeEntry.TokenCard, home);
        var history = R.WaitFor(RewardsScreen.TokensHistory, 12);
        if (history is null)
        {
            _checks.Fail($"The Home token card did not open Tokens history (evidence {Evidence("token_card_open")})");
            return;
        }

        _checks.Check(RewardsPage.Balance(history) == balance,
            () => $"Tokens history shows {RewardsPage.Balance(history)} tokens, Home {balance}");
        GoHome();
    }

    [Then("^the Home scratchcard button should show the number of scratchcards and open Scratchcards$")]
    public void ThenScratchButton()
    {
        var home = GoHome();
        var text = R.HomeScratchButton(home);
        _checks.Check(RewardsPage.CardsAnnounced(text) > 0,
            () => $"The Home scratchcard button says \"{text}\" instead of \"You have a scratchcard\" / \"You have N scratchcards\"");
        R.TapHome(HomeEntry.Scratchcards, home);
        _checks.Check(R.WaitFor(RewardsScreen.Scratchcards, 12) is not null,
            () => $"The Home scratchcard button did not open Scratchcards (evidence {Evidence("card_button_open")})");
        GoHome();
    }

    /// <summary>Home with its banner on screen (on iOS it is below the weekly challenge tile).</summary>
    private static RewardsSnapshot HomeWithBanner()
    {
        var home = GoHome();
        for (var i = 0; i < 3 && R.HomeNode(HomeEntry.Banner, home) is null; i++)
        {
            R.ScrollListDown();
            home = R.Read();
        }

        // iOS keeps the list moving a little after the drag: a read during it put the tap ~85 pt below the banner
        // (run rw_ios_full2). Read again until the banner stays put.
        for (var i = 0; i < 3; i++)
        {
            var banner = R.HomeNode(HomeEntry.Banner, home);
            if (banner is null)
            {
                break;
            }

            var again = R.Read();
            if (R.HomeNode(HomeEntry.Banner, again)?.Y1 == banner.Y1)
            {
                return again;
            }

            home = again;
        }

        return home;
    }

    [Then("^the Home banner should open Prize draw from its first slide and the Rewards landing page from its last slide$")]
    public void ThenBanner()
    {
        var home = HomeWithBanner();
        Require(R.TapHome(HomeEntry.Banner, home), () => $"Home shows no banner (evidence {Evidence("no_banner")})");
        var first = R.WaitForAny(10, RewardsScreen.PrizeDraw, RewardsScreen.Landing);
        _checks.Check(first?.Screen == RewardsScreen.PrizeDraw,
            () => $"The first banner slide opened {first?.Screen.ToString() ?? "nothing"} instead of Prize draw (evidence {Evidence("banner_1")})");

        home = HomeWithBanner();
        R.NextBannerSlide(home);
        Thread.Sleep(500);
        R.NextBannerSlide(home);
        Thread.Sleep(700);
        R.TapHome(HomeEntry.Banner, home);
        var last = R.WaitForAny(10, RewardsScreen.Landing, RewardsScreen.PrizeDraw);
        _checks.Check(last?.Screen == RewardsScreen.Landing,
            () => $"The last banner slide opened {last?.Screen.ToString() ?? "nothing"} instead of the Rewards landing page (evidence {Evidence("banner_3")})");
        GoHome();
    }

    // ---------- Landing page content ----------

    [Then("^Rewards should show the same token balance as Home$")]
    public void ThenSameBalanceAsHome()
    {
        var balance = RewardsPage.Balance(_current!);
        _checks.Check(balance is not null && balance == _homeBalance, () => $"Rewards shows {balance} tokens, Home {_homeBalance}");
    }

    [Then("^Rewards should show \"You're eligible for a voucher!\" for a balance of 3,200 tokens or more$")]
    public void ThenVoucherMessage()
    {
        var balance = RewardsPage.Balance(_current!) ?? -1;
        var message = RewardsPage.BalanceMessage(_current!);
        var expected = R.ExpectedBalanceMessage(balance);

        // iOS known defect (Rule Known defects): its message has no "!".
        var iosDefect = TestHost.Platform == MobilePlatform.Ios && message + "!" == expected;
        if (iosDefect)
        {
            Console.WriteLine($"Known defect (iOS): Rewards says \"{message}\" without \"!\"");
        }

        _checks.Check(message == expected || iosDefect, () => $"Rewards with {balance} tokens says \"{message}\" instead of \"{expected}\"");
    }

    [Then("^Rewards should show exactly \"You're eligible for a voucher!\"$")]
    public void ThenExactVoucherMessage()
    {
        var message = RewardsPage.BalanceMessage(_current!);
        _checks.Check(message == RewardsPage.EligibleMessage,
            () => $"Rewards with {RewardsPage.Balance(_current!)} tokens says \"{message}\" instead of \"{RewardsPage.EligibleMessage}\" (evidence {Evidence("eligible_message")})");
    }

    [Then("^Rewards should show Token history, \"Your scratchcards are waiting\" with \"Check now\", \"Who won\\? See the latest draw\" with \"View prize draw\", Store and View vouchers$")]
    public void ThenSections()
    {
        var missing = new[]
            {
                "Token history", "Your scratchcards are waiting", "Check now", "Who won? See the latest draw", "View prize draw",
                R.StoreSectionIn(_current!) ?? R.StoreSection, "View vouchers",
            }
            .Where(t => !_current!.Has(t)).ToList();
        _checks.Check(missing.Count == 0, () => $"Rewards does not show {string.Join(", ", missing)} (evidence {Evidence("sections")})");
    }

    [Then("^each section should open its screen and back should return to Rewards$")]
    public void ThenEachSectionOpens()
    {
        foreach (var (section, screens) in Sections)
        {
            var landing = OpenLanding();
            var label = section == R.StoreSection ? R.StoreSectionIn(landing) ?? section : section;
            if (!R.TapText(label, landing))
            {
                continue; // reported by the content check
            }

            var opened = R.WaitForAny(12, screens);
            _checks.Check(opened is not null,
                () => $"\"{section}\" did not open {string.Join(" / ", screens)} (evidence {Evidence("section_" + section.Replace(' ', '_'))})");
            _checks.Check(BackFrom(opened?.Screen ?? RewardsScreen.Unknown, RewardsScreen.Landing) is not null,
                () => $"Back from \"{section}\" did not return to Rewards (evidence {Evidence("section_back")})");
        }
    }

    [Then("^back should return to Rewards$")]
    public void ThenBackToRewards()
    {
        _checks.Check(BackFrom(_current?.Screen ?? RewardsScreen.Unknown, RewardsScreen.Landing) is not null,
            () => $"Back did not return to Rewards (evidence {Evidence("back_rewards")})");
    }

    // ---------- Refresh ----------

    [Then("^the phone's back button from \"(Token history|View prize draw)\" should show the Rewards landing page$")]
    public void ThenPhoneBack(string section)
    {
        var opened = OpenFromLanding(section, RewardsScreen.TokensHistory, RewardsScreen.PrizeDraw);
        Require(opened is not null, () => $"\"{section}\" did not open (evidence {Evidence("phone_back_open")})");
        StepHelpers.SafeBack();
        var landing = R.WaitFor(RewardsScreen.Landing, 8);
        _checks.Check(landing is not null,
            () => $"The phone's back button from \"{section}\" showed [{string.Join(" | ", R.Read().Texts)}] instead of the Rewards landing page (evidence {Evidence("phone_back")})");
        if (landing is null)
        {
            GoHome();
        }
    }

    [When("^user wins tokens on a scratchcard and goes back to Rewards$")]
    public void WhenWinAndBack()
    {
        _balanceBefore = RewardsPage.Balance(OpenLanding()) ?? -1;
        var list = OpenFromLanding("Check now", RewardsScreen.Scratchcards);
        Require(list is not null, () => $"\"Check now\" did not show scratchcards (evidence {Evidence("check_now")})");
        var result = ScratchCard(prize => prize > 0, list!);
        _won = RewardsPage.ResultTokens(result) ?? 0;
        _current = BackTo(RewardsScreen.Landing, 3);
        Require(_current is not null, () => $"Back from the scratchcard did not return to Rewards (evidence {Evidence("scratch_back")})");
    }

    [Then("^Rewards should still show the old balance$")]
    public void ThenOldBalance()
    {
        var balance = RewardsPage.Balance(_current!);
        _checks.Check(balance == _balanceBefore,
            () => $"Rewards shows {balance} tokens right after winning {_won}, expected the old {_balanceBefore} until refreshed");
    }

    [When("^user taps the refresh icon on Rewards$")]
    public void WhenRefresh()
    {
        Require(R.TapRefresh(R.Read()), () => $"Rewards has no balance to refresh (evidence {Evidence("refresh")})");
    }

    [Then("^Rewards should show the old balance plus the tokens won, the same as Home$")]
    public void ThenRefreshedBalance()
    {
        var expected = _balanceBefore + _won;
        var landing = R.WaitFor(s => RewardsPage.Balance(s) == expected, 10) ?? R.Read();
        _checks.Check(RewardsPage.Balance(landing) == expected,
            () => $"After refresh Rewards shows {RewardsPage.Balance(landing)} tokens instead of {expected} (evidence {Evidence("refreshed")})");
        var home = GoHome();

        // Home shows the new balance a moment after it is shown again (the lean iOS reads are fast enough to see the old one).
        if (R.HomeBalance(home) != expected)
        {
            home = R.WaitFor(s => R.HomeBalance(s) == expected, 10) ?? home;
        }

        _checks.Check(R.HomeBalance(home) == expected, () => $"Home shows {R.HomeBalance(home)} tokens instead of {expected}");
    }

    // ---------- New account ----------

    [Given("^a new account is registered and on Home$")]
    public void GivenNewAccount()
    {
        NUnit.Framework.Assert.That(string.IsNullOrEmpty(TestHost.GmailAddress), NUnit.Framework.Is.False,
            "Missing GMAIL_ADDRESS in .env: new accounts are Gmail aliases");
        GoHome(require: false);

        AccountFlows.RegisterFreshAccount("rw", "Rewards*Pass1", account => _newAccount = account);
        _account = (_newAccount!.Email, _newAccount.Password);
        _current = R.WaitFor(s => R.HomeBalance(s) is not null, 15) ?? R.Read();
    }

    [Then("^Home should show 100 tokens, \"You need 3100 tokens for your next voucher\" and \"You have a scratchcard\"$")]
    public void ThenNewHome()
    {
        var home = _current!;
        _checks.Check(R.HomeBalance(home) == 100, () => $"A new account's Home shows {R.HomeBalance(home)} tokens instead of 100");
        _checks.Check(R.HomeBalanceMessage(home) == "You need 3100 tokens for your next voucher",
            () => $"A new account's Home says \"{R.HomeBalanceMessage(home)}\"");
        _checks.Check(R.HomeScratchButton(home) == "You have a scratchcard",
            () => $"A new account's scratchcard button says \"{R.HomeScratchButton(home)}\" (evidence {Evidence("new_home")})");
    }

    [When("^user opens Rewards for the first time$")]
    public void WhenOpenRewardsFirstTime()
    {
        R.TapHome(HomeEntry.Rewards, GoHome());

        // The landing page shows for a moment before the introduction opens over it.
        _current = R.WaitFor(RewardsScreen.Intro, 10) ?? R.Read();
        _introShown = _current.Screen == RewardsScreen.Intro;
    }

    [Then("^the \"Get rewards\" introduction should show \"Send receipts\", \"Answer surveys\", \"Unlock scratchcards\", \"Prize draws\" and \"Redeem for vouchers\"$")]
    public void ThenIntro()
    {
        Require(_introShown, () => $"The first Rewards visit showed {_current?.Screen.ToString() ?? "nothing"} instead of \"Get rewards\" (evidence {Evidence("no_intro")})");
        var missing = new[] { "Get rewards", "Send receipts", "Answer surveys", "Unlock scratchcards", "Prize draws", "Redeem for vouchers" }
            .Where(t => !_current!.Has(t)).ToList();
        _checks.Check(missing.Count == 0, () => $"The introduction does not show {string.Join(", ", missing)} (evidence {Evidence("intro")})");
    }

    [Then("^back should show the Rewards landing page with 100 tokens and \"You need 3100 tokens for your next voucher\"$")]
    public void ThenIntroBack()
    {
        var landing = BackFrom(RewardsScreen.Intro, RewardsScreen.Landing);
        Require(landing is not null, () => $"Back from the introduction did not show Rewards (evidence {Evidence("intro_back")})");
        _checks.Check(RewardsPage.Balance(landing!) == 100, () => $"Rewards shows {RewardsPage.Balance(landing!)} tokens instead of 100");
        _checks.Check(RewardsPage.BalanceMessage(landing!) == "You need 3100 tokens for your next voucher",
            () => $"Rewards says \"{RewardsPage.BalanceMessage(landing!)}\"");
    }

    [Then("^opening Rewards again should not show the introduction$")]
    public void ThenNoIntroAgain()
    {
        R.TapHome(HomeEntry.Rewards, GoHome());
        R.WaitFor(RewardsScreen.Landing, 12);

        // The introduction would open a moment after the landing page.
        var intro = R.WaitFor(RewardsScreen.Intro, 4);
        _checks.Check(intro is null, () => $"The second Rewards visit showed the introduction again (evidence {Evidence("intro_again")})");
        if (intro is not null)
        {
            BackFrom(RewardsScreen.Intro, RewardsScreen.Landing);
        }
    }

    [Then("^Tokens history should show only \"Registration Bonus\" \"Welcome to Shoppix\" \"\\+100 tokens\" with a balance of 100$")]
    public void ThenNewHistory()
    {
        var history = OpenFromLanding("Token history", RewardsScreen.TokensHistory);
        Require(history is not null, () => $"Tokens history did not open (evidence {Evidence("new_history")})");
        history = R.WaitFor(s => RewardsPage.HistoryEntries(s).Count > 0, 8) ?? history!;
        var entries = RewardsPage.HistoryEntries(history);
        var expected = new RewardsPage.HistoryEntry("Registration Bonus", "Welcome to Shoppix", Today, 100, 100, true);
        _checks.Check(entries.Count == 1 && entries[0] == expected,
            () => $"A new account's Tokens history shows [{string.Join("; ", entries)}] instead of only {expected} (evidence {Evidence("new_history_entries")})");
        R.Back();
    }

    [When("^user scratches the welcome scratchcard$")]
    public void WhenScratchWelcome()
    {
        var list = OpenFromLanding("Check now", RewardsScreen.Scratchcards);
        Require(list is not null, () => $"\"Check now\" did not show the welcome scratchcard (evidence {Evidence("welcome_card")})");
        _current = ScratchCard(_ => true, list!);
        _won = RewardsPage.ResultTokens(_current) ?? -1;
    }

    [Then("^the card should show \"You won!\" and the tokens won$")]
    public void ThenWelcomeWon()
    {
        _checks.Check(_current!.Has("You won!") && _won > 0 && _won == _prize,
            () => $"The welcome scratchcard result shows [{string.Join(" | ", _current!.Texts)}], prize was {_prize} (evidence {Evidence("welcome_result")})");
    }

    [Then("^Home should show 100 tokens plus the tokens won, the matching \"You need N tokens for your next voucher\" and no scratchcard button$")]
    public void ThenNewHomeAfterWin()
    {
        var expected = 100 + _won;

        // After scratching, the app shows the card result: go Home first instead of waiting there for a Home balance
        // (a 10 s wait for nothing, run sanity_and1).
        var current = R.Read();
        var home = current.Screen == RewardsScreen.Home ? current : GoHome();
        if (R.HomeBalance(home) != expected)
        {
            home = R.WaitFor(s => R.HomeBalance(s) == expected, 10) ?? home;
        }

        _checks.Check(R.HomeBalance(home) == expected, () => $"Home shows {R.HomeBalance(home)} tokens instead of {expected}");
        _checks.Check(R.HomeBalanceMessage(home) == R.ExpectedBalanceMessage(expected),
            () => $"Home says \"{R.HomeBalanceMessage(home)}\" instead of \"{R.ExpectedBalanceMessage(expected)}\"");
        _checks.Check(R.HomeScratchButton(home) is null,
            () => $"Home still shows \"{R.HomeScratchButton(home)}\" after the only scratchcard (evidence {Evidence("new_home_after")})");
    }

    [Then("^the new account is deleted$")]
    public void ThenDeleteNewAccount()
    {
        if (_newAccount is { } account)
        {
            _newAccount = null;
            DeleteNewAccount(account);
        }
    }
}
