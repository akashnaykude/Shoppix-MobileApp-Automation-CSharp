using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Challenge;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Challenge;

/// <summary>Home: its parts top to bottom, its links, the pull to refresh and a new account's Home after the tutorial.</summary>
public sealed partial class HomeChallengeSteps
{
    private static readonly string[] Tabs = { "Home", "History", "Receipt", "Online", "Surveys" };

    private static readonly string[] InfoTitles = { "Your voucher is ready!", "Your PayPal voucher is on its way!", "Shoppix Online", "Receipt approved!" };

    // Reads of Home from its top to its bottom (one walk per scenario).
    private List<HcSnapshot>? _homeReads;

    private List<HcSnapshot> HomeReads => _homeReads ??= WalkHome();

    /// <summary>Reads Home from its top down to "Remember to snap..." (or until a scroll changes nothing), then back to the top.</summary>
    private List<HcSnapshot> WalkHome()
    {
        var c = C;
        var reads = new List<HcSnapshot> { HomeTop() };
        for (var i = 0; i < 12; i++)
        {
            var last = reads[^1];
            if (Remember(last) is { } remember && c.OnScreen(remember))
            {
                break;
            }

            c.ScrollContent();
            var s = c.ReadStill(3);
            if (s.Texts.SequenceEqual(last.Texts) && s.Nodes.Select(n => n.Y1).SequenceEqual(last.Nodes.Select(n => n.Y1)))
            {
                break;
            }

            reads.Add(s);
        }

        Console.WriteLine($"Home walked in {reads.Count} reads");
        c.ScrollToTop();
        // Home was just read: no long load wait here. After the automation's slow drags back up, a short Home (no Weekly
        // challenge card) can leave the token card collapsed under the header, balance hidden (Realme and S23, 29/12/2026).
        // NOT a defect: the user could not reproduce it by hand (29/12/2026); it comes from the test's scroll, not the app.
        _current = HomeLoaded(2);
        if (c.TokenCard(_current).Balance is null && C.HomePart("token card", _current) is not null)
        {
            Console.WriteLine("Note: the token card is collapsed after the test's scroll back up (test scroll, not an app defect)");
        }

        return reads;
    }

    /// <summary>The "Remember to snap..." card once laid out (iOS keeps cells not shown yet at a placeholder frame at x 0).</summary>
    private static RcNode? Remember(HcSnapshot s) =>
        s.Nodes.FirstOrDefault(n => ChallengePage.Norm(n.Label) == ChallengePage.RememberCard && n.X1 > 5);

    private IEnumerable<string> HomeTexts => HomeReads.SelectMany(s => s.Texts).Distinct();

    private List<InfoCard> HomeInfoCards() => HomeReads.SelectMany(s => C.InfoCards(s))
        .GroupBy(card => card.Title).Select(g => g.OrderByDescending(card => (card.Text is null ? 0 : 1) + (card.Button is null ? 0 : 1)).First()).ToList();

    // ---------- Home screen ----------

    [Then("^Home should show the bell, \"Rewards\" and the menu at the top and the tabs \"Home\", \"History\", \"Receipt\", \"Online\" and \"Surveys\"$")]
    public void ThenHeaderAndTabs()
    {
        var c = C;
        var s = HomeReads[0];
        var missing = new[] { "bell", "Rewards", "menu" }.Where(p => c.HomePart(p, s) is null).ToList();
        if (!Ios && c.HomePart("logo", s) is null)
        {
            missing.Add("shoppix logo");
        }

        Check(missing.Count == 0, () => $"Home's header lacks {Join(missing)} (evidence {Evidence("header")})");
        var (_, h) = c.ScreenSize();
        var tabs = Tabs.Where(t => !s.Nodes.Any(n => ChallengePage.Norm(n.Label) == t && n.CenterY > h * 8 / 10)).ToList();
        Check(tabs.Count == 0, () => $"Home's tabs lack {Join(tabs)} (evidence {Evidence("tabs")})");
        var bell = c.BellCount(s);
        Console.WriteLine($"Bell: {(bell is null ? "no unread count" : bell + " unread")}");
    }

    [Then("^the Weekly challenge card should show \"Weekly challenge\", a message of the challenge and \"View challenge\"$")]
    public void ThenHomeChallengeCard()
    {
        var card = ChallengePage.HomeChallengeCard(HomeReads[0]);
        Require(card is not null, () => $"Home shows no Weekly challenge card (evidence {Evidence("no_card")})");
        var expected = new[] { (false, false), (false, true), (true, false), (true, true) }.Select(k => ChallengePage.ExpectedHomeMessage(k.Item1, k.Item2)).ToList();
        Console.WriteLine($"Weekly challenge card: \"{card!.Value.Title}\" / \"{card.Value.Text}\"");
        Check(expected.Any(e => e.Title == card.Value.Title && e.Text == card.Value.Text),
            () => $"The Weekly challenge card says \"{card.Value.Title}\" / \"{card.Value.Text}\", none of the known messages (evidence {Evidence("card_message")})");
    }

    [Then("^the token card should show the balance and the next-voucher message of that balance$")]
    public void ThenTokenCard()
    {
        var c = C;
        var s = HomeReads[0];
        var (balance, message) = c.TokenCard(s);
        Require(balance is not null, () => $"Home's token card shows no balance (evidence {Evidence("token_card")})");
        var expected = ChallengePage.ExpectedBalanceMessage(balance!.Value);

        // iOS writes "You're eligible for a voucher" without "!" (Rewards known defect).
        var iosNoBang = Ios && message + "!" == expected;
        Check(message == expected || iosNoBang, () => $"The token card says \"{message}\" for {balance} tokens, expected \"{expected}\" (evidence {Evidence("token_message")})");
        if (!Ios && c.HomePart("progress", s) is { } progress && double.TryParse(progress.Text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
        {
            // The bar is in thousandths of the cheapest voucher (3,200 tokens), full from there on (100 tokens: 30.0).
            var full = Math.Min(1000.0, balance.Value * 1000.0 / 3200);
            Check(Math.Abs(value - full) <= 15, () => $"The progress bar is at {value} for {balance} tokens, expected about {full:0} of 1000");
        }
    }

    [Then("^the scratchcard button should show the number of scratchcards$")]
    public void ThenScratchButton()
    {
        var button = C.HomePart("scratchcard button", HomeReads[0]);
        var text = button is null ? null : ChallengePage.Norm(button.Label);
        Console.WriteLine($"Scratchcard button: {text ?? "(none: no scratchcards)"}");
        Check(button is null || ChallengePage.ScratchButtonPattern.IsMatch(text!), () => $"The scratchcard button says \"{text}\" (evidence {Evidence("scratch_button")})");
    }

    [Then("^the passive banner should show \"([^\"]*)\" and \"([^\"]*)\"$")]
    public void ThenPassiveBanner(string title, string subtitle)
    {
        var texts = HomeTexts.ToList();
        if (!(texts.Contains(title) && texts.Contains(subtitle)))
        {
            // The banner can load after the Home walk (run fx1_L_home_wc: missing in the walk, shown in the evidence read).
            var late = C.WaitFor(x => x.Texts.Contains(title) && x.Texts.Contains(subtitle), 6);
            if (late is not null)
            {
                texts = late.Texts.ToList();
            }
        }

        Check(texts.Contains(title) && texts.Contains(subtitle),
            () => $"Home has no passive banner \"{title}\" / \"{subtitle}\" (evidence {Evidence("passive")})");
    }

    [Then("^the banner should have (\\d+) slides$")]
    public void ThenBannerSlides(int slides)
    {
        var c = C;
        var counts = HomeReads.Select(s => c.BannerSlides(s)).Where(n => n is not null).ToList();
        Check(counts.Count > 0, () => $"Home shows no banner (evidence {Evidence("no_banner")})");
        Check(counts.Count == 0 || counts.Max() == slides, () => $"The banner has {counts.Max()} slides instead of {slides}");
    }

    [Then("^every info card should show its title, its text and its button$")]
    public void ThenInfoCards()
    {
        var cards = HomeInfoCards();
        Console.WriteLine("Info cards: " + Join(cards.Select(card => $"\"{card.Title}\" [{(card.Button is null ? "no button" : ChallengePage.Norm(card.Button.Label))}]")));
        Check(cards.Count > 0, () => $"Home shows no info card (evidence {Evidence("no_info_cards")})");
        foreach (var card in cards)
        {
            // Nulink cards are named after the store ("Marks & Spencer connection not established", run rr2_L_home_wc).
            Check(card.Title is not null && (InfoTitles.Any(t => card.Title.StartsWith(t, StringComparison.Ordinal)) ||
                                             card.Title.EndsWith(" connection not established", StringComparison.Ordinal) ||
                                             card.Title.EndsWith(" account is now connected!", StringComparison.Ordinal)),
                () => $"Unknown info card title \"{card.Title}\"");
            Check(!string.IsNullOrEmpty(card.Text), () => $"The info card \"{card.Title}\" has no text");
            Check(card.Button is not null, () => $"The info card \"{card.Title}\" has no button");
            if (card.Title == "Receipt approved!")
            {
                CheckReceiptCard(card);
            }
        }
    }

    /// <summary>"Receipt approved!": date of purchase, store and total, and a token summary that adds up.</summary>
    private void CheckReceiptCard(InfoCard card)
    {
        var texts = card.Texts;
        Console.WriteLine("Receipt approved card: " + Join(texts));
        Check(texts.Contains("Date of purchase") && texts.Any(t => ReceiptsPage.Date.IsMatch(t)) && texts.Any(t => ReceiptsPage.Money.IsMatch(t)),
            () => $"\"Receipt approved!\" lacks the date of purchase or the total: [{Join(texts)}] (evidence {Evidence("receipt_card")})");
        var tokens = texts.Select(t => System.Text.RegularExpressions.Regex.Match(t, @"^\+(\d+) tokens$")).Where(m => m.Success)
            .Select(m => int.Parse(m.Groups[1].Value)).ToList();
        // Every row (Receipt approved, Time bonus, and e.g. Completed survey) adds up to the last one, Total.
        Check(texts.Contains("Receipt approved") && texts.Contains("Time bonus") && texts.Contains("Total") && tokens.Count >= 3 &&
              tokens.Take(tokens.Count - 1).Sum() == tokens[^1],
            () => $"\"Receipt approved!\" token summary does not add up: [{Join(texts)}]");
    }

    [Then("^the \"Shoppix Online\" card should show the account's forward address, the same as Online$")]
    public void ThenOnlineCardAddress()
    {
        var card = HomeInfoCards().FirstOrDefault(x => x.Title == "Shoppix Online");
        var shown = card?.Text is null ? null : ChallengePage.AddressIn(new[] { card.Text });
        Check(shown is not null, () => $"The \"Shoppix Online\" card shows no forward address (\"{card?.Text}\"; evidence {Evidence("online_card")})");
        var online = OnlineAddress();
        Check(shown == online, () => $"The \"Shoppix Online\" card shows {shown}, Online shows {online}");
        _homeAddress = online ?? shown;
    }

    /// <summary>The address Online shows (Online tab, its first-visit introduction closed), then Home again.</summary>
    private string? OnlineAddress()
    {
        var c = C;
        c.R.TapTab("Online", c.R.Read());
        var s = Wait("Online", 12, HcScreen.Online);
        if (s.Raw.Screen == ReceiptScreen.OnlineIntro)
        {
            c.Back(s);
            s = c.WaitFor(x => x.Raw.Screen == ReceiptScreen.Online, 8) ?? c.Read();
        }

        s = c.WaitFor(x => ChallengePage.Address(x) is not null, 6) ?? s;
        var address = ChallengePage.Address(s) is { } node ? ChallengePage.Norm(node.Label) : null;
        c.R.TapTab("Home", s.Raw);
        HomeLoaded();
        return address;
    }

    [Then("^Home should end with \"([^\"]*)\"$")]
    public void ThenHomeEnds(string last)
    {
        var bottom = HomeReads[^1];
        Check(Remember(bottom) is not null && last == ChallengePage.RememberCard, () => $"Home does not end with \"{last}\" (last read: {Join(bottom.Texts.TakeLast(6))}; evidence {Evidence("home_end")})");
    }

    // ---------- Home links ----------

    private static readonly Dictionary<string, HcScreen[]> LinkScreens = new()
    {
        ["Notifications"] = new[] { HcScreen.Notifications },
        ["Rewards"] = new[] { HcScreen.Rewards, HcScreen.RewardsIntro },
        ["Menu"] = new[] { HcScreen.Menu },
        ["Weekly challenge"] = new[] { HcScreen.Challenge, HcScreen.Guide },
        ["Tokens history"] = new[] { HcScreen.TokensHistory },
        ["Scratchcards"] = new[] { HcScreen.Scratchcards },
        ["Prize draw"] = new[] { HcScreen.PrizeDraw },
        ["Shelves"] = new[] { HcScreen.Shelves },
        ["Voucher details"] = new[] { HcScreen.VoucherDetails },
        ["Receipt details"] = new[] { HcScreen.ReceiptDetails },
        ["Online"] = new[] { HcScreen.Online },
        ["History"] = new[] { HcScreen.History },
        ["Camera"] = new[] { HcScreen.Camera },
        ["Surveys"] = new[] { HcScreen.Surveys },
    };

    [Then("^each part of Home should open its screen and back should return to Home:$")]
    public void ThenLinks(Table table)
    {
        var notShown = new List<string>();
        foreach (var row in table.Rows)
        {
            var part = row["Part"];
            var screen = row["Screen"];
            var target = FindOnHome(part);
            if (target is null)
            {
                notShown.Add(part);
                Console.WriteLine($"{part}: not on this account's Home");
                continue;
            }

            target();
            var expected = LinkScreens[screen];
            var opened = C.WaitFor(s => expected.Contains(s.Screen), 12);
            Check(opened is not null, () => $"{part} opened {C.Read().Screen} instead of {screen} (evidence {Evidence("link_" + part.Replace(' ', '_'))})");
            if (opened?.Screen == HcScreen.Guide || part == "View challenge")
            {
                _guideSeenFor = AccountFlows.LoggedInEmail;
            }

            var path = BackToHome(part.EndsWith(" tab", StringComparison.Ordinal));
            Console.WriteLine($"{part} -> {opened?.Screen.ToString() ?? "?"}; back: {path}");
            Check(path.EndsWith("Home", StringComparison.Ordinal), () => $"Back from {screen} did not return to Home ({path}; evidence {Evidence("back_" + part.Replace(' ', '_'))})");
            if (!Ios && opened?.Screen == HcScreen.VoucherDetails && part is ("voucher ready card" or "PayPal voucher card"))
            {
                Check(path == "Vouchers > Home", () => $"Back from {part} followed {path}, expected Vouchers > Home");
            }
        }

        if (notShown.Count > 0)
        {
            Console.WriteLine($"Not shown on {_account.Email}'s Home (not checked): {Join(notShown)}");
        }
    }

    /// <summary>Back (or the Home tab for a tab) until Home; returns the screens passed, e.g. "Vouchers > Home".</summary>
    private string BackToHome(bool tab)
    {
        var c = C;
        var path = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            var s = c.Read();
            if (s.Screen == HcScreen.Home)
            {
                path.Add("Home");
                HomeLoaded(8);
                return string.Join(" > ", path);
            }

            if (i > 0)
            {
                path.Add(s.Screen.ToString());
            }

            if (s.Screen == HcScreen.Guide)
            {
                NoteGuideShown();
            }

            if ((tab || s.Screen is HcScreen.History or HcScreen.Online or HcScreen.Surveys) && HasHomeTab(s))
            {
                c.R.TapTab("Home", s.Raw);
            }
            else if (s.Screen == HcScreen.Camera)
            {
                GoHome();
            }
            else
            {
                c.Back(s);
            }

            c.WaitFor(x => x.Screen != s.Screen, 6);
        }

        GoHome(require: false);
        path.Add(c.Read().Screen + " (via GoHome)");
        return string.Join(" > ", path);
    }

    /// <summary>The tap that opens a part of Home (Home scrolled so it is on screen); null when Home does not show it.</summary>
    private Action? FindOnHome(string part)
    {
        var c = C;
        switch (part)
        {
            case "History tab" or "Receipt tab" or "Online tab" or "Surveys tab":
            {
                var tab = part[..^4];
                var s = HomeLoaded();
                return () => c.R.TapTab(tab, s.Raw);
            }
        }

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var s = attempt == 0 ? HomeLoaded() : null;
            if (attempt == 1)
            {
                c.ScrollToTop();
                s = HomeLoaded();
            }

            for (var i = 0; i < 10; i++)
            {
                var node = PartNode(part, s!);
                var header = part is "bell" or "Rewards" or "menu";
                if (node is not null && !header && c.OnScreen(node))
                {
                    // Home can still shift (the passive banner loads late and pushes the rest down: run hc_abs4 tapped
                    // it instead of the banner): the part must stay where it is for a moment.
                    Thread.Sleep(400);
                    var again = c.Read();
                    var moved = PartNode(part, again);
                    if (moved is null || moved.Y1 != node.Y1)
                    {
                        s = again;
                        node = moved;
                    }
                }

                if (node is not null && (header || c.OnScreen(node)))
                {
                    if (part.StartsWith("banner slide ", StringComparison.Ordinal))
                    {
                        var number = int.Parse(part[^1..]);
                        c.ShowBannerSlide(number, s!);
                        // A swipe on the banner can move the list a little: the banner is found again where it is now.
                        var banner = c.HomePart("banner", c.ScrollUntil(x => c.HomePart("banner", x))) ?? node;
                        return () => c.TapAt(banner.CenterX, banner.CenterY);
                    }

                    var tapped = node;
                    return () => c.Tap(tapped);
                }

                if (Remember(s!) is { } end && c.OnScreen(end) && node is null)
                {
                    break;
                }

                c.ScrollContent();
                s = c.ReadStill(3);
            }

            Console.WriteLine($"{part} not found (attempt {attempt + 1}); info cards in the last read: " +
                              Join(c.InfoCards(s!).Select(x => $"\"{x.Title}\" [{x.Button?.Label}]")));
        }

        return null;
    }

    private static RcNode? PartNode(string part, HcSnapshot s)
    {
        var c = C;
        switch (part)
        {
            case "bell" or "Rewards" or "menu" or "token card" or "scratchcard button":
                return c.HomePart(part, s);
            case "View challenge":
                return s.Node("View challenge");
            case "banner slide 1" or "banner slide 2" or "banner slide 3":
                return c.HomePart("banner", s);
        }

        var title = part switch
        {
            "voucher ready card" => "Your voucher is ready!",
            "PayPal voucher card" => "Your PayPal voucher is on its way!",
            "receipt approved card" => "Receipt approved!",
            _ => "Shoppix Online",
        };
        return c.InfoCards(s).FirstOrDefault(card => card.Title?.StartsWith(title, StringComparison.Ordinal) == true)?.Button;
    }

    [Then("^tapping the Weekly challenge card outside \"View challenge\" and the \"Remember to snap\" card should keep Home$")]
    public void ThenDeadAreas()
    {
        var c = C;
        var s = HomeTop();
        var view = s.Node("View challenge");
        if (view is null)
        {
            Console.WriteLine("No Weekly challenge card on this Home");
        }
        else
        {
            var (w, _) = c.ScreenSize();
            // The picture right of the texts, above "View challenge".
            c.TapAt(w * 3 / 4, view.Y1 - (view.Height * 2));
            Thread.Sleep(1500);
            var after = c.Read();
            Check(after.Screen == HcScreen.Home, () => $"Tapping the Weekly challenge card picture opened {after.Screen} (evidence {Evidence("card_tap")})");
            if (after.Screen != HcScreen.Home)
            {
                GoHome();
            }
        }

        for (var i = 0; i < 10 && (Remember(s) is not { } r || !c.OnScreen(r)); i++)
        {
            c.ScrollContent();
            s = c.ReadStill(3);
        }

        var card = Remember(s);
        Check(card is not null, () => $"Home has no \"{ChallengePage.RememberCard}\" card (evidence {Evidence("no_remember")})");
        if (card is not null)
        {
            c.Tap(card);
            Thread.Sleep(1500);
            var after = c.Read();
            Check(after.Screen == HcScreen.Home, () => $"Tapping \"{ChallengePage.RememberCard}\" opened {after.Screen} (evidence {Evidence("remember_tap")})");
        }

        GoHome();
        c.ScrollToTop();
    }

    // ---------- Refresh ----------

    private int _tokensGiven;

    [When("^(\\d+) tokens are given to the account through Manage Shoppix$")]
    public void WhenTokensGiven(int tokens)
    {
        _homeBalance = C.TokenCard(HomeTop()).Balance;
        Require(_homeBalance is not null, () => $"Home shows no balance (evidence {Evidence("no_balance")})");
        RewardsData.AddTokens(_account.Email, tokens);
        _tokensGiven = tokens;
    }

    [When("^user pulls Home down$")]
    public void WhenPullsHome()
    {
        var c = C;
        c.PullDown();
        var expected = _homeBalance + _tokensGiven;
        _current = c.WaitFor(s => s.Screen == HcScreen.Home && c.TokenCard(s).Balance == expected, 10);
        if (_current is null)
        {
            // The tokens can land a moment after the pull: once more.
            Console.WriteLine("Home pulled down again (the balance had not changed)");
            c.PullDown();
            _current = c.WaitFor(s => s.Screen == HcScreen.Home && c.TokenCard(s).Balance == expected, 10) ?? c.Read();
        }
    }

    [Then("^the token card should show (\\d+) tokens more$")]
    public void ThenTokensMore(int tokens)
    {
        var shown = C.TokenCard(Current).Balance;
        Check(shown == _homeBalance + tokens, () => $"Home shows {shown} tokens after the pull, expected {_homeBalance} + {tokens} (evidence {Evidence("refresh")})");
    }

    // ---------- New account ----------

    [Given("^a new account is registered$")]
    public void GivenNewAccount()
    {
        NUnit.Framework.Assert.That(string.IsNullOrEmpty(TestHost.GmailAddress), NUnit.Framework.Is.False,
            "Missing GMAIL_ADDRESS in .env: new accounts are Gmail aliases");
        GoHome(require: false);
        AccountFlows.StopAtTutorial = true;
        try
        {
            var account = AccountFlows.RegisterFreshAccount("hm", "Home*Pass1", a => _newAccount = a);
            _account = (account.Email, account.Password);
        }
        finally
        {
            AccountFlows.StopAtTutorial = false;
        }

        _guideSeenFor = null;
        _current = C.Read();
    }

    [Then("^the onboarding tutorial should show \"([^\"]*)\", \"([^\"]*)\" and \"([^\"]*)\" on its first page$")]
    public void ThenTutorial(string title, string skip, string next)
    {
        var s = C.WaitFor(x => x.Screen is HcScreen.Tutorial or HcScreen.Home, 10) ?? C.Read();
        _current = s;
        ScenarioEvidence.AttachScreen("1. Onboarding tutorial after the registration");
        Check(s.Screen == HcScreen.Tutorial, () => $"The registration showed {s.Screen} instead of the onboarding tutorial (evidence {Evidence("no_tutorial")})");
        var missing = new[] { title, skip, next }.Where(t => !s.Has(t)).ToList();
        Check(s.Screen != HcScreen.Tutorial || missing.Count == 0, () => $"The tutorial's first page lacks {Join(missing)} (evidence {Evidence("tutorial")})");
    }

    [When("^user skips the tutorial$")]
    public void WhenSkipsTutorial()
    {
        var s = Current;
        if (s.Screen == HcScreen.Tutorial)
        {
            Require(C.TapText("Skip", s), () => $"The tutorial has no Skip (evidence {Evidence("no_skip")})");
        }

        Require(AccountFlows.WaitForHome(25), () => $"Home was not shown after Skip (evidence {Evidence("skip_home")})");
        _current = HomeLoaded(15);
        _homeReads = null;
    }

    [Then("^Home should show 100 tokens, \"You need 3100 tokens for your next voucher\" and \"You have a scratchcard\"$")]
    public void ThenNewHome()
    {
        var c = C;
        var s = HomeReads[0];
        var (balance, message) = c.TokenCard(s);
        Check(balance == 100, () => $"A new account's Home shows {balance} tokens instead of 100 (evidence {Evidence("new_balance")})");
        Check(message == "You need 3100 tokens for your next voucher", () => $"A new account's Home says \"{message}\"");
        var button = c.HomePart("scratchcard button", s) is { } b ? ChallengePage.Norm(b.Label) : null;
        Check(button == "You have a scratchcard", () => $"A new account's scratchcard button says \"{button}\" (evidence {Evidence("new_scratch")})");
    }

    [Then("^Home should show no voucher card and no unread count on the bell$")]
    public void ThenNewHomeHasNot()
    {
        var c = C;
        if (HomeReads.Any(s => ChallengePage.HomeChallengeCard(s) is not null))
        {
            ScenarioEvidence.AttachScreen("New account's Weekly challenge card");
            Console.WriteLine("The new account's Home shows the Weekly challenge card");
        }

        var vouchers = HomeInfoCards().Where(card => card.Title is { } t && InfoTitles.Take(2).Any(v => t.StartsWith(v, StringComparison.Ordinal)))
            .Select(card => card.Title!).ToList();
        Check(vouchers.Count == 0, () => $"A new account's Home shows {Join(vouchers.Select(v => $"\"{v}\""))}");
        var bell = c.BellCount(HomeReads[0]);
        Check(bell is null, () => $"A new account's bell shows {bell} unread (evidence {Evidence("new_bell")})");
        Console.WriteLine($"New account's Home: passive banner {(HomeTexts.Contains("Inbox connection receipt submission") ? "shown" : "not shown")}");
    }

    [Then("^the new account is deleted$")]
    public void ThenDeleteNewAccount()
    {
        if (_newAccount is { } account)
        {
            DeleteNewAccount(account);
            _newAccount = null;
        }
    }
}
