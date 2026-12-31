using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Interactions;
using Shoppix.MobileApp.Automation.Core;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Rewards;

/// <summary>Which Rewards (or neighbouring) screen the app shows.</summary>
public enum RewardsScreen
{
    Unknown,
    Home,
    Menu,
    Landing,
    Intro,
    TokensHistory,
    Scratchcards,
    NoScratchcards,
    ScratchCard,
    ScratchResult,
    PrizeDraw,
    Store,
    Brand,
    Voucher,
    Vouchers,
    NoVouchers,
    VoucherDetail,
    RedeemDialog,
    Message,
    Camera,
}

/// <summary>One element of a page source: text, accessibility name, resource id and screen bounds.</summary>
public sealed record UiNode(string Text, string Desc, string Id, int X1, int Y1, int X2, int Y2, bool Clickable)
{
    public int CenterX => (X1 + X2) / 2;

    public int CenterY => (Y1 + Y2) / 2;

    public int Height => Y2 - Y1;
}

/// <summary>
/// One read of the page source: every element with its bounds and the screen it belongs to. Rewards screens are Jetpack
/// Compose on Android (no clickable flag on texts, no ids): checks and taps work from these texts and bounds, so a whole
/// screen costs one Appium command instead of one lookup per element.
/// </summary>
public sealed class RewardsSnapshot
{
    public RewardsSnapshot(string source, List<UiNode> nodes, RewardsScreen screen)
    {
        Source = source;
        Nodes = nodes;
        Screen = screen;
    }

    public string Source { get; }

    public List<UiNode> Nodes { get; }

    public RewardsScreen Screen { get; }

    public List<string> Texts => Nodes.Where(n => n.Text.Length > 0).Select(n => n.Text).ToList();

    public bool Has(string text) => Node(text) is not null;

    /// <summary>First element showing exactly <paramref name="text"/> (quotes and spaces normalised).</summary>
    public UiNode? Node(string text)
    {
        var wanted = RewardsPage.Normalize(text);
        return Nodes.FirstOrDefault(n => n.Text == wanted);
    }

    public UiNode? NodeStarting(string prefix)
    {
        var wanted = RewardsPage.Normalize(prefix);
        return Nodes.FirstOrDefault(n => n.Text.StartsWith(wanted, StringComparison.Ordinal));
    }

    public UiNode? NodeById(string idSuffix) =>
        idSuffix.Length == 0 ? null : Nodes.FirstOrDefault(n => n.Id.EndsWith(idSuffix, StringComparison.Ordinal));

    public IEnumerable<UiNode> Matching(Regex pattern) => Nodes.Where(n => pattern.IsMatch(n.Text));
}

/// <summary>
/// Rewards screens: landing page, Tokens history, Scratchcards, Prize draw, Store, voucher redeem, Vouchers, and the Home
/// entry points (token card, scratchcard button, banner). Also completes Shoppix surveys to earn scratchcards for tests.
/// Shared logic reads one snapshot per screen; platform pages give the Home ids, back navigation and page-source parsing.
/// </summary>
public abstract class RewardsPage : BasePage
{
    public const int CheapestVoucher = 3200;

    protected static readonly Regex Number = new(@"^\d[\d,]*$");

    protected RewardsPage(AppiumDriver driver) : base(driver)
    {
    }

    /// <summary>A Home element (entry point), null when Home does not show it.</summary>
    public abstract UiNode? HomeNode(HomeEntry entry, RewardsSnapshot snapshot);

    /// <summary>The nodes are Home's.</summary>
    protected abstract bool IsHome(List<UiNode> nodes);

    /// <summary>The nodes are the Store's even when its chips and count are scrolled away (iOS scrolls them with the list).</summary>
    protected virtual bool IsScrolledStore(List<UiNode> nodes) => false;

    /// <summary>Home token card balance (null when not shown).</summary>
    public abstract int? HomeBalance(RewardsSnapshot snapshot);

    /// <summary>The next-voucher message of the Home token card.</summary>
    public abstract string? HomeBalanceMessage(RewardsSnapshot snapshot);

    /// <summary>Home scratchcard button text ("You have a scratchcard" / "You have N scratchcards"); null when not shown.</summary>
    public abstract string? HomeScratchButton(RewardsSnapshot snapshot);

    /// <summary>The message for a balance of the cheapest voucher or more.</summary>
    public const string EligibleMessage = "You're eligible for a voucher!";


    /// <summary>
    /// The landing page's Store section button. Android 13.0.0 (1796633504) writes " View store" like iOS (run
    /// fr_and_rest3, rw_no_section_115652.xml); older Android builds and Android 14.0.0 (1797496376) write "Store" (run
    /// sanity_and1, rw_no_section_181701.xml): use <see cref="StoreSectionIn"/> to find the one shown.
    /// </summary>
    public virtual string StoreSection => "View store";

    /// <summary>The Store section button the landing page shows ("View store" or "Store"), null when there is none.</summary>
    public string? StoreSectionIn(RewardsSnapshot landing) =>
        landing.Has(StoreSection) ? StoreSection : landing.Has("Store") ? "Store" : null;

    /// <summary>
    /// Android has a card's prize in the tree under the scratch layer; iOS only once it is scratched, so cards cannot be
    /// read without using them up there.
    /// </summary>
    public virtual bool PrizeShownBeforeScratch => true;

    /// <summary>Elements of a page source.</summary>
    protected abstract List<UiNode> ParseNodes(string source);

    /// <summary>The screen's own back (top arrow or hardware back).</summary>
    public abstract void Back();

    /// <summary>Quotes and spaces as the feature files write them.</summary>
    public static string Normalize(string text) =>
        Regex.Replace(text.Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('\u201C', '"').Replace('\u201D', '"')
            .Replace('\u00A0', ' '), @"[ \t]+", " ").Trim();

    /// <summary>"3,200" / "500370" as a number.</summary>
    public static int ParseNumber(string text) => int.Parse(text.Replace(",", ""), CultureInfo.InvariantCulture);

    // ---------- Snapshots ----------

    public RewardsSnapshot Read()
    {
        var source = ReadSource();
        var nodes = ParseNodes(source);
        var snapshot = new RewardsSnapshot(source, nodes, Classify(nodes, source));
        LastScreen = snapshot.Screen;
        LastSnapshot = snapshot;
        if (ComposeScreens.Contains(snapshot.Screen) && ArrowPoint is null)
        {
            ArrowPoint = TopLeftArrow(snapshot);
        }

        return snapshot;
    }

    /// <summary>Rewards screens with the app's top-left back arrow.</summary>
    protected static readonly HashSet<RewardsScreen> ComposeScreens = new()
    {
        RewardsScreen.Landing, RewardsScreen.Intro, RewardsScreen.TokensHistory, RewardsScreen.Scratchcards,
        RewardsScreen.NoScratchcards, RewardsScreen.ScratchCard, RewardsScreen.ScratchResult, RewardsScreen.PrizeDraw,
        RewardsScreen.Store, RewardsScreen.Brand, RewardsScreen.Voucher, RewardsScreen.Vouchers, RewardsScreen.NoVouchers,
        RewardsScreen.VoucherDetail,
    };

    /// <summary>The screen of the last read (pages are created per call, so this is shared).</summary>
    protected static RewardsScreen LastScreen { get; private set; }

    /// <summary>The last read (its back button is where the next back taps on iOS).</summary>
    protected static RewardsSnapshot? LastSnapshot { get; private set; }

    /// <summary>Centre of the top-left back arrow, the same on every Rewards screen of the device.</summary>
    protected static (int X, int Y)? ArrowPoint { get; private set; }

    private (int X, int Y)? TopLeftArrow(RewardsSnapshot snapshot)
    {
        var (w, h) = ScreenSize();
        var arrow = snapshot.Nodes.FirstOrDefault(n => n.Clickable && n.X2 < w / 5 && n.Y2 < h * 15 / 100 && n.Y1 > h / 40);
        return arrow is null ? null : (arrow.CenterX, arrow.CenterY);
    }

    /// <summary>Reads until <paramref name="condition"/> holds (null when it never did within the timeout).</summary>
    public RewardsSnapshot? WaitFor(Func<RewardsSnapshot, bool> condition, double timeout)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            var snapshot = Read();
            if (condition(snapshot))
            {
                return snapshot;
            }

            Thread.Sleep(PollMs);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return null;
    }

    public RewardsSnapshot? WaitFor(RewardsScreen screen, double timeout = 10) => WaitFor(s => s.Screen == screen, timeout);

    public RewardsSnapshot? WaitForAny(double timeout, params RewardsScreen[] screens) =>
        WaitFor(s => screens.Contains(s.Screen), timeout);

    private RewardsScreen Classify(List<UiNode> nodes, string source)
    {
        var texts = new HashSet<string>(nodes.Select(n => n.Text).Where(t => t.Length > 0));
        bool Has(string t) => texts.Contains(t);
        bool Starts(string t) => texts.Any(x => x.StartsWith(t, StringComparison.Ordinal));

        // 14.0.0 (1798455111): "Your £5 Amazon.co.uk voucher will be emailed to:" + the email row (PayPal: "Your £5 PayPal
        // credit will be emailed to:", run rv_ios1); before: "We'll send your ...".
        if (Has("Submit") && Has("Cancel") && (Starts("We'll send your") ||
                                                texts.Any(x => x.StartsWith("Your ", StringComparison.Ordinal) && x.Contains(" will be emailed to", StringComparison.Ordinal))))
        {
            return RewardsScreen.RedeemDialog;
        }

        // The iOS device-change message says "Ok".
        if ((Has("OK") || Has("Ok")) && texts.Count <= 4)
        {
            return RewardsScreen.Message;
        }

        // iOS: the camera view and its system permission alert.
        if (nodes.Any(n => n.Id.Contains("scanner_camera") || n.Id.Contains("permission_")) || Has("Camera tips") ||
            Has("Get the perfect shot") ||
            source.Contains("com.android.permissioncontroller") || source.Contains("com.lbe.security.miui") ||
            source.Contains("Shoppix.CameraView") || source.Contains("kTCCServiceCamera"))
        {
            return RewardsScreen.Camera;
        }

        if (Has("Time to reveal your surprise!"))
        {
            return RewardsScreen.ScratchCard;
        }

        if (Has("You won!") || Has("No luck!"))
        {
            return RewardsScreen.ScratchResult;
        }

        if (Has("No scratchcards available!"))
        {
            return RewardsScreen.NoScratchcards;
        }

        if (Starts("Your scratchcards are here!"))
        {
            return RewardsScreen.Scratchcards;
        }

        if (Has("Get rewards") && Has("Redeem for vouchers"))
        {
            return RewardsScreen.Intro;
        }

        // The title is "Token History" on iOS.
        if ((Has("Tokens history") || Has("Token History")) && Has("My Balance"))
        {
            return RewardsScreen.TokensHistory;
        }

        if (Has("My Balance") && Has("Token history"))
        {
            return RewardsScreen.Landing;
        }

        if (Has("See what's up for grabs this week"))
        {
            return RewardsScreen.PrizeDraw;
        }

        if (Has("Voucher details"))
        {
            return RewardsScreen.VoucherDetail;
        }

        if (Has("Token cost"))
        {
            return RewardsScreen.Voucher;
        }

        if (Has("No vouchers yet."))
        {
            return RewardsScreen.NoVouchers;
        }

        if (Has("Vouchers") && Starts("Redemption date:"))
        {
            return RewardsScreen.Vouchers;
        }

        if ((Has("Food") && Has("Wallet") && texts.Any(t => Regex.IsMatch(t, @"^\d+ vouchers$"))) || IsScrolledStore(nodes))
        {
            return RewardsScreen.Store;
        }

        if (texts.Any(t => Regex.IsMatch(t, @"^\d\d vouchers$")))
        {
            return RewardsScreen.Brand;
        }

        if (IsHome(nodes))
        {
            return RewardsScreen.Home;
        }

        if (Has("My Profile") && Has("Settings") && Has("Rewards") && Has("FAQ"))
        {
            return RewardsScreen.Menu;
        }

        return RewardsScreen.Unknown;
    }

    // ---------- Taps and gestures ----------

    public void Tap(UiNode node) => TapXy(node.CenterX, node.CenterY);

    /// <summary>Taps the element showing <paramref name="text"/> in <paramref name="snapshot"/> (read now when null).</summary>
    public bool TapText(string text, RewardsSnapshot? snapshot = null)
    {
        var node = (snapshot ?? Read()).Node(text);
        if (node is null)
        {
            return false;
        }

        Tap(node);
        return true;
    }

    /// <summary>Finger drag; <paramref name="holdMs"/> rests the finger before it lifts, so the list does not fling.</summary>
    public void Drag(int x1, int y1, int x2, int y2, int ms = 250, int holdMs = 0)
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

    private static (object Driver, int Width, int Height)? s_screenSize;

    /// <summary>The page source a snapshot is parsed from (iOS: the lean source, see <see cref="IosSourceMode"/>).</summary>
    protected virtual string ReadSource() => PageSource();

    /// <summary>The window size, read once per driver (it does not change within a session).</summary>
    public (int Width, int Height) ScreenSize()
    {
        var cached = s_screenSize;
        if (cached is null || !ReferenceEquals(cached.Value.Driver, Driver))
        {
            var size = Driver.Manage().Window.Size;
            cached = (Driver, size.Width, size.Height);
            s_screenSize = cached;
        }

        return (cached.Value.Width, cached.Value.Height);
    }

    /// <summary>Scrolls a list by about a third of the screen without a fling, so two reads of the list overlap.</summary>
    public void ScrollListDown()
    {
        var (w, h) = ScreenSize();
        Drag(w / 2, h * 75 / 100, w / 2, h * 40 / 100, 400, 150);
    }

    /// <summary>Flings the list back to its top (stops when a fling changes nothing).</summary>
    public RewardsSnapshot FlingToTop(int max = 6) => FlingUntilStill(FastSwipeDown, max);

    /// <summary>Flings the list to its end (stops when a fling changes nothing).</summary>
    public RewardsSnapshot FlingToEnd(int max = 15) => FlingUntilStill(FastSwipeUp, max);

    private RewardsSnapshot FlingUntilStill(Action fling, int max)
    {
        var before = Read();
        for (var i = 0; i < max; i++)
        {
            fling();
            Thread.Sleep(400);
            var after = Read();
            if (after.Texts.SequenceEqual(before.Texts) &&
                after.Nodes.Select(n => n.Y1).SequenceEqual(before.Nodes.Select(n => n.Y1)))
            {
                return after;
            }

            before = after;
        }

        return before;
    }

    /// <summary>Scratches the open card: horizontal strokes over the prize area.</summary>
    public void Scratch(int strokes = 6)
    {
        var (w, h) = ScreenSize();
        for (var i = 0; i < strokes; i++)
        {
            var y = h * (50 + (31 * i / Math.Max(1, strokes - 1))) / 100;
            Drag(w * 20 / 100, y, w * 80 / 100, y, 250);
        }
    }

    // ---------- Balance and Home ----------

    private static UiNode? BalanceNode(RewardsSnapshot snapshot)
    {
        var label = snapshot.Node("My Balance");
        return label is null ? null
            : snapshot.Nodes.FirstOrDefault(n => n.Y1 >= label.Y1 + (label.Height / 2) && Number.IsMatch(n.Text));
    }

    /// <summary>"My Balance" of the landing page / Tokens history (the number below it).</summary>
    public static int? Balance(RewardsSnapshot snapshot) => BalanceNode(snapshot) is { } node ? ParseNumber(node.Text) : null;

    /// <summary>The next-voucher message ("You need N tokens..." / "You're eligible for a voucher!").</summary>
    public static string? BalanceMessage(RewardsSnapshot snapshot) =>
        snapshot.Nodes.FirstOrDefault(n => n.Text.StartsWith("You need ", StringComparison.Ordinal) ||
                                           n.Text.StartsWith("You're eligible", StringComparison.Ordinal))?.Text;

    /// <summary>The message the app should show for <paramref name="balance"/>.</summary>
    public string ExpectedBalanceMessage(int balance) => balance >= CheapestVoucher
        ? EligibleMessage
        : $"You need {CheapestVoucher - balance} tokens for your next voucher";

    /// <summary>Taps the bottom bar's Home tab (screens of the other tabs, e.g. Surveys); false when it is not shown.</summary>
    public bool TapHomeTab(RewardsSnapshot snapshot)
    {
        var (_, h) = ScreenSize();
        var tab = snapshot.Nodes.FirstOrDefault(n => n.Clickable && n.Text == "Home" && n.Y1 > h * 80 / 100);
        if (tab is null)
        {
            return false;
        }

        Tap(tab);
        return true;
    }

    /// <summary>Taps the OK ("Ok" on iOS) of a message; false when it has none.</summary>
    public bool TapOk(RewardsSnapshot snapshot) => TapText("OK", snapshot) || TapText("Ok", snapshot);

    /// <summary>Taps the refresh icon right of the balance (the clickable element after the number on its row).</summary>
    public bool TapRefresh(RewardsSnapshot snapshot)
    {
        var value = BalanceNode(snapshot);
        if (value is null)
        {
            return false;
        }

        var icon = snapshot.Nodes.FirstOrDefault(n => n.Clickable && n.X1 >= value.X2 - 4 && n.Y1 < value.Y2 && n.Y2 > value.Y1);
        if (icon is not null)
        {
            Tap(icon);
        }
        else
        {
            TapXy(value.X2 + (value.Height / 2), value.CenterY);
        }

        return true;
    }

    /// <summary>Number of scratchcards the Home button announces (0 without the button, -1 for an unknown text).</summary>
    public static int CardsAnnounced(string? button)
    {
        if (button is null)
        {
            return 0;
        }

        if (button == "You have a scratchcard")
        {
            return 1;
        }

        var match = Regex.Match(button, @"^You have (\d+) scratchcards$");
        return match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
    }

    public bool TapHome(HomeEntry entry, RewardsSnapshot snapshot)
    {
        var node = HomeNode(entry, snapshot);
        if (node is null)
        {
            return false;
        }

        Tap(node);
        return true;
    }

    /// <summary>Swipes the Home banner to its next slide.</summary>
    public bool NextBannerSlide(RewardsSnapshot snapshot)
    {
        var banner = HomeNode(HomeEntry.Banner, snapshot);
        if (banner is null)
        {
            return false;
        }

        var width = banner.X2 - banner.X1;
        Drag(banner.X1 + (width * 85 / 100), banner.CenterY, banner.X1 + (width * 15 / 100), banner.CenterY, 200);
        return true;
    }

    // ---------- Scratchcards ----------

    /// <summary>The "Scratch now" buttons of the fully visible cards, top to bottom, left to right.</summary>
    public static List<UiNode> CardButtons(RewardsSnapshot snapshot)
    {
        var buttons = snapshot.Nodes.Where(n => n.Text == "Scratch now").ToList();
        var full = buttons.Count == 0 ? 0 : buttons.Max(b => b.Height);
        return buttons.Where(b => b.Height >= full * 0.9).OrderBy(b => b.Y1).ThenBy(b => b.X1).ToList();
    }

    /// <summary>Prize of the open card before it is scratched (the app has it in the tree): tokens, 0 for no luck.</summary>
    public static int? CardPrize(RewardsSnapshot snapshot)
    {
        if (snapshot.Texts.Any(t => t.Contains("No luck", StringComparison.Ordinal)))
        {
            return 0;
        }

        var unit = snapshot.Node("tokens");
        var value = unit is null ? null
            : snapshot.Nodes.FirstOrDefault(n => Number.IsMatch(n.Text) && Math.Abs(n.Y2 - unit.Y2) < unit.Height * 3);
        return value is null ? null : ParseNumber(value.Text);
    }

    /// <summary>Tokens shown on the result ("20 tokens" / "0 token").</summary>
    public static int? ResultTokens(RewardsSnapshot snapshot)
    {
        var node = snapshot.Matching(new Regex(@"^\d[\d,]* tokens?$")).FirstOrDefault();
        return node is null ? null : ParseNumber(node.Text.Split(' ')[0]);
    }

    /// <summary>
    /// Counts the cards of the grid: scrolls it in steps shorter than a row and adds up how far the rows moved, so cards
    /// that look the same are not counted twice. Leaves the grid scrolled to its end.
    /// </summary>
    public int CountCards(RewardsSnapshot first)
    {
        var buttons = CardButtons(first);
        var rows = buttons.Select(b => b.Y1).Distinct().OrderBy(y => y).ToList();
        if (rows.Count < 2)
        {
            return buttons.Count;
        }

        var pitch = rows[1] - rows[0];
        var start = rows[0];
        var offset = 0;
        var current = first;
        var (w, _) = ScreenSize();
        for (var step = 0; step < 40; step++)
        {
            var before = CardButtons(current).Select(b => b.Y1).Distinct().OrderBy(y => y).ToList();
            var from = before.Last();
            Drag(w / 2, from, w / 2, from - (pitch * 45 / 100), 500, 200);
            var next = Read();
            var after = CardButtons(next).Select(b => b.Y1).Distinct().OrderBy(y => y).ToList();
            if (after.Count == 0)
            {
                break;
            }

            var moved = before.Select(y => y - after[0]).Where(d => d >= 0).DefaultIfEmpty(0).Min();
            current = next;
            if (moved < 3)
            {
                break;
            }

            offset += moved;
        }

        var index = CardButtons(current).Select(b => (int)Math.Round((b.Y1 + offset - start) / (double)pitch)).ToList();
        var lastRow = index.Max();
        return (lastRow * 2) + index.Count(i => i == lastRow);
    }

    // ---------- Lists ----------

    /// <summary>
    /// Reads a list from where it is to its end: <paramref name="read"/> takes the items of one screen in order, the
    /// screens are joined on their overlap (items compared by <paramref name="key"/>, the item itself when null). Stops
    /// when a scroll shows nothing new.
    /// </summary>
    public List<T> ReadWholeList<T>(RewardsSnapshot first, Func<RewardsSnapshot, List<T>> read, Func<T, object>? key = null,
        bool longScroll = false, int maxScrolls = 80)
    {
        Func<T, object> k = key ?? (item => item!);
        var all = read(first);
        var idle = 0;
        for (var i = 0; i < maxScrolls; i++)
        {
            if (longScroll)
            {
                var (w, h) = ScreenSize();
                Drag(w / 2, h * 85 / 100, w / 2, h * 25 / 100, 400, 150);
            }
            else
            {
                ScrollListDown();
            }

            if (idle > 0)
            {
                Thread.Sleep(1000);
            }

            var snapshot = Read();
            if (Join(all, read(snapshot), k) > 0)
            {
                idle = 0;
                continue;
            }

            // A paged list (iOS Tokens history) loads its next page only after a drag reaches its footer, and slowly on
            // BrowserStack (runs rw_ios_fix3, rw_ios_th4/5): two more drags with a wait, more while it shows "loading".
            idle++;
            if (!ListLoadsPages || (idle >= 3 && !IsLoadingMore(snapshot)) || idle >= 8)
            {
                break;
            }
        }

        return all;
    }

    /// <summary>
    /// The tree keeps the loaded rows below the screen too (iOS Tokens history, artifacts/discovery/th/t07_1.xml: 4 rows), so
    /// a read still overlaps the previous one after a scroll of 60% of the screen.
    /// </summary>
    public virtual bool HistoryRowsOffScreen => false;

    /// <summary>Lists load their next page only once the end of the current one is shown (iOS).</summary>
    protected virtual bool ListLoadsPages => false;

    /// <summary>The list shows its "loading more" footer.</summary>
    protected virtual bool IsLoadingMore(RewardsSnapshot snapshot) => false;

    /// <summary>
    /// Appends the items of <paramref name="page"/> that follow its overlap with the end of <paramref name="all"/>. Without
    /// an overlap only the items not read yet are added, so a screen read twice never doubles the list.
    /// </summary>
    private static int Join<T>(List<T> all, List<T> page, Func<T, object> key)
    {
        var keys = page.Select(key).ToList();
        for (var overlap = Math.Min(all.Count, page.Count); overlap > 0; overlap--)
        {
            if (all.Skip(all.Count - overlap).Select(key).SequenceEqual(keys.Take(overlap)))
            {
                var extra = page.Skip(overlap).ToList();
                all.AddRange(extra);
                return extra.Count;
            }
        }

        var seen = all.Select(key).ToHashSet();
        var fresh = page.Where(item => !seen.Contains(key(item))).ToList();
        all.AddRange(fresh);
        return fresh.Count;
    }

    // ---------- Tokens history ----------

    public sealed record HistoryEntry(string Title, string Subtitle, string Date, int Amount, int BalanceAfter, bool Complete)
    {
        public DateTime Day => DateTime.ParseExact(Date, "dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    private static readonly Regex DatePattern = new(@"^\d\d/\d\d/\d{4}$");
    private static readonly Regex AmountPattern = new(@"^([+-])(\d[\d,]*) tokens?$");
    private static readonly Regex RunningPattern = new(@"^(\d[\d,]*) tokens?$");

    /// <summary>The entries of one Tokens history screen, top to bottom (an entry cut at the top is left out).</summary>
    public static List<HistoryEntry> HistoryEntries(RewardsSnapshot snapshot)
    {
        if (snapshot.Source.Contains("XCUIElementTypeApplication", StringComparison.Ordinal))
        {
            return IosHistoryEntries(snapshot.Source);
        }

        var filterBottom = FilterRow(snapshot)?.Y2 ?? 0;
        var nodes = snapshot.Nodes.Where(n => n.Y1 > filterBottom && n.Text.Length > 0).ToList();
        var entries = new List<HistoryEntry>();
        foreach (var date in nodes.Where(n => DatePattern.IsMatch(n.Text)).OrderBy(n => n.Y1))
        {
            var left = nodes.Where(n => Math.Abs(n.X1 - date.X1) < 8 && n.Y2 <= date.Y1 + 2 && n.Y1 >= date.Y1 - (date.Height * 4))
                .OrderByDescending(n => n.Y1).ToList();
            var subtitle = left.ElementAtOrDefault(0);
            var title = left.ElementAtOrDefault(1);
            var right = nodes.Where(n => n.X1 > date.X2 && n.Y1 >= (title?.Y1 ?? date.Y1) - 4 && n.Y2 <= date.Y2 + 4).ToList();
            var amount = right.FirstOrDefault(n => AmountPattern.IsMatch(n.Text));
            var running = right.FirstOrDefault(n => RunningPattern.IsMatch(n.Text));
            if (title is null && amount is null)
            {
                continue;
            }

            var amountMatch = amount is null ? null : AmountPattern.Match(amount.Text);
            var value = amountMatch is null ? 0
                : ParseNumber(amountMatch.Groups[2].Value) * (amountMatch.Groups[1].Value == "-" ? -1 : 1);
            var after = running is null ? -1 : ParseNumber(RunningPattern.Match(running.Text).Groups[1].Value);
            entries.Add(new HistoryEntry(title?.Text ?? "", subtitle?.Text ?? "", date.Text, value, after,
                title is not null && subtitle is not null && amount is not null && running is not null));
        }

        return entries;
    }

    private static readonly Regex IosStaticText = new(@"<XCUIElementTypeStaticText\b([^>]*)>");
    private static readonly Regex IosRowLabel = new(@"^(?<head>.+?), (?<date>\d\d/\d\d/\d{4}), (?<sign>[+-])(?<amount>\d[\d,]*) tokens?, (?<after>\d[\d,]*) tokens?$");

    /// <summary>
    /// iOS: every loaded row of the list is in the tree with its position, also the rows scrolled off the screen (marked not
    /// visible), and each row has one label "Title, Subtitle, dd/MM/yyyy, +N tokens, B tokens" (artifacts/discovery/th/t07_*).
    /// Reading those labels gives each screen's rows in order without gaps, however far the list moved during the read.
    /// </summary>
    private static List<HistoryEntry> IosHistoryEntries(string source)
    {
        var rows = new List<(int Y, HistoryEntry Entry)>();
        foreach (Match m in IosStaticText.Matches(source))
        {
            var attrs = m.Groups[1].Value;
            var label = Normalize(Html(Regex.Match(attrs, "\\blabel=\"([^\"]*)\"").Groups[1].Value));
            var row = IosRowLabel.Match(label);
            if (!row.Success)
            {
                continue;
            }

            var head = row.Groups["head"].Value;
            var comma = head.IndexOf(", ", StringComparison.Ordinal);
            var title = comma < 0 ? head : head[..comma];
            var subtitle = comma < 0 ? "" : head[(comma + 2)..];
            var amount = ParseNumber(row.Groups["amount"].Value) * (row.Groups["sign"].Value == "-" ? -1 : 1);
            var y = int.TryParse(Regex.Match(attrs, "\\by=\"(-?\\d+)\"").Groups[1].Value, out var v) ? v : 0;
            rows.Add((y, new HistoryEntry(title, subtitle, row.Groups["date"].Value, amount,
                ParseNumber(row.Groups["after"].Value), subtitle.Length > 0)));
        }

        return rows.OrderBy(r => r.Y).Select(r => r.Entry).ToList();
    }

    /// <summary>The type filter (left) and date filter (right) buttons of Tokens history.</summary>
    public static (UiNode? Type, UiNode? Date) Filters(RewardsSnapshot snapshot)
    {
        var row = FilterRow(snapshot);
        if (row is null)
        {
            return (null, null);
        }

        var buttons = snapshot.Nodes.Where(n => n.Clickable && n.Y1 >= row.Y1 - 4 && n.Y2 <= row.Y2 + 4)
            .OrderBy(n => n.X1).ToList();
        return (buttons.FirstOrDefault(), buttons.Count > 1 ? buttons.Last() : null);
    }

    /// <summary>The selected type text ("All" / "Redeemed" / "Credited").</summary>
    public static string? SelectedType(RewardsSnapshot snapshot) => TextInside(snapshot, Filters(snapshot).Type);

    /// <summary>The selected date range text, null when none.</summary>
    public static string? SelectedDateRange(RewardsSnapshot snapshot) => TextInside(snapshot, Filters(snapshot).Date);

    private static string? TextInside(RewardsSnapshot snapshot, UiNode? box) => box is null ? null
        : snapshot.Nodes.FirstOrDefault(n => n != box && n.Text.Length > 0 && n.X1 >= box.X1 - 4 && n.X2 <= box.X2 + 4 &&
                                             n.Y1 >= box.Y1 - 4 && n.Y2 <= box.Y2 + 4)?.Text;

    private static UiNode? FilterRow(RewardsSnapshot snapshot)
    {
        var balance = snapshot.Node("My Balance");
        var types = new[] { "All", "Redeemed", "Credited" };
        var label = snapshot.Nodes.FirstOrDefault(n => types.Contains(n.Text) && (balance is null || n.Y1 > balance.Y2));
        return label is null ? null
            : snapshot.Nodes.Where(n => n.Clickable && n.Y1 <= label.Y1 && n.Y2 >= label.Y2).OrderBy(n => n.Height).FirstOrDefault();
    }

    // ---------- Store and vouchers ----------

    /// <summary>A Store brand; <see cref="Price"/> ("From N tokens") is the part that opens it on both platforms.</summary>
    public sealed record BrandTile(string Brand, int From, UiNode Name, UiNode Price);

    private static readonly Regex FromPattern = new(@"^From (\d[\d,]*) tokens$");

    // The "13 vouchers" header stays on top while the list scrolls and can cover a tile's name (run rw_and_ios1).
    private static readonly Regex CountPattern = new(@"^\d+ vouchers?$");

    /// <summary>The fully visible brand tiles of the Store, in reading order.</summary>
    public static List<BrandTile> BrandTiles(RewardsSnapshot snapshot)
    {
        var tiles = new List<BrandTile>();
        foreach (var from in snapshot.Matching(FromPattern).OrderBy(n => n.Y1).ThenBy(n => n.X1))
        {
            var name = snapshot.Nodes.Where(n => n.Text.Length > 0 && n.Y2 <= from.Y1 + 2 && n.Y1 >= from.Y1 - (from.Height * 3) &&
                                                 n.CenterX > from.X1 - from.Height && n.CenterX < from.X2 + from.Height &&
                                                 !FromPattern.IsMatch(n.Text) && !CountPattern.IsMatch(n.Text))
                .OrderByDescending(n => n.Y1).FirstOrDefault();
            if (name is not null)
            {
                tiles.Add(new BrandTile(name.Text, ParseNumber(FromPattern.Match(from.Text).Groups[1].Value), name, from));
            }
        }

        return tiles;
    }

    public sealed record VoucherValue(string Value, int Tokens, UiNode Node);

    private static readonly Regex PoundPattern = new(@"^£\d+$");
    private static readonly Regex TokensPattern = new(@"^(\d[\d,]*) tokens$");

    /// <summary>The value rows of a brand ("£5" with "3,200 tokens").</summary>
    public static List<VoucherValue> BrandValues(RewardsSnapshot snapshot) =>
        snapshot.Matching(PoundPattern).OrderBy(n => n.Y1)
            .Select(p => (p, t: snapshot.Matching(TokensPattern).FirstOrDefault(t => Math.Abs(t.CenterY - p.CenterY) < p.Height)))
            .Where(x => x.t is not null)
            .Select(x => new VoucherValue(x.p.Text, ParseNumber(TokensPattern.Match(x.t!.Text).Groups[1].Value), x.p))
            .ToList();

    public sealed record VoucherRow(string Value, string Brand, string Date, UiNode Row)
    {
        public bool SameVoucher(VoucherRow other) => Value == other.Value && Brand == other.Brand && Date == other.Date;
    }

    private static readonly Regex RedemptionPattern = new(@"^Redemption date: (\d\d/\d\d/\d{4})$");

    /// <summary>The voucher rows of the Vouchers list on screen, top to bottom.</summary>
    public static List<VoucherRow> VoucherRows(RewardsSnapshot snapshot)
    {
        var rows = new List<VoucherRow>();
        foreach (var date in snapshot.Matching(RedemptionPattern).OrderBy(n => n.Y1))
        {
            var brand = snapshot.Nodes.Where(n => n.Text.Length > 0 && Math.Abs(n.X1 - date.X1) < 8 && n.Y2 <= date.Y1 + 2 &&
                                                  n.Y1 >= date.Y1 - (date.Height * 3))
                .OrderByDescending(n => n.Y1).FirstOrDefault();
            if (brand is null)
            {
                continue; // cut at the top of the screen
            }

            var value = snapshot.Matching(PoundPattern).FirstOrDefault(n => n.X2 < date.X1 && n.Y1 < date.Y2 && n.Y2 > brand.Y1);
            var row = snapshot.Nodes.Where(n => n.Clickable && n.Y1 <= brand.Y1 && n.Y2 >= date.Y2)
                .OrderBy(n => n.Height).FirstOrDefault() ?? brand;
            rows.Add(new VoucherRow(value?.Text ?? "", brand.Text, RedemptionPattern.Match(date.Text).Groups[1].Value, row));
        }

        return rows;
    }

    /// <summary>The value of a "Label:" row of the voucher detail (the text right of it).</summary>
    public static string? DetailValue(RewardsSnapshot snapshot, string label)
    {
        var node = snapshot.Node(label);
        if (node is null)
        {
            return null;
        }

        return snapshot.Nodes.Where(n => n.Text.Length > 0 && n.X1 >= node.X2 && n.Y1 < node.Y2 && n.Y2 > node.Y1)
                   .OrderBy(n => n.X1).FirstOrDefault()?.Text
               ?? snapshot.Nodes.Where(n => n.Text.Length > 0 && n.Y1 >= node.Y2 - 2).OrderBy(n => n.Y1).FirstOrDefault()?.Text;
    }

    // ---------- Surveys (to earn scratchcards) ----------

    /// <summary>
    /// From Home: completes the first Available survey (the one-question test survey 5465) and taps Done. False with the
    /// reason when no survey is Available or it could not be completed. Leaves the app wherever Done goes.
    /// </summary>
    public abstract bool CompleteFirstAvailableSurvey(out string detail);

    protected static string Html(string value) => WebUtility.HtmlDecode(value);
}

public enum HomeEntry
{
    Rewards,
    TokenCard,
    Scratchcards,
    Banner,
    Surveys,
}
