using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Interactions;
using Shoppix.MobileApp.Automation.Pages.Rewards;

namespace Shoppix.MobileApp.Automation.Pages.Notifications;

/// <summary>
/// One notification of the list: heading, message, age ("Just now", "2 min ago"), the icon (iOS only:
/// notifications_&lt;type&gt;_read / _unread), the card button (View voucher, Scratch now, Start now) and where to tap.
/// </summary>
public sealed record NotificationItem(
    string Id,
    string Heading,
    string Message,
    string Time,
    string? Icon,
    string? Button,
    UiNode Body,
    UiNode? ButtonNode,
    bool OnScreen)
{
    /// <summary>Read state from the icon (null when the platform does not tell it, e.g. Android).</summary>
    public bool? Unread => Icon is null ? null : Icon.EndsWith("_unread", StringComparison.Ordinal);
}

/// <summary>One read of the page source: the notifications list (when shown) and the Home bell count.</summary>
public sealed class NotificationsSnapshot
{
    public NotificationsSnapshot(string source, bool isList, List<NotificationItem> items, List<string> texts, int? bellCount,
        string? selectedTab)
    {
        Source = source;
        IsList = isList;
        Items = items;
        Texts = texts;
        BellCount = bellCount;
        SelectedTab = selectedTab;
    }

    /// <summary>The selected bottom tab (Home, History, Receipt, Online, Surveys); null when not shown or not known.</summary>
    public string? SelectedTab { get; }

    public string Source { get; }

    /// <summary>The Notifications screen is shown.</summary>
    public bool IsList { get; }

    /// <summary>The loaded notifications, top first (iOS also has the loaded ones below the screen).</summary>
    public List<NotificationItem> Items { get; }

    /// <summary>Visible texts of the screen, top first.</summary>
    public List<string> Texts { get; }

    /// <summary>Home bell unread count: null when Home's bell is not shown, 0 without a badge.</summary>
    public int? BellCount { get; }

    public bool Has(string text) => Texts.Contains(RewardsPage.Normalize(text));

    public bool HasStarting(string prefix) => Texts.Any(t => t.StartsWith(RewardsPage.Normalize(prefix), StringComparison.Ordinal));

    public NotificationItem? Item(string heading) => Items.FirstOrDefault(i => i.Heading == RewardsPage.Normalize(heading));
}

/// <summary>
/// Home bell and the Notifications screen (discovery artifacts/discovery/nt, sw, np on iOS 13.1.0 (261214103901); an on
/// Android 14.0.0). The whole list is read from one page source; taps go to coordinates of that read.
/// </summary>
public abstract class NotificationsPage : BasePage
{
    /// <summary>Ages the list shows ("Just now", "1 min ago", "3 hrs ago", "Yesterday", "3 days ago").</summary>
    public static readonly Regex Age = new(@"^(Just now|Yesterday|\d+ (min|mins|minute|minutes|hr|hrs|hour|hours|day|days|week|weeks|month|months|year|years) ago)$");

    public const string EmptyTitle = "No notifications yet";
    public const string EmptyText = "Notifications will appear here when there's something new to see.";
    public const string StartSnapping = "Start snapping";

    protected NotificationsPage(AppiumDriver driver) : base(driver)
    {
    }

    /// <summary>Parses the list items (top first) of a page source.</summary>
    protected abstract List<NotificationItem> ParseItems(string source);

    /// <summary>Visible texts (labels / text) of a page source, top first.</summary>
    protected abstract List<string> ParseTexts(string source);

    /// <summary>The source shows the Notifications screen.</summary>
    protected abstract bool IsListSource(string source);

    /// <summary>Home bell count of a page source (null when the bell is not shown, 0 without a badge).</summary>
    protected abstract int? ParseBellCount(string source);

    /// <summary>The selected bottom tab of a page source (null when there is no tab bar or it does not tell).</summary>
    protected virtual string? ParseSelectedTab(string source) => null;

    /// <summary>Taps the Home bell.</summary>
    public abstract void TapBell();

    /// <summary>The Notifications screen's back (top-left).</summary>
    public abstract void BackFromList();

    /// <summary>
    /// The back of the screen a notification opened: its top-left back found in <paramref name="source"/> (the last read),
    /// else the navigation-bar back (Android: the system back).
    /// </summary>
    public abstract void BackFromScreen(string? source = null);

    /// <summary>Top and bottom of the area where list items can be tapped.</summary>
    protected abstract (int Top, int Bottom) ListArea();

    /// <summary>The visible element showing exactly <paramref name="text"/>.</summary>
    protected abstract UiNode? TextNode(string text, string source);

    public NotificationsSnapshot Read()
    {
        var source = PageSource();
        var isList = IsListSource(source);
        return new NotificationsSnapshot(source, isList, isList ? ParseItems(source) : new List<NotificationItem>(),
            ParseTexts(source), isList ? null : ParseBellCount(source), ParseSelectedTab(source));
    }

    public NotificationsSnapshot? WaitFor(Func<NotificationsSnapshot, bool> condition, double timeout)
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

    public void Tap(UiNode node) => TapAt(TapPoint(node));

    public void TapAt((int X, int Y) point) => TapXy(point.X, point.Y);

    /// <summary>Taps the visible element showing exactly <paramref name="text"/>; false when there is none.</summary>
    public bool TapText(string text, NotificationsSnapshot snapshot)
    {
        var node = TextNode(RewardsPage.Normalize(text), snapshot.Source);
        if (node is null)
        {
            return false;
        }

        TapXy(node.CenterX, node.CenterY);
        return true;
    }

    /// <summary>Taps a bottom tab (Home, History, Receipt, Online, Surveys).</summary>
    public virtual void TapTab(string tab)
    {
        var node = TextNode(tab, PageSource());
        if (node is not null)
        {
            TapXy(node.CenterX, node.CenterY);
        }
    }

    /// <summary>Opens the list from Home and waits for it (its items load right after the screen opens).</summary>
    public NotificationsSnapshot? Open(double timeout = 12)
    {
        TapBell();
        var list = WaitFor(s => s.IsList && (s.Items.Count > 0 || s.Has(EmptyTitle)), timeout);
        return list ?? WaitFor(s => s.IsList, 2);
    }

    /// <summary>Pulls the list down from its top so it reloads.</summary>
    public void PullToRefresh()
    {
        var (top, bottom) = ListArea();
        var x = ScreenWidth() / 2;
        Drag(x, top + 20, x, top + ((bottom - top) * 2 / 3), 450, 200);
    }

    /// <summary>Scrolls the list down by most of a screen (it may fling).</summary>
    public void ScrollListDown()
    {
        var (top, bottom) = ListArea();
        var x = ScreenWidth() / 2;
        Drag(x, bottom - 20, x, top + 20, 300, 0);
    }

    /// <summary>Scrolls the list back to its top (stops when a swipe changes nothing).</summary>
    public NotificationsSnapshot ScrollToTop(int max = 8)
    {
        var before = Read();
        for (var i = 0; i < max; i++)
        {
            FastSwipeDown();
            Thread.Sleep(300);
            var after = Read();
            if (SamePositions(before, after))
            {
                return after;
            }

            before = after;
        }

        return before;
    }

    private static bool SamePositions(NotificationsSnapshot a, NotificationsSnapshot b) =>
        a.Items.Select(n => (n.Id, n.Body.Y1)).SequenceEqual(b.Items.Select(n => (n.Id, n.Body.Y1)));

    /// <summary>
    /// Scrolls the list until the first loaded item matching <paramref name="match"/> is inside the list area (its button
    /// when <paramref name="button"/>); when the current read has no such item the search starts from the top. Null when
    /// the list ended without it. <paramref name="start"/> is a read of the list taken just before (saves one read).
    /// </summary>
    public (NotificationItem Item, NotificationsSnapshot Snapshot)? Bring(Func<NotificationItem, bool> match, bool button,
        NotificationsSnapshot? start = null, int maxScrolls = 25)
    {
        var (top, bottom) = ListArea();
        var x = ScreenWidth() / 2;
        var s = start is { IsList: true } ? start : Read();
        if (s.IsList && s.Items.Count == 0 && !s.Has(EmptyTitle))
        {
            // Still loading (Android after a pull down, run nt_and4).
            s = WaitFor(x => !x.IsList || x.Items.Count > 0 || x.Has(EmptyTitle), 6) ?? s;
        }

        var moved = false;
        if (s.IsList && !s.Items.Any(match))
        {
            s = ScrollToTop();
            moved = true;
        }

        for (var i = 0; i <= maxScrolls; i++)
        {
            var item = s.Items.FirstOrDefault(match);
            var target = item is null ? null : button ? item.ButtonNode : item.Body;
            if (item is not null && target is not null)
            {
                var y = TapPoint(target).Y;
                if (item.OnScreen && y >= top + 10 && y <= bottom - 10)
                {
                    if (!moved)
                    {
                        return (item, s);
                    }

                    // The list can still move after a scroll (run nt_ios3: a "Start now" tap hit the next card 58 px
                    // lower): a second read must show the target at the same place.
                    var again = Read();
                    var same = again.Items.FirstOrDefault(n => n.Id == item.Id);
                    var sameTarget = same is null ? null : button ? same.ButtonNode : same.Body;
                    if (same is not null && sameTarget is not null && TapPoint(sameTarget).Y == y)
                    {
                        return (same, again);
                    }

                    s = again;
                    continue;
                }

                // Moves the target to the middle of the list area without a fling.
                var delta = y - ((top + bottom) / 2);
                var from = delta > 0 ? bottom - 10 : top + 10;
                Drag(x, from, x, Math.Clamp(from - delta, top + 10, bottom - 10), 500, 250);
            }
            else
            {
                Drag(x, bottom - 20, x, top + ((bottom - top) / 3), 400, 150);
            }

            Thread.Sleep(300);
            moved = true;
            var next = Read();
            if (!next.IsList || (item is null && SamePositions(s, next)))
            {
                return null;
            }

            s = next;
        }

        return null;
    }

    /// <summary>Where a tap on <paramref name="node"/> lands (a tall button only shows its label at its bottom).</summary>
    public virtual (int X, int Y) TapPoint(UiNode node) => (node.CenterX, node.CenterY);

    private static (object Driver, int Width, int Height)? s_size;

    /// <summary>The window size, read once per driver.</summary>
    protected (int Width, int Height) ScreenSize()
    {
        if (s_size is not { } size || !ReferenceEquals(size.Driver, Driver))
        {
            var s = Driver.Manage().Window.Size;
            s_size = size = (Driver, s.Width, s.Height);
        }

        return (size.Width, size.Height);
    }

    protected int ScreenWidth() => ScreenSize().Width;

    protected void Drag(int x1, int y1, int x2, int y2, int ms, int holdMs)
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

    protected static string Html(string value) => RewardsPage.Normalize(System.Net.WebUtility.HtmlDecode(value));
}
