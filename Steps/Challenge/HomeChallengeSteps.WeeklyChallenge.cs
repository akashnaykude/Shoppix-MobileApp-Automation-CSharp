using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Challenge;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Challenge;

/// <summary>Weekly challenge: guide, week header, cards, forward address, paper and email receipts, earlier cards.</summary>
public sealed partial class HomeChallengeSteps
{
    private List<ChallengeCard> _cards = new();
    private List<ChallengeCard> _cardsBefore = new();
    private List<HcSnapshot> _challengeReads = new();
    private List<EarlierCard> _earlierBefore = new();
    private string? _challengeAddress;
    private DateTime? _sentAt;
    private bool _cameraTipsSeen;

    private bool _scratched;
    private int? _won;
    private int? _balanceBeforeScratch;

    private ChallengeCard? Card(string section, string kind) => _cards.FirstOrDefault(c => c.Section == section && c.Kind == kind);

    private static bool Unlocked(ChallengeCard? instant) => instant?.State is CardState.Ready or CardState.Claimed;

    /// <summary>
    /// Reads the challenge from its top to "Snap receipt" (the paper section is laid out only once scrolled to) and parses
    /// the four cards from the reads that show their section. Leaves the challenge scrolled to its bottom.
    /// </summary>
    private List<ChallengeCard> ReadChallenge()
    {
        var c = C;
        var s = c.WaitFor(x => x.Screen == HcScreen.Challenge && x.Has("Submit receipts. Get 2 scratchcards."), 8) ?? Wait("The challenge", 6, HcScreen.Challenge);
        var reads = new List<HcSnapshot> { s };
        for (var i = 0; i < 4 && !(s.Node("Snap receipt") is { } snap && c.OnScreen(snap) && s.Has(ChallengePage.PaperHeader)); i++)
        {
            c.ScrollContent();
            s = c.Read();
            reads.Add(s);
        }

        _challengeReads = reads;
        _current = s;
        var cards = new Dictionary<(string, string), ChallengeCard>();
        foreach (var card in reads.SelectMany(r => c.Cards(r)))
        {
            var key = (card.Section, card.Kind);
            if (!cards.TryGetValue(key, out var known) || known.State == CardState.Unknown)
            {
                cards[key] = card;
            }
        }

        _cards = cards.Values.OrderBy(x => x.Section).ThenBy(x => x.Kind).ToList();
        Console.WriteLine("Challenge cards: " + Join(_cards.Select(x => x.ToString())));
        return _cards;
    }

    private IEnumerable<string> ChallengeTexts => _challengeReads.SelectMany(r => r.Texts).Distinct();

    /// <summary>The challenge scrolled so <paramref name="node"/>'s text is on screen; the read that shows it.</summary>
    private HcSnapshot ScrollChallengeTo(Func<HcSnapshot, RcNode?> node, bool up = false)
    {
        var c = C;
        if (c.Read().Screen != HcScreen.Challenge)
        {
            OpenChallenge();
        }

        var s = c.ScrollUntil(node, up);
        _current = s;
        return s;
    }

    // ---------- Guide ----------

    /// <summary>
    /// Logs in with the challenge account right after another account (the rewards Empty account): the guide shows on the
    /// first open after an account change, not after the same account logs in again (discovery 20/12/2026, run hc_and2).
    /// </summary>
    [Given("^user logs in with the challenge account after another account$")]
    public void GivenLogsInAfterAnother()
    {
        _account = ChallengeAccounts.Load();
        GoHome(require: false);
        if (AccountFlows.LoggedInEmail is null || string.Equals(AccountFlows.LoggedInEmail, _account.Email, StringComparison.OrdinalIgnoreCase))
        {
            var other = RewardsAccounts.Load(RewardsAccountKind.Empty);
            AccountFlows.LoginAs(other.Email, other.Password);
            Console.WriteLine($"Logged in with {other.Email} first");
        }

        _guideSeenFor = null;
        AccountFlows.LoginAs(_account.Email, _account.Password);
        _homeBalance = C.TokenCard(HomeTop()).Balance;
    }

    [When("^user taps \"View challenge\" on Home$")]
    public void WhenTapsViewChallenge()
    {
        var home = HomeTop();
        var view = home.Node("View challenge");
        Require(view is not null, () => $"Home shows no \"View challenge\" (evidence {Evidence("no_view")})");
        C.Tap(view!);
        _current = ChallengeOrGuide();
    }

    private List<string>? _guideTexts;

    /// <summary>The texts of the whole guide (its top and, scrolled, its bottom with "Start the challenge").</summary>
    private List<string> GuideTexts()
    {
        if (_guideTexts is not null)
        {
            return _guideTexts;
        }

        var c = C;
        var s = Wait("The guide", 8, HcScreen.Guide);
        var texts = new List<string>(s.Texts);
        s = c.ScrollUntil(x => x.Node("Start the challenge"));
        texts.AddRange(s.Texts);

        _current = s;
        _guideTexts = texts.Distinct().ToList();
        return _guideTexts;
    }

    [Then("^the guide should show \"([^\"]*)\", \"([^\"]*)\" and \"([^\"]*)\"$")]
    public void ThenGuideShows(string a, string b, string c)
    {
        var s = Current;
        if (s.Screen == HcScreen.Challenge && GuideShownThisInstall)
        {
            // The guide was seen earlier in this session; open it explicitly instead of assuming it appears again.
            Console.WriteLine("iOS: the guide was seen earlier in this session; opening it from the info icon");
            WhenTapsInfo();
            s = Wait("The guide", 8, HcScreen.Guide);
        }

        ScenarioEvidence.AttachScreen("1. Guide on the first open after another account");
        Check(s.Screen == HcScreen.Guide, () => $"The first \"View challenge\" after the login opened {s.Screen} instead of the guide (evidence {Evidence("no_guide")})");
        if (s.Screen != HcScreen.Guide)
        {
            return;
        }

        var texts = GuideTexts();
        var missing = new[] { a, b, c }.Where(t => !texts.Contains(ChallengePage.Norm(t))).ToList();
        Check(missing.Count == 0, () => $"The guide lacks {Join(missing)} (evidence {Evidence("guide_top")})");
    }

    private static readonly (string Title, string Text)[] GuideSteps =
    {
        ("Step 1: Snap or forward a receipt", "Take a photo of a paper receipt, or forward an email receipt to"),
        ("Step 2: Instant cards: scratch now", "Each receipt unlocks one card you can scratch right away."),
        ("Step 3: Weekly cards: scratch next week", "Each receipt also unlocks a bonus card that opens next Monday."),
        ("Step 4: Don't let them expire", "Scratchcards don't last forever! Scratch them by the end of the following week."),
    };

    [Then("^the guide should show its 4 steps with the account's forward address in step 1$")]
    public void ThenGuideSteps()
    {
        if (Current.Screen != HcScreen.Guide)
        {
            return;
        }

        var texts = GuideTexts();
        foreach (var (title, text) in GuideSteps)
        {
            Check(texts.Contains(title), () => $"The guide has no \"{title}\" (evidence {Evidence("guide_steps")})");
            Check(texts.Any(t => t.StartsWith(text, StringComparison.Ordinal)), () => $"The guide has no \"{text}\"");
        }

        var address = ChallengePage.AddressIn(texts);
        Check(address is not null, () => $"Step 1 of the guide shows no forward address (evidence {Evidence("guide_address")})");
        _challengeAddress ??= address;
        Console.WriteLine($"Guide address: {address}");
    }

    [Then("^the guide should end with \"([^\"]*)\", \"([^\"]*)\" and \"([^\"]*)\"$")]
    public void ThenGuideEnds(string a, string b, string c)
    {
        if (Current.Screen != HcScreen.Guide)
        {
            return;
        }

        var texts = GuideTexts();
        var missing = new[] { a, b, c }.Where(t => !texts.Contains(ChallengePage.Norm(t))).ToList();
        Check(missing.Count == 0, () => $"The guide lacks {Join(missing)} (evidence {Evidence("guide_end")})");
    }

    [When("^user taps \"Start the challenge\"$")]
    public void WhenStartChallenge()
    {
        var s = Current.Screen == HcScreen.Guide ? Current : C.Read();
        if (s.Screen == HcScreen.Guide)
        {
            _current = StartChallenge(s);
        }
    }

    [Then("^the challenge should be shown$")]
    public void ThenChallengeShown() => Wait("The challenge", 12, HcScreen.Challenge);

    [Then("^the challenge should be shown without the guide$")]
    public void ThenChallengeWithoutGuide()
    {
        var s = Current;
        Check(s.Screen == HcScreen.Challenge, () => $"The second \"View challenge\" opened {s.Screen} instead of the challenge (evidence {Evidence("guide_again")})");
        if (s.Screen == HcScreen.Guide)
        {
            StartChallenge(s);
        }
    }

    [When("^user taps the info icon of the challenge$")]
    public void WhenTapsInfo()
    {
        var c = C;
        var s = c.WaitFor(x => x.Screen == HcScreen.Challenge && c.InfoIcon(x) is not null, 8) ?? c.Read();
        var info = c.InfoIcon(s);
        Require(info is not null, () => $"The challenge has no info icon (evidence {Evidence("no_info")})");
        c.Tap(info!);
        _guideTexts = null;
        _current = c.WaitFor(x => x.Screen != HcScreen.Challenge, 8) ?? c.Read();
    }

    [Then("^the guide should be shown$")]
    public void ThenGuideShown()
    {
        Wait("The guide", 8, HcScreen.Guide);
        ScenarioEvidence.AttachScreen("2. Guide from the info icon");
    }

    // ---------- Challenge screen ----------

    [Then("^the challenge should show the title \"Weekly challenge\", back and the info icon$")]
    public void ThenTitleBackInfo()
    {
        var c = C;
        var s = c.WaitFor(x => x.Screen == HcScreen.Challenge && c.InfoIcon(x) is not null, 6) ?? Current;
        var (_, h) = c.ScreenSize();
        var title = s.Nodes.Any(n => ChallengePage.Norm(n.Label) == ChallengePage.Title && n.Y2 < h / 6);
        var back = s.Nodes.Any(n => (n.Desc == "Back" || n.Text == "Back") && n.Y2 < h / 6);
        Check(title, () => $"The challenge has no title \"Weekly challenge\" (evidence {Evidence("title")})");
        Check(back, () => $"The challenge has no back button (evidence {Evidence("back")})");
        Check(c.InfoIcon(s) is not null, () => $"The challenge has no info icon (evidence {Evidence("info")})");
        _current = s;
    }

    [Then("^the week header should show today's day, this week's Monday to Sunday and the days left until next Monday$")]
    public void ThenWeekHeader()
    {
        var (day, range, left) = ChallengePage.WeekHeader(_current!.Screen == HcScreen.Challenge ? _current : C.Read());
        Console.WriteLine($"Week header: {day} | {range} | {left}");
        var matched = false;
        string expectedText = "";
        foreach (var today in Todays())
        {
            var offset = ((int)today.DayOfWeek + 6) % 7;
            var monday = today.AddDays(-offset);
            var expectedDay = today.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
            var expectedRange = $"{monday.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)} - {monday.AddDays(6).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}";
            var days = 7 - offset;
            var expectedLeft = days == 1 ? "1 Day left" : $"{days} Days left";
            expectedText = $"{expectedDay} | {expectedRange} | {expectedLeft}";
            // Android writes "1 Days left" (known defect WC-01): accepted here.
            var leftOk = left == expectedLeft || (!Ios && days == 1 && left == "1 Days left");
            if (day == expectedDay && range == expectedRange && leftOk)
            {
                matched = true;
                if (left != expectedLeft)
                {
                    Console.WriteLine("Known defect WC-01 seen: \"1 Days left\"");
                }

                break;
            }
        }

        Check(matched, () => $"The week header shows \"{day} | {range} | {left}\", expected \"{expectedText}\" (evidence {Evidence("week")})");
    }

    [Then("^the challenge should show \"([^\"]*)\" and \"([^\"]*)\"$")]
    public void ThenChallengeTexts(string a, string b)
    {
        var s = Current;
        var missing = new[] { a, b }.Where(t => !s.Has(t)).ToList();
        Check(missing.Count == 0, () => $"The challenge lacks {Join(missing)} (evidence {Evidence("texts")})");
    }

    [Then("^the challenge should show \"Email receipt scratchcards:\" and \"Paper receipt scratchcards:\", each with an Instant and a Weekly card$")]
    public void ThenSections()
    {
        var cards = ReadChallenge();
        ScenarioEvidence.AttachScreen("1. The cards of this week");
        var texts = ChallengeTexts.ToList();
        Check(texts.Contains(ChallengePage.EmailHeader) && texts.Contains(ChallengePage.PaperHeader),
            () => $"The challenge lacks a section header (evidence {Evidence("sections")})");
        foreach (var section in new[] { "Email", "Paper" })
        {
            foreach (var kind in new[] { "Instant", "Weekly" })
            {
                Check(cards.Any(x => x.Section == section && x.Kind == kind), () => $"The {section} section has no {kind} card");
            }
        }

        // WC-06: the current iOS build says "award"; the strict expected copy is checked in the known-defect scenario.
        var word = Ios ? "award" : "reward";
        foreach (var card in cards.Where(x => x.State is CardState.Locked or CardState.Ready))
        {
            Check(card.Label == $"{card.Section} {word}" && card.Texts.Contains(card.Kind),
                () => $"{card} shows \"{card.Label}\" / [{Join(card.Texts)}], expected \"{card.Section} {word}\" and \"{card.Kind}\"");
        }
    }

    [Then("^the challenge should show the forward address with \"([^\"]*)\" and \"Snap receipt\"$")]
    public void ThenAddressTipSnap(string tip)
    {
        var texts = ChallengeTexts.ToList();
        _challengeAddress ??= texts.FirstOrDefault(t => ReceiptsPage.ForwardAddress.IsMatch(t));
        Check(texts.Any(t => ReceiptsPage.ForwardAddress.IsMatch(t)), () => $"The challenge shows no forward address (evidence {Evidence("address")})");
        Check(texts.Contains(tip), () => $"The challenge has no \"{tip}\"");
        Check(texts.Contains("Snap receipt"), () => $"The challenge has no \"Snap receipt\"");
    }

    [Then("^each card should show its state: locked, ready to scratch, \"Reward claimed\" with its tokens, or \"Available on Monday\"$")]
    public void ThenCardStates()
    {
        foreach (var card in _cards)
        {
            Check(card.State != CardState.Unknown, () => $"{card} shows no known state: [{Join(card.Texts)}] (evidence {Evidence("card_state")})");
            Check(card.State != CardState.Claimed || card.Tokens is not null, () => $"{card} shows \"Reward claimed\" without tokens");
            Check(card.Kind != "Instant" || card.State != CardState.Monday, () => $"{card}: an Instant card says \"Available on Monday\"");
            Check(card.Kind != "Weekly" || card.State is not (CardState.Ready or CardState.Claimed),
                () => $"{card}: this week's Weekly card can be scratched before Monday");
        }
    }

    [Then("^a Weekly card should be open for Monday only when the Instant card of its kind is unlocked$")]
    public void ThenWeeklyFollowsInstant()
    {
        foreach (var section in new[] { "Email", "Paper" })
        {
            var instant = Card(section, "Instant");
            var weekly = Card(section, "Weekly");
            if (instant is null || weekly is null)
            {
                continue;
            }

            Check(Unlocked(instant) == (weekly.State == CardState.Monday),
                () => $"{section}: the Instant card is {instant.State} and the Weekly card {weekly.State} (evidence {Evidence("weekly_" + section)})");
        }
    }

    [Then("^every card under \"Don't miss your scratchcard! 🎉\" should show its kind and \"Available until\" a date not before today$")]
    public void ThenEarlierCards()
    {
        var earlier = _challengeReads.Select(ChallengePage.EarlierCards).FirstOrDefault(x => x.Count > 0) ?? new List<EarlierCard>();
        Console.WriteLine(earlier.Count == 0 ? "No card of an earlier week" : "Earlier cards: " + Join(earlier.Select(x => x.ToString())));
        var today = Todays().Min();
        foreach (var card in earlier)
        {
            Check(card.Kind is "Instant" or "Weekly", () => $"An earlier card shows no kind: {card}");
            var until = ChallengePage.UntilDate(card.Until, today);
            Check(until is not null && until >= today, () => $"An earlier card says \"{card.Until}\" (today {today:dd/MM/yyyy})");
        }
    }

    [When("^user taps a locked card$")]
    public void WhenTapsLockedCard()
    {
        var c = C;
        var locked = _cards.FirstOrDefault(x => x.State == CardState.Locked && x.Scratch is not null);
        if (locked is null)
        {
            Console.WriteLine("No locked card this week: nothing to tap");
            return;
        }

        var s = ScrollChallengeTo(x => c.Cards(x).FirstOrDefault(k => k.Section == locked.Section && k.Kind == locked.Kind)?.Scratch);
        var card = c.Cards(s).FirstOrDefault(k => k.Section == locked.Section && k.Kind == locked.Kind);
        if (card?.Scratch is { } scratch && c.OnScreen(scratch))
        {
            c.Tap(scratch);
            Thread.Sleep(1500);
        }

        _current = c.Read();
    }

    [Then("^the challenge should still be shown$")]
    public void ThenStillChallenge()
    {
        var s = C.Read();
        Check(s.Screen == HcScreen.Challenge, () => $"{s.Screen} is shown instead of the challenge (evidence {Evidence("not_challenge")})");
        if (s.Screen is HcScreen.MailSheet or HcScreen.ScratchCard)
        {
            BackToChallenge();
        }
    }

    [Then("^the Home Weekly challenge card should say what the cards say$")]
    public void ThenHomeCardMatches()
    {
        var c = C;
        var s = c.Read();
        if (s.Screen != HcScreen.Home)
        {
            s = GoHome();
        }

        s = HomeTop();
        var expected = ChallengePage.ExpectedHomeMessage(Unlocked(Card("Email", "Instant")), Unlocked(Card("Paper", "Instant")));
        var shown = ChallengePage.HomeChallengeCard(s);
        if (shown is not { } first || first.Title != expected.Title || first.Text != expected.Text)
        {
            // Home can still show what it loaded before the challenge changed: pulled down once.
            Console.WriteLine($"Home card \"{shown?.Title}\" / \"{shown?.Text}\" before a pull; expected \"{expected.Title}\" / \"{expected.Text}\"");
            c.PullDown();
            s = c.WaitFor(x => ChallengePage.HomeChallengeCard(x) is { } m && m.Title == expected.Title && m.Text == expected.Text, 8) ?? HomeLoaded();
            shown = ChallengePage.HomeChallengeCard(s);
        }

        Check(shown is { } card && card.Title == expected.Title && card.Text == expected.Text,
            () => $"Home's Weekly challenge card says \"{shown?.Title}\" / \"{shown?.Text}\", the cards ({Join(_cards.Select(x => x.ToString()))}) say \"{expected.Title}\" / \"{expected.Text}\" (evidence {Evidence("home_card")})");
        _homeBalance = C.TokenCard(s).Balance;
    }

    // ---------- Email forward ----------

    [Then("^the challenge's forward address should be the account's address on Home$")]
    public void ThenAddressIsAccounts()
    {
        var shown = ChallengePage.Address(ScrollChallengeTo(ChallengePage.Address)) is { } node ? ChallengePage.Norm(node.Label) : null;
        Require(shown is not null, () => $"The challenge shows no forward address (evidence {Evidence("no_address")})");
        _challengeAddress = shown;
        GoHome();
        var home = HomeAddress();
        Check(shown == home, () => $"The challenge shows {shown}, Home's \"Shoppix Online\" card {home}");
        OpenChallenge();
        ScrollChallengeTo(ChallengePage.Address);
    }

    [When("^user taps the copy icon of the forward address$")]
    public void WhenTapsCopy()
    {
        var c = C;
        var s = ScrollChallengeTo(c.CopyIcon);
        _challengeAddress ??= ChallengePage.Address(s) is { } a ? ChallengePage.Norm(a.Label) : null;
        var copy = c.CopyIcon(s);
        Require(copy is not null && c.OnScreen(copy), () => $"The challenge has no copy icon on screen (evidence {Evidence("no_copy")})");
        c.Tap(copy!);
        Thread.Sleep(1000);
        _current = c.Read();
        ScenarioEvidence.AttachScreen("1. After the copy icon");
    }

    [Then("^the forward address icon should perform its platform-specific action$")]
    public void ThenClipboard()
    {
        var s = C.Read();
        if (Ios)
        {
            Check(s.Screen == HcScreen.MailSheet, () => $"The address icon opened {s.Screen} instead of the mail-app chooser (evidence {Evidence("mail_icon_ios")})");
            Console.WriteLine("The iPhone clipboard cannot be read in this setup");
            if (s.Screen == HcScreen.MailSheet)
            {
                BackToChallenge();
            }

            return;
        }

        Check(s.Screen == HcScreen.Challenge, () => $"The copy icon opened {s.Screen} (evidence {Evidence("copy_opened")})");
        var clip = C.R.Clipboard();
        if (ReceiptFiles.IsCloud && clip.Length == 0)
        {
            Console.WriteLine("NOT VERIFIABLE on BrowserStack: the clipboard reads empty while the app is in front");
            return;
        }

        Check(clip == _challengeAddress, () => $"The clipboard holds \"{clip}\", expected \"{_challengeAddress}\"");
    }

    [When("^user taps the forward address$")]
    public void WhenTapsAddress()
    {
        var c = C;
        var s = ScrollChallengeTo(ChallengePage.Address);
        var address = ChallengePage.Address(s);
        Require(address is not null && c.OnScreen(address), () => $"The forward address is not on screen (evidence {Evidence("address_tap")})");
        c.Tap(address!);
        _current = c.WaitFor(x => x.Screen is HcScreen.MailApp or HcScreen.MailSheet, 8) ?? c.Read();
    }

    [Then("^the forward address should perform its platform-specific action$")]
    public void ThenEmailOpens()
    {
        var s = Current;
        ScenarioEvidence.AttachScreen("2. Result: tapping the forward address");
        if (Ios)
        {
            Console.WriteLine($"iOS address tap showed {s.Screen}; its action is not independently verified");
            return;
        }

        Check(s.Screen == HcScreen.MailApp, () => $"Tapping the address opened {s.Screen} instead of an email app (evidence {Evidence("mail_android")})");
        if (s.Source.Contains("Welcome to Gmail", StringComparison.Ordinal))
        {
            // BrowserStack: Gmail has no account on the device, so it shows its welcome instead of a new email.
            Console.WriteLine("Gmail opened on its welcome page (no Gmail account on this device): the recipient cannot be checked");
            return;
        }

        // The recipient chip shows a moment after the compose screen. The Gmail app on the Android 10 Redmi first shows
        // "Update your device to stay secure" (Gmail's own OS notice, run rg_L_home_wc 31/12/2026): dismiss it.
        s = C.WaitFor(x => x.Source.Contains("app_update_dismiss_button", StringComparison.Ordinal)
            || (_challengeAddress is not null && x.Source.Contains(_challengeAddress, StringComparison.Ordinal)), 6) ?? s;
        if (s.Source.Contains("app_update_dismiss_button", StringComparison.Ordinal))
        {
            TestHost.Driver!.FindElement(OpenQA.Selenium.By.Id("com.google.android.gm:id/app_update_dismiss_button")).Click();
            s = C.WaitFor(x => _challengeAddress is not null && x.Source.Contains(_challengeAddress, StringComparison.Ordinal), 6) ?? C.Read();
        }

        Check(_challengeAddress is not null && s.Source.Contains(_challengeAddress, StringComparison.Ordinal),
            () => $"The new email is not to {_challengeAddress} (evidence {Evidence("mail_to")})");
    }

    [When("^user goes back to the challenge$")]
    public void WhenBackToChallenge() => BackToChallenge();

    /// <summary>Back until the challenge (the mail app, the "Open Mail App" sheet, a scratchcard and its result left).</summary>
    private void BackToChallenge()
    {
        var c = C;
        for (var i = 0; i < 4; i++)
        {
            var s = c.Read();
            if (s.Screen == HcScreen.Challenge)
            {
                _current = s;
                return;
            }

            if (s.Screen == HcScreen.Home)
            {
                _current = OpenChallenge();
                return;
            }

            if (s.Screen == HcScreen.MailSheet)
            {
                c.TapText("Cancel", s);
            }
            else if (s.Screen == HcScreen.Unknown && !s.Source.Contains(TestHost.AppPackage, StringComparison.Ordinal) && Ios)
            {
                StepHelpers.ActivateApp();
            }
            else
            {
                c.Back(s);
            }

            c.WaitFor(x => x.Screen != s.Screen, 6);
        }

        _current = Wait("The challenge", 8, HcScreen.Challenge);
    }

    // ---------- Paper receipt ----------

    [When("^the new account opens the challenge with both paper cards locked$")]
    public void WhenNewAccountOpensLockedChallenge()
    {
        Require(_newAccount is not null, () => "A disposable new account is required for the first-receipt check");
        EnsureHomeChallengeCard();
        OpenChallenge();
        ReadChallenge();
        Require(Card("Paper", "Instant")?.State == CardState.Locked && Card("Paper", "Weekly")?.State == CardState.Locked,
            () => $"The new account's paper cards are not both locked (evidence {Evidence("new_paper_cards")})");
    }

    /// <summary>Home with the Weekly challenge card: a Home refresh first, then (still missing) the account gets the challenge in
    /// Statsig and the app is opened again. A new account can lose the card after an app relaunch (runs kd_L1, kd_L2).</summary>
    private void EnsureHomeChallengeCard()
    {
        var home = HomeTop();
        if (ChallengePage.HomeChallengeCard(home) is null)
        {
            // Check the app first (user rule): refresh Home once; the tool runs only when the card is still missing.
            C.PullDown();
            home = C.WaitFor(x => x.Screen == HcScreen.Home && ChallengePage.HomeChallengeCard(x) is not null, 8) ?? C.Read();
        }

        _current = home;
        if (ChallengePage.HomeChallengeCard(home) is null)
        {
            Console.WriteLine("No Weekly challenge card after a Home refresh: giving it in Statsig");
            // New accounts get the challenge only through the Statsig experiment (runs rr2_L / rr2_I: no card): give it to
            // this account and open the app again so it reads Statsig.
            StatsigTool.Give(_account.Email, "weekly");
            // Statsig can take a while to serve the new override (run fx9b_L_home_wc: no card 30 s after the relaunch,
            // three earlier runs had it): relaunch up to three times.
            for (var attempt = 0; attempt < 3 && ChallengePage.HomeChallengeCard(_current) is null; attempt++)
            {
                StepHelpers.SoftRelaunchApp();
                _current = C.WaitFor(x => x.Screen == HcScreen.Home && ChallengePage.HomeChallengeCard(x) is not null, 25) ?? C.Read();
            }

            Console.WriteLine($"Weekly challenge card after the Statsig change: {(ChallengePage.HomeChallengeCard(_current) is null ? "still missing" : "shown")}");
        }
    }

    [When("^user sends a paper receipt from \"Snap receipt\" unless this week's paper cards are unlocked$")]
    public void WhenSendsPaperUnlessUnlocked()
    {
        ReadChallenge();
        _cardsBefore = _cards;
        var instant = Card("Paper", "Instant");
        if (Unlocked(instant))
        {
            Console.WriteLine($"This week's paper cards are unlocked already ({instant}): no receipt sent, the card is checked as it is");
            _sentAt = null;
            return;
        }

        SendPaperReceipt();
    }

    [When("^user sends a paper receipt from \"Snap receipt\"$")]
    public void WhenSendsPaper()
    {
        if (_cards.Count == 0)
        {
            ReadChallenge();
            _cardsBefore = _cards;
        }

        SendPaperReceipt();
    }

    [Given("^this week's paper cards are unlocked$")]
    public void GivenPaperUnlocked()
    {
        ReadChallenge();
        _cardsBefore = _cards;
        if (!Unlocked(Card("Paper", "Instant")))
        {
            Assert.Ignore($"This week's paper cards of {_account.Email} are still locked: the first-receipt scenario unlocks them first");
        }
    }

    /// <summary>
    /// "Snap receipt" -> camera tips -> scanner -> a photo (local device lying flat) or the gallery (BrowserStack phones stand
    /// upright; the run's uploaded receipt image) -> Finish -> "Don't forget!" -> "Nearly done" -> trip survey -> Thanks -> Done.
    /// Done should return to the challenge on both platforms.
    /// </summary>
    private void SendPaperReceipt()
    {
        var c = C;
        var r = c.R;
        var s = ScrollChallengeTo(x => x.Node("Snap receipt"));
        Require(c.TapText("Snap receipt", s), () => $"The challenge has no \"Snap receipt\" (evidence {Evidence("no_snap")})");
        _sentAt = DateTime.UtcNow;

        string? gallery = null;
        if (ReceiptFiles.IsCloud)
        {
            gallery = ReceiptFiles.CloudGalleryFile;
            Require(gallery is not null, () => "No receipt image for this BrowserStack run: run it with Tools/BrowserStack/run_bs.ps1");
            if (!Ios)
            {
                ReceiptFiles.PushToDevice(gallery!);
            }
        }
        else if (_newAccount is not null)
        {
            // The local camera photographs the desk: stage rejected that receipt at once, so there was nothing pending to
            // approve (run fx8_L_home_wc, 01/01/2027). The first-receipt check sends a generated receipt from the gallery.
            gallery = ReceiptFiles.NextUnused(".jpg");
            ReceiptFiles.PushToDevice(gallery);
        }

        var shot = DateTime.MinValue;
        var answered = DateTime.MinValue;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var trace = new List<string>();
        while (sw.Elapsed.TotalSeconds < 150)
        {
            var raw = r.Read();
            if (trace.Count == 0 || trace[^1] != raw.Screen.ToString())
            {
                trace.Add(raw.Screen.ToString());
            }

            // Android 13+: "While using the app" / "Only this time" / "Don't allow" (not known to the Receipts reader).
            if (raw.Screen == ReceiptScreen.Unknown && raw.Source.Contains("com.android.permissioncontroller", StringComparison.Ordinal))
            {
                r.TapControl(ScanControl.PermissionAllow, raw);
                Thread.Sleep(500);
                continue;
            }

            // Scrolled camera tips lose their title ("Get the perfect shot"), so the Receipts reader does not know them.
            if (raw.Screen is ReceiptScreen.Unknown or ReceiptScreen.CameraTips && raw.Text("Start snapping") is { } go &&
                go.Y2 <= c.ScreenSize().Height - 4)
            {
                _cameraTipsSeen = true;
                r.Tap(go);
                r.WaitFor(x => x.Text("Start snapping") is null, 5);
                continue;
            }

            switch (raw.Screen)
            {
                case ReceiptScreen.Permission:
                    r.TapControl(ScanControl.PermissionAllow, raw);
                    break;
                case ReceiptScreen.CameraTips:
                    _cameraTipsSeen = true;
                    // "Start snapping" is at the very bottom of the tips (Android: ~93 % of the screen height).
                    if (raw.Text("Start snapping") is { } start && start.Y2 <= c.ScreenSize().Height - 4)
                    {
                        r.Tap(start);
                        r.WaitFor(x => x.Screen != ReceiptScreen.CameraTips, 5);
                    }
                    else
                    {
                        r.SwipeUp();
                    }

                    break;
                case ReceiptScreen.Scanner when (DateTime.UtcNow - shot).TotalSeconds > 10:
                    var tilted = raw.Texts.Any(t => t.Contains("keep your device flat", StringComparison.Ordinal));
                    if (gallery is null && tilted)
                    {
                        // A local device that is not lying flat: the gallery instead.
                        gallery = ReceiptFiles.NextUnused(".jpg");
                        ReceiptFiles.PushToDevice(gallery);
                        Console.WriteLine("The device is not flat: the receipt is uploaded from the gallery");
                    }

                    r.TapControl(gallery is null ? ScanControl.Shutter : ScanControl.Gallery, raw);
                    shot = DateTime.UtcNow;
                    break;
                case ReceiptScreen.Picker:
                    var tile = r.FindInPicker(Path.GetFileName(gallery ?? ""));
                    if (tile is null)
                    {
                        // The picker can close itself with the photo picked while it was looked for (iOS, run hc_ios4).
                        Require(r.Read().Screen != ReceiptScreen.Picker || (DateTime.UtcNow - shot).TotalSeconds < 20,
                            () => $"The picker does not offer the receipt image (evidence {Evidence("picker")})");
                        break;
                    }

                    r.Tap(tile);
                    if (!ReceiptFiles.IsCloud)
                    {
                        ReceiptFiles.MarkUsed(gallery!);
                    }

                    shot = DateTime.UtcNow;
                    break;
                case ReceiptScreen.Preview:
                    if (!r.TapControl(ScanControl.Finish, raw))
                    {
                        r.TapControl(ScanControl.GalleryFinish, raw);
                    }

                    break;
                case ReceiptScreen.DontForget:
                    r.TapControl(ScanControl.DontForgetYes, raw);
                    break;
                case ReceiptScreen.NearlyDone:
                    r.TapControl(ScanControl.NearlyDoneGo, raw);
                    break;
                case ReceiptScreen.Survey:
                    if (r.Control(ScanControl.SurveyNext, raw)?.Enabled == true)
                    {
                        r.TapControl(ScanControl.SurveyNext, raw);
                    }
                    else if ((DateTime.UtcNow - answered).TotalSeconds > 2)
                    {
                        r.TapChoice("Me", raw);
                        r.TapText("8", r.Read());
                        answered = DateTime.UtcNow;
                    }

                    break;
                case ReceiptScreen.Thanks:
                    ScenarioEvidence.AttachScreen("1. Thanks for your receipt (sent from the challenge)");
                    r.TapControl(ScanControl.ThanksDone, raw);
                    r.WaitFor(x => x.Screen != ReceiptScreen.Thanks, 10);
                    _current = c.WaitFor(x => x.Screen == HcScreen.Challenge, 10) ?? c.Read();
                    if (_current.Screen != HcScreen.Challenge)
                    {
                        // Android can open the camera tips again after Done when they were shown in this flow (probe tp,
                        // 02/01/2027: tips -> scanner -> Home under them). Not a defect (user, 02/01/2027: not reproduced by
                        // hand), so it is only logged and the scenario goes on from the challenge.
                        var after = r.Read();
                        if (after.Screen == ReceiptScreen.CameraTips || after.Text("Start snapping") is not null)
                        {
                            Console.WriteLine($"Done opened the camera tips again (not a defect, user 02/01/2027; evidence {Evidence("receipt_done_tips")}): back to the challenge");
                            // Only the camera is under the tips (system Back leaves the app, run fx9c): open the app again.
                            // A new account can lose its Home challenge card at the relaunch (runs kd_L1, kd_L2): refresh
                            // Home and, if still missing, give it in Statsig.
                            StepHelpers.SoftRelaunchApp();
                            AccountFlows.ReturnToHomeAfterRelaunch();
                            EnsureHomeChallengeCard();
                            _current = OpenChallenge();
                        }
                    }

                    Console.WriteLine($"Receipt sent from the challenge ({sw.Elapsed.TotalSeconds:0.0} s: {string.Join(" > ", trace)}); after Done: {_current.Screen}");
                    Check(_current.Screen == HcScreen.Challenge,
                        () => $"Done after the challenge receipt opened {_current.Screen}, expected the challenge (evidence {Evidence("receipt_done")})");
                    return;
                case ReceiptScreen.RetakeDialog:
                    r.TapControl(ScanControl.DialogCancel, raw);
                    break;
            }

            Thread.Sleep(150);
        }

        Assert.Fail($"The receipt from \"Snap receipt\" did not reach \"Thanks for your receipt!\" ({string.Join(" > ", trace)}; evidence {Evidence("snap_flow")})");
    }

    [Then("^camera tips should have appeared on the first camera use$")]
    public void ThenCameraTipsAppeared()
    {
        Check(_cameraTipsSeen, () => $"Camera tips did not appear before the first receipt (evidence {Evidence("camera_tips")})");
    }

    [When("^the receipt is approved$")]
    public void WhenReceiptApproved()
    {
        if (_sentAt is null)
        {
            Console.WriteLine("No receipt was sent: nothing to approve");
            return;
        }

        // BrowserStack uploads can reach the Receipt DB only after a minute or more (run hc_abs4).
        var id = ReceiptApproval.ApproveNew(_account.Email, _sentAt.Value, TimeSpan.FromSeconds(ReceiptFiles.IsCloud ? 180 : 90), out var detail);
        if (id is null && !AtsOpen(out var now))
        {
            // The approval is processed by the receipt system, which runs Monday-Friday 9:00-21:00 IST (run kd_L3, Saturday).
            Assert.Ignore($"Not verifiable now: the receipt was sent but not approved outside the ATS hours ({now} IST; {detail})");
        }

        Require(id is not null, () => $"The receipt was not approved: {detail}");
        Console.WriteLine($"Receipt {id} approved: {detail}");
    }

    private static bool AtsOpen(out string now)
    {
        var india = TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"));
        now = india.ToString("ddd HH:mm");
        return india.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && india.Hour is >= 9 and < 21;
    }

    [When("^user opens the challenge again$")]
    public void WhenOpensChallengeAgain()
    {
        GoHome();
        var c = C;
        HomeTop();
        c.PullDown();
        _homeBalance = c.TokenCard(HomeLoaded()).Balance;
        OpenChallenge();
        ReadChallenge();
    }

    [Then("^the Instant paper card should be ready to scratch or claimed and the Weekly paper card \"Available on Monday\"$")]
    public void ThenPaperUnlocked()
    {
        var instant = Card("Paper", "Instant");
        var weekly = Card("Paper", "Weekly");
        ScenarioEvidence.AttachScreen("2. Result: the paper cards after the approval");
        Check(Unlocked(instant), () => $"The Instant paper card is {instant?.State} after the approved receipt (evidence {Evidence("paper_instant")})");
        Check(weekly?.State == CardState.Monday, () => $"The Weekly paper card is {weekly?.State}, expected \"Available on Monday\" (evidence {Evidence("paper_weekly")})");
    }

    [Then("^the Instant paper card should be ready to scratch and the Weekly paper card \"Available on Monday\"$")]
    public void ThenFreshPaperUnlocked()
    {
        ScenarioEvidence.AttachScreen("2. Result: first receipt paper cards");
        Require(Card("Paper", "Instant")?.State == CardState.Ready && Card("Paper", "Weekly")?.State == CardState.Monday,
            () => $"First receipt did not unlock the paper cards as expected (evidence {Evidence("fresh_paper_unlock")})");
    }

    [When("^user scratches the Instant paper card unless it is claimed$")]
    public void WhenScratchesPaper()
    {
        var card = Card("Paper", "Instant");
        if (card?.State != CardState.Ready)
        {
            Console.WriteLine($"The Instant paper card is {card?.State}: not scratched again");
            _scratched = false;
            return;
        }

        ScratchCardOf(x => C.Cards(x).FirstOrDefault(k => k.Section == "Paper" && k.Kind == "Instant")?.Scratch);
    }

    /// <summary>Taps the card's "Scratch now", scratches it and waits for the result.</summary>
    private void ScratchCardOf(Func<HcSnapshot, RcNode?> button, bool up = false)
    {
        var c = C;
        _balanceBeforeScratch = _homeBalance;
        var s = ScrollChallengeTo(button, up);
        var scratch = button(s);
        Require(scratch is not null && c.OnScreen(scratch), () => $"The card's \"Scratch now\" is not on screen (evidence {Evidence("no_scratch")})");
        c.Tap(scratch!);
        Wait("The scratchcard", 10, HcScreen.ScratchCard);
        c.Scratch();
        var result = c.WaitFor(x => x.Screen == HcScreen.ScratchResult, 8);
        if (result is null)
        {
            Console.WriteLine("Scratched again (no result yet)");
            c.Scratch();
            result = c.WaitFor(x => x.Screen == HcScreen.ScratchResult, 8);
        }

        _scratched = true;
        _current = result ?? c.Read();
        _won = result is null ? null : ChallengePage.ResultTokens(result);
        Console.WriteLine($"Scratchcard result: {(_won is null ? "none" : _won + " tokens")}");
    }

    [Then("^the scratchcard should show \"You won!\" with the tokens or \"No luck!\"$")]
    public void ThenScratchResult()
    {
        if (!_scratched)
        {
            return;
        }

        ScenarioEvidence.AttachScreen("3. Result: the scratchcard");
        Check(_won is not null, () => $"The scratchcard shows no result: [{Join(Current.Texts)}] (evidence {Evidence("scratch_result")})");
    }

    [Then("^the Instant paper card should show \"Reward claimed\" and the tokens won$")]
    public void ThenPaperClaimed()
    {
        ReadChallenge();
        var card = Card("Paper", "Instant");
        ScenarioEvidence.AttachScreen("4. After: the card shows the reward");
        Check(card?.State == CardState.Claimed, () => $"The Instant paper card is {card?.State} after scratching (evidence {Evidence("paper_claimed")})");
        Check(!_scratched || _won is null || card?.Tokens == _won, () => $"The Instant paper card shows {card?.Tokens} tokens, the scratchcard {_won}");
    }

    [Then("^Home should show the tokens won added to the balance$")]
    public void ThenHomeBalanceAfterWin() => CheckHomeBalanceAfterWin(allowPull: true);

    /// <summary>Home's balance after a scratch: the one before plus the tokens won (plus a receipt's own tokens landing late).</summary>
    private void CheckHomeBalanceAfterWin(bool allowPull)
    {
        if (!_scratched || _won is null || _balanceBeforeScratch is null)
        {
            Console.WriteLine("No card scratched in this scenario: the balance is not compared");
            return;
        }

        var c = C;
        GoHome();
        var expected = _balanceBeforeScratch.Value + _won.Value;
        var s = HomeLoaded();
        var shown = c.TokenCard(s).Balance;

        // A receipt's own tokens (25, +5 same-day bonus) can land after the balance was read.
        bool Ok(int? b) => b is not null && new[] { 0, 5, 25, 30 }.Contains(b.Value - expected);
        if (!Ok(shown) && allowPull)
        {
            Console.WriteLine($"Home shows {shown} tokens before a pull, expected {expected}; refreshing Home");
            c.PullDown();
            s = c.WaitFor(x => Ok(c.TokenCard(x).Balance), 8) ?? HomeLoaded();
            shown = c.TokenCard(s).Balance;
            if (Ok(shown))
            {
                Console.WriteLine("Home showed the new balance after the pull");
            }
        }

        Check(Ok(shown), () => $"Home shows {shown} tokens, expected {_balanceBeforeScratch} + {_won} won = {expected} (evidence {Evidence("balance_after_win")})");
    }

    [Then("^the four cards should be in the same state as before the receipt$")]
    public void ThenSameCards()
    {
        ScenarioEvidence.AttachScreen("2. Result: the cards after a second receipt");
        foreach (var before in _cardsBefore)
        {
            var after = Card(before.Section, before.Kind);
            Check(after?.State == before.State && after.Tokens == before.Tokens,
                () => $"{before.Section} {before.Kind} card: {before.State} before the receipt, {after?.State} after (evidence {Evidence("cards_changed")})");
        }
    }

    // ---------- Earlier cards ----------

    [Given("^the challenge shows a card under \"Don't miss your scratchcard! 🎉\"$")]
    public void GivenEarlierCard()
    {
        var c = C;
        c.ScrollToTop(2);
        var s = c.WaitFor(x => x.Screen == HcScreen.Challenge, 6) ?? c.Read();
        _earlierBefore = ChallengePage.EarlierCards(s);
        if (_earlierBefore.Count == 0)
        {
            Assert.Ignore($"No card of an earlier week on {_account.Email} (they come the Monday after a week's receipts): not checkable now");
        }

        Console.WriteLine("Earlier cards: " + Join(_earlierBefore.Select(x => x.ToString())));
        _current = s;
    }

    [When("^user scratches the first card under \"Don't miss your scratchcard! 🎉\"$")]
    public void WhenScratchesEarlier() =>
        ScratchCardOf(x => ChallengePage.EarlierCards(x).FirstOrDefault()?.Scratch, up: true);

    [Then("^that card should no longer be under \"Don't miss your scratchcard! 🎉\"$")]
    public void ThenEarlierGone()
    {
        var c = C;
        c.ScrollToTop(2);
        var s = c.WaitFor(x => x.Screen == HcScreen.Challenge, 6) ?? c.Read();
        var after = ChallengePage.EarlierCards(s);
        Console.WriteLine("Earlier cards after: " + (after.Count == 0 ? "none" : Join(after.Select(x => x.ToString()))));
        Check(after.Count < _earlierBefore.Count || after.FirstOrDefault()?.ToString() != _earlierBefore[0].ToString(),
            () => $"The scratched card {_earlierBefore[0]} is still the first under \"Don't miss your scratchcard!\" (evidence {Evidence("earlier_after")})");
    }

    // ---------- Email receipt (ATS) ----------

    [Given("^the receipt system \\(ATS\\) is running$")]
    public void GivenAtsRunning()
    {
        if (!AtsOpen(out var now))
        {
            Assert.Ignore($"Not verifiable now: ATS runs Monday-Friday 9:00-21:00 IST (now {now} IST)");
        }
    }

    [Given("^this week's email cards are locked$")]
    public void GivenEmailLocked()
    {
        ReadChallenge();
        _cardsBefore = _cards;
        if (Unlocked(Card("Email", "Instant")))
        {
            Assert.Ignore($"This week's email cards of {_account.Email} are unlocked already: next week");
        }
    }

    [When("^a new receipt PDF is mailed from the test Gmail address to the challenge's forward address$")]
    public void WhenMailsPdf()
    {
        _challengeAddress ??= ChallengeTexts.FirstOrDefault(t => ReceiptsPage.ForwardAddress.IsMatch(t));
        Require(_challengeAddress is not null, () => "The challenge's forward address is not known");
        var pdf = ReceiptFiles.NextUnused(".pdf");
        _sentAt = DateTime.UtcNow;
        var (code, output) = ReceiptFiles.MailReceipt(pdf, _challengeAddress!);
        Require(code == 0, () => $"The receipt mail was not sent: {output}");
        ReceiptFiles.MarkUsed(pdf);
        Console.WriteLine($"Mailed {Path.GetFileName(pdf)} to {_challengeAddress}: {output.Trim()}");
    }

    [When("^the forwarded receipt is approved within (\\d+) minutes$")]
    public void WhenForwardApproved(int minutes)
    {
        // ATS turns the mail into a receipt; a pending one is approved, one ATS approved itself unlocks the cards anyway.
        var deadline = DateTime.UtcNow.AddMinutes(minutes);
        while (DateTime.UtcNow < deadline)
        {
            var id = ReceiptApproval.ApproveNew(_account.Email, _sentAt!.Value, TimeSpan.FromSeconds(40), out var detail);
            Console.WriteLine(id is null ? $"Forwarded receipt not pending yet: {detail}" : $"Forwarded receipt {id} approved");
            GoHome();
            OpenChallenge();
            ReadChallenge();
            if (Unlocked(Card("Email", "Instant")))
            {
                return;
            }
        }
    }

    [Then("^the Instant email card should be ready to scratch and the Weekly email card \"Available on Monday\"$")]
    public void ThenEmailUnlocked()
    {
        var instant = Card("Email", "Instant");
        var weekly = Card("Email", "Weekly");
        Check(instant?.State == CardState.Ready, () => $"The Instant email card is {instant?.State} after the approved e-receipt (evidence {Evidence("email_instant")})");
        Check(weekly?.State == CardState.Monday, () => $"The Weekly email card is {weekly?.State}, expected \"Available on Monday\"");
    }

    // ---------- Known defects ----------

    [Then("^the days left should be written \"1 Day left\" on a Sunday and \"N Days left\" on other days$")]
    public void ThenDaysLeftStrict()
    {
        var (_, _, left) = ChallengePage.WeekHeader(Current);
        // The app may count on the UK / UTC date (run rr_B_home_wc at 01:57 IST showed "4 Days left" on Thursday UK).
        var expectations = Todays().Select(today => 7 - (((int)today.DayOfWeek + 6) % 7))
            .Select(days => days == 1 ? "1 Day left" : $"{days} Days left").Distinct().ToList();
        var expected = string.Join("\" or \"", expectations);
        Check(expectations.Contains(left ?? ""), () => $"The week header says \"{left}\", expected \"{expected}\" (evidence {Evidence("days_left")})");
    }

    [Then("^the card labels should say Email reward and Paper reward$")]
    public void ThenRewardLabels()
    {
        ReadChallenge();
        var labelled = _cards.Where(x => x.State is CardState.Locked or CardState.Ready).ToList();
        if (!new[] { "Email", "Paper" }.All(section => labelled.Any(x => x.Section == section)))
        {
            Assert.Ignore("Both sections need a locked or ready card with a visible reward label");
        }

        foreach (var card in labelled)
        {
            Check(card.Label == $"{card.Section} reward",
                () => $"{card} shows \"{card.Label}\", expected \"{card.Section} reward\" (evidence {Evidence("reward_label")})");
        }
    }
}
