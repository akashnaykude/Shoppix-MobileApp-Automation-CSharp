using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Interactions;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Challenge;

/// <summary>Screens of Home, the Weekly challenge and the screens Home opens.</summary>
public enum HcScreen
{
    Unknown,
    Home,
    Tutorial,
    Guide,
    Challenge,
    ScratchCard,
    ScratchResult,
    MailSheet,
    MailApp,
    Notifications,
    Rewards,
    RewardsIntro,
    Menu,
    TokensHistory,
    Scratchcards,
    PrizeDraw,
    Shelves,
    VoucherDetails,
    Vouchers,
    ReceiptDetails,
    Online,
    History,
    Camera,
    Surveys,
}

/// <summary>State of a challenge card.</summary>
public enum CardState
{
    Unknown,
    Locked,
    Ready,
    Claimed,
    Monday,
}

/// <summary>A card of the Email or Paper section: Instant (left) or Weekly (right).</summary>
public sealed record ChallengeCard(string Section, string Kind, CardState State, int? Tokens, string? Label, RcNode? Scratch,
    IReadOnlyList<string> Texts)
{
    public override string ToString() => $"{Section} {Kind}: {State}{(Tokens is null ? "" : $" ({Tokens} tokens)")}";
}

/// <summary>A card of an earlier week under "Don't miss your scratchcard! 🎉".</summary>
public sealed record EarlierCard(string? Kind, string? Label, string? Until, RcNode Scratch)
{
    public override string ToString() => $"{Kind} {Label} {Until}";
}

/// <summary>An info card of Home: title, text, its button and all its texts.</summary>
public sealed record InfoCard(string? Title, string? Text, RcNode? Button, IReadOnlyList<string> Texts);

/// <summary>One page source read: its elements (with the enabled state) and the screen they make.</summary>
public sealed class HcSnapshot
{
    public HcSnapshot(ReceiptsSnapshot raw, HcScreen screen)
    {
        Raw = raw;
        Screen = screen;
        Texts = raw.Nodes.Select(n => ChallengePage.Norm(n.Label)).Where(t => t.Length > 0).ToList();
    }

    public ReceiptsSnapshot Raw { get; }

    public HcScreen Screen { get; }

    public List<RcNode> Nodes => Raw.Nodes;

    public string Source => Raw.Source;

    public List<string> Texts { get; }

    public bool Has(string text) => Texts.Contains(ChallengePage.Norm(text));

    public bool HasStarting(string prefix) => Texts.Any(t => t.StartsWith(ChallengePage.Norm(prefix), StringComparison.Ordinal));

    /// <summary>The element showing exactly <paramref name="text"/> (text first, then accessibility label).</summary>
    public RcNode? Node(string text)
    {
        var wanted = ChallengePage.Norm(text);
        return Nodes.FirstOrDefault(n => ChallengePage.Norm(n.Text) == wanted) ?? Nodes.FirstOrDefault(n => ChallengePage.Norm(n.Desc) == wanted);
    }

    public RcNode? NodeStarting(string prefix)
    {
        var wanted = ChallengePage.Norm(prefix);
        return Nodes.FirstOrDefault(n => ChallengePage.Norm(n.Label).StartsWith(wanted, StringComparison.Ordinal));
    }
}

/// <summary>
/// Home and the Weekly challenge (discovery Docs/Home/discovery.md, Docs/WeeklyChallenge/discovery.md). Each screen is
/// read with one page source (the Receipts reader: it keeps the enabled state, which tells a locked Android card); taps go
/// to the coordinates of that read. The scanner flow of "Snap receipt" is the Receipt tab's (<see cref="ReceiptsPage"/>).
/// Platform pages give the Home ids, the lock of a card and the icons without text.
/// </summary>
public abstract class ChallengePage : BasePage
{
    public const string Title = "Weekly challenge";
    public const string EmailHeader = "Email receipt scratchcards:";
    public const string PaperHeader = "Paper receipt scratchcards:";
    public const string EarlierHeader = "Don't miss your scratchcard! 🎉";
    public const string RememberCard = "Remember to snap your receipts to get tokens!";

    public static readonly Regex DayPattern = new(@"^(MON|TUE|WED|THU|FRI|SAT|SUN)$");
    public static readonly Regex RangePattern = new(@"^[A-Z][a-z]{2} \d{1,2} - [A-Z][a-z]{2} \d{1,2}$");
    public static readonly Regex DaysLeftPattern = new(@"^(\d+) Days? left$");
    public static readonly Regex ScratchButtonPattern = new(@"^You have (a|\d+) scratchcards?$");
    public static readonly Regex TokensPattern = new(@"^(\d[\d,]*) tokens?$");

    protected ChallengePage(AppiumDriver driver) : base(driver)
    {
        R = PageFactory.Receipts();
    }

    /// <summary>The Receipts page: reads, tabs, back and the scanner flow.</summary>
    public ReceiptsPage R { get; }

    public static string Norm(string text) => ReceiptsPage.Norm(text ?? "");

    // ---------- Platform parts ----------

    /// <summary>The scratch button of a card in <paramref name="area"/> belongs to a locked card.</summary>
    protected abstract bool IsLocked(RcNode? scratch, (int X1, int Y1, int X2, int Y2) area, HcSnapshot s);

    /// <summary>The info icon right of the challenge title.</summary>
    public abstract RcNode? InfoIcon(HcSnapshot s);

    /// <summary>The copy icon right of the forward address.</summary>
    public abstract RcNode? CopyIcon(HcSnapshot s);

    /// <summary>A part of Home: bell, Rewards, menu, logo, token card, scratchcard button, passive banner, banner.</summary>
    public abstract RcNode? HomePart(string part, HcSnapshot s);

    /// <summary>The unread count on the bell (null without one).</summary>
    public abstract int? BellCount(HcSnapshot s);

    /// <summary>Home token card: balance and its next-voucher message.</summary>
    public abstract (int? Balance, string? Message) TokenCard(HcSnapshot s);

    /// <summary>The info cards of Home in this read.</summary>
    public abstract List<InfoCard> InfoCards(HcSnapshot s);

    /// <summary>Number of banner slides (page indicator), null without the banner in this read.</summary>
    public abstract int? BannerSlides(HcSnapshot s);

    /// <summary>The banner shows slide <paramref name="number"/> (1-based) after this call.</summary>
    public abstract void ShowBannerSlide(int number, HcSnapshot s);

    /// <summary>Top and bottom of the part of the screen Home scrolls in (below the header, above the tabs).</summary>
    public abstract (int Top, int Bottom) HomeViewport();

    // ---------- Reads ----------

    public HcSnapshot Read()
    {
        var raw = R.Read();
        var s = new HcSnapshot(raw, Classify(raw));
        s_bottom = ContentBottom(s);
        return s;
    }

    // Bottom of the scrolling content in the last read: the top of the tab bar, else the screen's bottom edge.
    private static int s_bottom;

    private int ContentBottom(HcSnapshot s)
    {
        var (_, h) = ScreenSize();
        var bar = s.Nodes.FirstOrDefault(n => n.Id.EndsWith("id/bottomLayout", StringComparison.Ordinal) || n.Class == "TabBar");
        return bar is not null && bar.Y1 > h / 2 ? bar.Y1 : h * 96 / 100;
    }

    public HcSnapshot? WaitFor(Func<HcSnapshot, bool> condition, double timeout)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            var s = Read();
            if (condition(s))
            {
                return s;
            }

            Thread.Sleep(PollMs);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return null;
    }

    public HcSnapshot? WaitForAny(double timeout, params HcScreen[] screens) => WaitFor(s => screens.Contains(s.Screen), timeout);

    private static readonly HashSet<ReceiptScreen> CameraScreens = new()
    {
        ReceiptScreen.Permission, ReceiptScreen.Picker, ReceiptScreen.CameraTips, ReceiptScreen.Scanner, ReceiptScreen.Preview,
        ReceiptScreen.RetakeDialog, ReceiptScreen.DontForget, ReceiptScreen.NearlyDone, ReceiptScreen.Survey, ReceiptScreen.Thanks,
    };

    private HcScreen Classify(ReceiptsSnapshot raw)
    {
        var texts = new HashSet<string>(raw.Nodes.Select(n => Norm(n.Label)).Where(t => t.Length > 0));
        bool Has(string t) => texts.Contains(Norm(t));
        bool Starts(string t) => texts.Any(x => x.StartsWith(Norm(t), StringComparison.Ordinal));

        // The tutorial's "Next" is the scanner survey's Next for the Receipts reader (iOS): checked first.
        if (Has("We are Shoppix!") && Has("Skip"))
        {
            return HcScreen.Tutorial;
        }

        if (CameraScreens.Contains(raw.Screen))
        {
            return HcScreen.Camera;
        }

        if (Has("Open Mail App"))
        {
            return HcScreen.MailSheet;
        }

        if (raw.Source.Contains("com.google.android.gm", StringComparison.Ordinal))
        {
            return HcScreen.MailApp;
        }

        if (Has("Time to reveal your surprise!"))
        {
            return HcScreen.ScratchCard;
        }

        if (Has("You won!") || Has("No luck!"))
        {
            return HcScreen.ScratchResult;
        }

        if (Has("Start the challenge") || (Has("Unlock 4 scratchcards") && Starts("Step 1:")))
        {
            return HcScreen.Guide;
        }

        if (Has(EmailHeader) || Has(PaperHeader) || Has("Submit receipts. Get 2 scratchcards."))
        {
            return HcScreen.Challenge;
        }

        if (Has("We are Shoppix!") && Has("Skip"))
        {
            return HcScreen.Tutorial;
        }

        if (Has("Get rewards") && Has("Redeem for vouchers"))
        {
            return HcScreen.RewardsIntro;
        }

        if (raw.Screen == ReceiptScreen.TokensHistory)
        {
            return HcScreen.TokensHistory;
        }

        // History has "My Balance" and a "Token history" link too.
        if (raw.Screen is ReceiptScreen.History or ReceiptScreen.SendingReceipts)
        {
            return HcScreen.History;
        }

        if (Has("My Balance") && Has("Token history"))
        {
            return HcScreen.Rewards;
        }

        if (Has("My Profile") && Has("Settings") && Has("FAQ"))
        {
            return HcScreen.Menu;
        }

        if (Starts("Your scratchcards are here!") || Has("No scratchcards available!"))
        {
            return HcScreen.Scratchcards;
        }

        if (Has("See what's up for grabs this week"))
        {
            return HcScreen.PrizeDraw;
        }

        if (Has("Move up the shelves"))
        {
            return HcScreen.Shelves;
        }

        if (Has("Voucher details"))
        {
            return HcScreen.VoucherDetails;
        }

        if ((Has("Vouchers") && Starts("Redemption date:")) || Has("No vouchers yet."))
        {
            return HcScreen.Vouchers;
        }

        if (raw.Screen is ReceiptScreen.Online or ReceiptScreen.OnlineIntro)
        {
            return HcScreen.Online;
        }

        if (raw.Screen == ReceiptScreen.Details)
        {
            return HcScreen.ReceiptDetails;
        }

        if (raw.Screen is ReceiptScreen.History or ReceiptScreen.SendingReceipts)
        {
            return HcScreen.History;
        }

        if (raw.Screen == ReceiptScreen.Home)
        {
            return HcScreen.Home;
        }

        if (Starts("Share your opinion") || Starts("You have no surveys") ||
            raw.Nodes.Any(n => n.Id.EndsWith("id/survey_item_status", StringComparison.Ordinal)) ||
            (Has("Surveys") && texts.Any(t => t.StartsWith("Available", StringComparison.Ordinal) || t.StartsWith("Completed", StringComparison.Ordinal))))
        {
            return HcScreen.Surveys;
        }

        return Has("Notifications") ? HcScreen.Notifications : HcScreen.Unknown;
    }

    // ---------- Taps and gestures ----------

    public void Tap(RcNode node) => TapXy(node.CenterX, node.CenterY);

    public void TapAt(int x, int y) => TapXy(x, y);

    /// <summary>Taps the element showing <paramref name="text"/> in the read; false when there is none.</summary>
    public bool TapText(string text, HcSnapshot s)
    {
        var node = s.Node(text);
        if (node is null)
        {
            return false;
        }

        Tap(node);
        return true;
    }

    public void Back(HcSnapshot? s = null) => R.Back(s?.Raw);

    public void Drag(int x1, int y1, int x2, int y2, int ms = 400, int holdMs = 150)
    {
        var finger = new PointerInputDevice(PointerKind.Touch, "finger");
        var drag = new ActionSequence(finger, 0);
        drag.AddAction(finger.CreatePointerMove(CoordinateOrigin.Viewport, x1, y1, TimeSpan.Zero));
        drag.AddAction(finger.CreatePointerDown(MouseButton.Left));
        drag.AddAction(finger.CreatePointerMove(CoordinateOrigin.Viewport, x2, y2, TimeSpan.FromMilliseconds(ms)));
        if (holdMs > 0)
        {
            drag.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(holdMs)));
        }

        drag.AddAction(finger.CreatePointerUp(MouseButton.Left));
        Driver.PerformActions(new List<ActionSequence> { drag });
    }

    private static (object Driver, int Width, int Height)? s_size;

    public (int Width, int Height) ScreenSize()
    {
        if (s_size is not { } size || !ReferenceEquals(size.Driver, Driver))
        {
            var s = Driver.Manage().Window.Size;
            s_size = size = (Driver, s.Width, s.Height);
        }

        return (size.Width, size.Height);
    }

    /// <summary>A read taken once the content stopped moving (two reads in a row with the same positions).</summary>
    public HcSnapshot ReadStill(int max = 4)
    {
        var before = Read();
        for (var i = 0; i < max; i++)
        {
            Thread.Sleep(150);
            var after = Read();
            if (after.Nodes.Select(n => n.Y1).SequenceEqual(before.Nodes.Select(n => n.Y1)))
            {
                return after;
            }

            before = after;
        }

        return before;
    }

    /// <summary>
    /// Scrolls until <paramref name="node"/> is on screen: towards the end first (or the top when <paramref name="up"/>),
    /// then the other way, each way until the content stops moving. Returns the last read.
    /// </summary>
    public HcSnapshot ScrollUntil(Func<HcSnapshot, RcNode?> node, bool up = false)
    {
        var s = ReadStill();
        foreach (var towardsTop in new[] { up, !up })
        {
            var swipe = false;
            for (var i = 0; i < 8 && (node(s) is not { } n || !OnScreen(n)); i++)
            {
                if (towardsTop)
                {
                    ScrollContentBack(swipe);
                }
                else
                {
                    ScrollContent(swipe);
                }

                var next = swipe ? ReadStill(3) : Read();
                var moved = !next.Nodes.Select(x => x.Y1).SequenceEqual(s.Nodes.Select(x => x.Y1));
                s = next;
                if (!moved && TestHost.Platform == MobilePlatform.Ios && !swipe)
                {
                    // The iOS challenge (SwiftUI) does not scroll with a pointer drag; XCUITest's swipe does (run hc_ios2).
                    swipe = true;
                    continue;
                }

                if (!moved)
                {
                    break;
                }
            }

            if (node(s) is { } found && OnScreen(found))
            {
                return s;
            }
        }

        return s;
    }

    private void IosSwipe(string direction)
    {
        try
        {
            Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = direction, ["velocity"] = 600 });
        }
        catch
        {
            // best-effort
        }
    }

    /// <summary>Scrolls the content down (back towards its top) by about a third of the viewport, without a fling.</summary>
    public void ScrollContentBack(bool swipe = false)
    {
        if (swipe)
        {
            IosSwipe("down");
            return;
        }

        var (top, bottom) = HomeViewport();
        var x = ScreenSize().Width / 2;
        Drag(x, top + ((bottom - top) / 6), x, top + ((bottom - top) / 2), 400, 150);
    }

    /// <summary>
    /// Scrolls the content up by about a third of the viewport (no fling, so two reads overlap and a card up to 2/3 of the
    /// viewport high is whole in one of them); <paramref name="swipe"/>: an XCUITest swipe (iOS SwiftUI screens).
    /// </summary>
    public void ScrollContent(bool swipe = false)
    {
        if (swipe)
        {
            IosSwipe("up");
            return;
        }

        var (top, bottom) = HomeViewport();
        var x = ScreenSize().Width / 2;
        Drag(x, bottom - ((bottom - top) / 6), x, top + ((bottom - top) / 2), 400, 150);
    }

    /// <summary>Scrolls the content back to its top (quick drags down), then waits until it stopped moving.</summary>
    public void ScrollToTop(int drags = 3)
    {
        var (top, bottom) = HomeViewport();
        var x = ScreenSize().Width / 2;
        for (var i = 0; i < drags; i++)
        {
            Drag(x, top + 20, x, bottom - 20, 150, 0);
        }

        var before = ReadStill(3);
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            return;
        }

        // A long Home (Realme 7342ffa0, run sanity_v14_1229b) is not at its top after 3 drags: the token value stayed above
        // the list and the next "Home loaded" wait spent 14 s. One more drag until nothing moves.
        for (var i = 0; i < 3; i++)
        {
            Drag(x, top + 20, x, bottom - 20, 150, 0);
            var after = ReadStill(3);
            if (Positions(after).SequenceEqual(Positions(before)))
            {
                return;
            }

            before = after;
        }
    }

    // The banner carousel turns by itself: only the other elements with an id tell whether the content moved.
    private static IEnumerable<(string, int)> Positions(HcSnapshot s) =>
        s.Raw.Nodes.Where(n => n.Id.Length > 0 && !n.Id.Contains("Banner", StringComparison.OrdinalIgnoreCase) &&
                               !n.Id.Contains("viewPager", StringComparison.OrdinalIgnoreCase) && !n.Id.Contains("tabLayout", StringComparison.Ordinal))
            .Select(n => (n.Id, n.Y1));

    /// <summary>Pulls the content down from its top so it reloads, and waits until the refresh let it go back.</summary>
    public void PullDown()
    {
        var (top, bottom) = HomeViewport();
        var x = ScreenSize().Width / 2;
        Drag(x, top + 30, x, top + ((bottom - top) * 2 / 3), 500, 300);
        // The list stays pulled down (by the spinner's height) while it reloads: a tap now lands lower (run hc_ios2).
        Thread.Sleep(1200);
        ReadStill(5);
    }

    /// <summary>The node is inside the scrolling part of the last read's screen (below the header, above the tabs if any).</summary>
    public bool OnScreen(RcNode node)
    {
        var (top, _) = HomeViewport();
        var bottom = s_bottom > 0 ? s_bottom : HomeViewport().Bottom;
        return node.CenterY > top + 10 && node.CenterY < bottom - 10 && node.Y1 >= top - (node.Height / 3);
    }

    /// <summary>Scratches the open card: horizontal strokes over its middle (as the Rewards scratchcards).</summary>
    public void Scratch(int strokes = 6)
    {
        var (w, h) = ScreenSize();
        for (var i = 0; i < strokes; i++)
        {
            var y = h * (50 + (31 * i / Math.Max(1, strokes - 1))) / 100;
            Drag(w * 20 / 100, y, w * 80 / 100, y, 250, 0);
        }
    }

    // ---------- Weekly challenge ----------

    /// <summary>Day, dates and days left of the week header.</summary>
    public static (string? Day, string? Range, string? DaysLeft) WeekHeader(HcSnapshot s) =>
        (s.Texts.FirstOrDefault(t => DayPattern.IsMatch(t)), s.Texts.FirstOrDefault(t => RangePattern.IsMatch(t)),
            s.Texts.FirstOrDefault(t => DaysLeftPattern.IsMatch(t)));

    /// <summary>The forward address shown in the read (e.g. ace-coin@staging.shoppix.me).</summary>
    public static RcNode? Address(HcSnapshot s) => s.Nodes.FirstOrDefault(n => ReceiptsPage.ForwardAddress.IsMatch(Norm(n.Label)));

    /// <summary>The address inside a text such as "Forward your e-receipts to ace-coin@staging.shoppix.me to earn...".</summary>
    public static string? AddressIn(IEnumerable<string> texts) => texts
        .Select(t => Regex.Match(t, @"[a-z]+-[a-z]+@staging\.shoppix\.me")).FirstOrDefault(m => m.Success)?.Value;

    /// <summary>The four cards of the Email and Paper sections (those whose section header is in the read).</summary>
    public List<ChallengeCard> Cards(HcSnapshot s)
    {
        var (w, h) = ScreenSize();
        var email = s.Node(EmailHeader);
        var paper = s.Node(PaperHeader);
        var address = Address(s);
        var snap = s.Node("Snap receipt");
        var cards = new List<ChallengeCard>();
        if (email is not null)
        {
            var bottom = address is not null && address.Y1 > email.Y2 ? address.Y1 : paper?.Y1 ?? email.Y2 + (h / 4);
            cards.AddRange(Section("Email", email.Y2, bottom, s, w));
        }

        if (paper is not null)
        {
            var bottom = snap is not null && snap.Y1 > paper.Y2 ? snap.Y1 : paper.Y2 + (h / 4);
            cards.AddRange(Section("Paper", paper.Y2, bottom, s, w));
        }

        return cards;
    }

    private IEnumerable<ChallengeCard> Section(string section, int top, int bottom, HcSnapshot s, int width)
    {
        foreach (var (kind, x1, x2) in new[] { ("Instant", 0, width / 2), ("Weekly", width / 2, width) })
        {
            var area = (x1, top, x2, bottom);
            var inside = s.Nodes.Where(n => n.Width < (width * 6 / 10) && n.CenterX > x1 && n.CenterX < x2 && n.CenterY > top && n.CenterY < bottom).ToList();
            var texts = inside.Select(n => Norm(n.Label)).Where(t => t.Length > 0).Distinct().ToList();
            var label = texts.FirstOrDefault(t => t.EndsWith(" reward", StringComparison.Ordinal) || t.EndsWith(" award", StringComparison.Ordinal));
            var scratch = inside.FirstOrDefault(n => Norm(n.Label) == "Scratch now");
            CardState state;
            int? tokens = null;
            if (texts.Any(x => x.Equals("Reward claimed", StringComparison.OrdinalIgnoreCase)))
            {
                state = CardState.Claimed;
                var m = texts.Select(t => TokensPattern.Match(t)).FirstOrDefault(x => x.Success);
                tokens = m is null ? null : int.Parse(m.Groups[1].Value.Replace(",", ""), CultureInfo.InvariantCulture);
            }
            else if (texts.Contains("Available on Monday"))
            {
                state = CardState.Monday;
            }
            else if (scratch is null)
            {
                state = CardState.Unknown;
            }
            else
            {
                state = IsLocked(scratch, area, s) ? CardState.Locked : CardState.Ready;
            }

            yield return new ChallengeCard(section, kind, state, tokens, label, scratch, texts);
        }
    }

    /// <summary>The cards under "Don't miss your scratchcard!" (iOS keeps the whole stack in the tree, Android its top card).</summary>
    public static List<EarlierCard> EarlierCards(HcSnapshot s)
    {
        var header = s.NodeStarting("Don't miss your scratchcard");
        if (header is null)
        {
            return new List<EarlierCard>();
        }

        var top = s.NodeStarting("Each e-receipt or paper receipt unlocks")?.Y2 ?? header.Y1 - 500;
        var inside = s.Nodes.Where(n => n.CenterY > top && n.CenterY < header.Y1).ToList();
        var buttons = inside.Where(n => Norm(n.Label) == "Scratch now" && (n.Class is "Button" || TestHost.Platform != MobilePlatform.Ios)).ToList();
        if (buttons.Count == 0)
        {
            buttons = inside.Where(n => Norm(n.Label) == "Scratch now").Take(1).ToList();
        }

        var texts = inside.Select(n => Norm(n.Label)).ToList();
        var kinds = texts.Where(t => t is "Instant" or "Weekly").ToList();
        var labels = texts.Where(t => t.EndsWith(" reward", StringComparison.Ordinal) || t.EndsWith(" award", StringComparison.Ordinal)).Distinct().ToList();
        var until = texts.Where(t => t.StartsWith("Available until ", StringComparison.Ordinal)).ToList();
        return buttons.Select((b, i) => new EarlierCard(kinds.ElementAtOrDefault(i) ?? kinds.FirstOrDefault(), labels.ElementAtOrDefault(i) ?? labels.FirstOrDefault(),
            until.ElementAtOrDefault(i) ?? until.FirstOrDefault(), b)).ToList();
    }

    /// <summary>"Available until Dec 21" as a date of the current or next year.</summary>
    public static DateTime? UntilDate(string? until, DateTime today)
    {
        if (until is null || !DateTime.TryParseExact(until.Replace("Available until ", ""), "MMM d", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var d))
        {
            return null;
        }

        var date = new DateTime(today.Year, d.Month, d.Day);
        return date < today.AddMonths(-6) ? date.AddYears(1) : date;
    }

    /// <summary>
    /// The Home Weekly challenge card message for the kinds unlocked this week (discovery 20/12/2026; the email-only text is
    /// the paper one with the kind swapped, not seen yet).
    /// </summary>
    public static (string Title, string Text) ExpectedHomeMessage(bool emailUnlocked, bool paperUnlocked) => (emailUnlocked, paperUnlocked) switch
    {
        (false, false) => ("You have 4 scratchcards to unlock!", "Submit receipts to unlock scratchcards."),
        (false, true) => ("You have 2 scratchcards to unlock!", "Submit an email receipt to unlock scratchcards."),
        (true, false) => ("You have 2 scratchcards to unlock!", "Submit a paper receipt to unlock scratchcards."),
        _ => ("Your next reward is coming Monday", "Keep submitting receipts to unlock more surprises."),
    };

    /// <summary>Title and text of the Home Weekly challenge card (null when Home shows no such card in the read).</summary>
    public static (string? Title, string? Text)? HomeChallengeCard(HcSnapshot s)
    {
        var pill = s.Nodes.FirstOrDefault(n => Norm(n.Label) == Title && n.Class is not "Button");
        var view = s.Node("View challenge");
        if (pill is null || view is null)
        {
            return null;
        }

        var between = s.Nodes.Where(n => n.Y1 > pill.Y2 - 2 && n.Y2 < view.Y1 + 2 && Norm(n.Text).Length > 0 && n.X1 < view.X2 + 400)
            .OrderBy(n => n.Y1).Select(n => Norm(n.Text)).Distinct().ToList();
        return (between.ElementAtOrDefault(0), between.ElementAtOrDefault(1));
    }

    /// <summary>The scratchcard result: tokens won (0 for "No luck!"), null when the read is not a result.</summary>
    public static int? ResultTokens(HcSnapshot s)
    {
        if (s.Has("No luck!"))
        {
            return 0;
        }

        if (!s.Has("You won!"))
        {
            return null;
        }

        var m = s.Texts.Select(t => TokensPattern.Match(t)).FirstOrDefault(x => x.Success);
        return m is null ? null : int.Parse(m.Groups[1].Value.Replace(",", ""), CultureInfo.InvariantCulture);
    }

    /// <summary>Expected next-voucher message of a balance (the cheapest voucher is 3,200 tokens).</summary>
    public static string ExpectedBalanceMessage(int balance) => balance >= 3200
        ? "You're eligible for a voucher!"
        : $"You need {3200 - balance} tokens for your next voucher";
}
