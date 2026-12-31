using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Interactions;
using Shoppix.MobileApp.Automation.Pages.Rewards;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Receipts;

/// <summary>Screens of the History tab, the Receipt tab (scanner) and the screens they open.</summary>
public enum ReceiptScreen
{
    Unknown,
    Home,
    History,
    SendingReceipts,
    Details,
    ImageFull,
    ChallengeReasons,
    ChallengeDone,
    Store,
    TokensHistory,
    Online,
    OnlineIntro,
    SubmitSheet,
    DateFilterPopup,
    CameraTips,
    Scanner,
    Preview,
    RetakeDialog,
    DontForget,
    NearlyDone,
    Survey,
    Thanks,
    Picker,
    Permission,
}

/// <summary>A control of the scanner flow; each platform says how it is found.</summary>
public enum ScanControl
{
    ScannerBack,
    Shutter,
    Gallery,
    Flash,
    Info,
    Done,
    ModeStandard,
    ModeLong,
    ModeA4,
    Tooltip,
    PreviewBack,
    PreviewHeader,
    PreviewMessage,
    Additional,
    Retake,
    Finish,
    GalleryFinish,
    DialogYes,
    DialogCancel,
    DontForgetYes,
    DontForgetNo,
    DontForgetNeverAgain,
    NearlyDoneGo,
    NearlyDoneNeverAgain,
    SurveyNext,
    ThanksTitle,
    SeeReceipts,
    New,
    ThanksDone,
    ThanksEmail,
    ThanksCopy,
    PermissionAllow,
    PermissionAllowForeground,
    PermissionDeny,
    PermissionDenyForever,
}

/// <summary>One element of a page source read.</summary>
public sealed record RcNode(string Text, string Desc, string Id, string Class, int X1, int Y1, int X2, int Y2, bool Clickable,
    bool Enabled)
{
    public int CenterX => (X1 + X2) / 2;

    public int CenterY => (Y1 + Y2) / 2;

    public int Height => Y2 - Y1;

    public int Width => X2 - X1;

    /// <summary>iOS value (e.g. the text typed in a field).</summary>
    public string Value { get; init; } = "";

    /// <summary>Text, else the accessibility label.</summary>
    public string Label => Text.Length > 0 ? Text : Desc;
}

/// <summary>Kind of a History row.</summary>
public enum ReceiptStatus
{
    Approved,
    Pending,
    Rejected,
    Unknown,
}

/// <summary>A History row: its texts, what they mean and where to tap it.</summary>
public sealed record ReceiptRow(ReceiptStatus Status, string Title, string? Date, string? Amount, string? Tokens, string? Reason,
    IReadOnlyList<string> Texts, RcNode Node)
{
    /// <summary>The type icon (iOS names it: paper_receipt_icon, digital_receipt_icon, forward_email_receipt_icon,
    /// Passive_receipt_icon, nulink_receipt_icon; Android: unknown, null).</summary>
    public string? Icon { get; init; }

    public string Key => string.Join(" | ", Texts);

    public DateTime? PurchaseDate => Date is not null &&
        DateTime.TryParseExact(Date, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    public int? TokenCount => Tokens is not null && Regex.Match(Tokens, @"^\+(\d+) tokens$") is { Success: true } m
        ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)
        : null;
}

/// <summary>One read of the page source: its elements, the screen they make and the History rows.</summary>
public sealed class ReceiptsSnapshot
{
    public ReceiptsSnapshot(string source, List<RcNode> nodes, ReceiptScreen screen, List<ReceiptRow> rows)
    {
        Source = source;
        Nodes = nodes;
        Screen = screen;
        Rows = rows;
        Texts = nodes.Select(n => n.Label).Where(t => t.Length > 0).ToList();
    }

    public string Source { get; }

    public List<RcNode> Nodes { get; }

    public ReceiptScreen Screen { get; }

    public List<ReceiptRow> Rows { get; }

    public List<string> Texts { get; }

    public bool Has(string text) => Texts.Contains(ReceiptsPage.Norm(text));

    public bool HasStarting(string prefix) => Texts.Any(t => t.StartsWith(ReceiptsPage.Norm(prefix), StringComparison.Ordinal));

    public RcNode? Text(string text) => Nodes.FirstOrDefault(n => n.Text == ReceiptsPage.Norm(text)) ??
                                        Nodes.FirstOrDefault(n => n.Desc == ReceiptsPage.Norm(text));

    /// <summary>The value shown right of <paramref name="label"/> on the same line (detail screen).</summary>
    public string? ValueRightOf(string label)
    {
        var l = Text(label);
        return l is null
            ? null
            : Nodes.Where(n => n != l && n.Text.Length > 0 && n.X1 >= l.X2 - 2 && Math.Abs(n.CenterY - l.CenterY) < 20)
                .OrderBy(n => n.X1).FirstOrDefault()?.Text;
    }

    /// <summary>The text right below <paramref name="label"/> (e.g. the date under "Purchase date:").</summary>
    public string? ValueBelow(string label)
    {
        var l = Text(label);
        return l is null
            ? null
            : Nodes.Where(n => n != l && n.Text.Length > 0 && n.Y1 >= l.Y2 - 4 && n.Y1 - l.Y2 < 40 && n.X2 > l.X1)
                .OrderBy(n => n.Y1).FirstOrDefault()?.Text;
    }
}

/// <summary>
/// History tab, receipt details and the Receipt tab (scanner, preview, checks, trip survey, Thanks). Android: the History
/// screens are Jetpack Compose (texts and bounds only, no ids); the scanner flow has resource ids (discovery
/// Docs/Receipts/discovery_android.md, artifacts/discovery/rc). Each screen is read with one page source; taps go to the
/// coordinates of that read.
/// </summary>
public abstract class ReceiptsPage : BasePage
{
    public const string NoResultsTitle = "No Results Found!";
    public const string NoResultsText = "We couldn't find anything matching your search. Please check your spelling and try again.";
    public const string EmptyTitle = "No Receipts Yet!";
    public const string EmptyText = "Your receipt will appear here once you get started. Submit a receipt to earn tokens!";
    public const string PendingText = "Your paper receipt is being reviewed.";

    public static readonly string[] Chips = { "All", "Approved", "Not approved", "Pending" };

    public static readonly string[] DateRanges = { "Last 24 hours", "Last 7 days", "Last 30 days", "Last 60 days", "Last 90 days" };

    public static readonly string[] RejectReasons =
    {
        "Invalid receipt", "Not an approved merchant", "Store name, date or total missing", "From more than 7 days ago",
        "Already snapped before", "Already snapped by a different Shoppix user",
    };

    /// <summary>The forward address of an account (e.g. winter-rain@staging.shoppix.me).</summary>
    public static readonly Regex ForwardAddress = new(@"^[a-z]+-[a-z]+@staging\.shoppix\.me$");

    public static readonly Regex Money = new(@"^£\d+(\.\d{2})?$");

    public static readonly Regex Date = new(@"^\d{2}/\d{2}/\d{4}$");

    protected ReceiptsPage(AppiumDriver driver) : base(driver)
    {
    }

    public static string Norm(string text) => RewardsPage.Normalize(text.Replace("\n", " ").Replace("\\n", " "));

    // ---------- Platform parts ----------

    protected abstract List<RcNode> ParseNodes(string source);

    /// <summary>The node of a scanner-flow control in a read (null when not shown).</summary>
    public abstract RcNode? Control(ScanControl control, ReceiptsSnapshot s);

    /// <summary>The device picker (Android DocumentsUI / iOS Photos) is shown.</summary>
    protected abstract bool IsPicker(ReceiptsSnapshot s);

    /// <summary>The system camera permission prompt is shown.</summary>
    protected abstract bool IsPermissionPrompt(ReceiptsSnapshot s);

    /// <summary>The Home screen (bell / token card) is shown.</summary>
    protected abstract bool IsHome(List<RcNode> nodes);

    /// <summary>Taps a bottom tab: Home, History, Receipt, Online, Surveys.</summary>
    public abstract void TapTab(string tab, ReceiptsSnapshot? s = null);

    /// <summary>The History search field.</summary>
    protected abstract RcNode? SearchField(ReceiptsSnapshot s);

    /// <summary>Opens the picker's folder/list with <paramref name="fileName"/> and returns its tile (null when not offered).</summary>
    public abstract RcNode? FindInPicker(string fileName);

    /// <summary>Back of the platform (Android system back, iOS top-left back of the read).</summary>
    public abstract void Back(ReceiptsSnapshot? s = null);

    /// <summary>Opens the picker's Downloads and tells whether <paramref name="fileName"/> is offered there.</summary>
    public abstract bool DownloadsOffers(string fileName);

    /// <summary>Back to the picker's recent images (after <see cref="DownloadsOffers"/>).</summary>
    public abstract void PickerRecent();

    // ---------- Reads ----------

    public ReceiptsSnapshot Read()
    {
        var source = ReadSource();
        var nodes = ParseNodes(source);
        var tmp = new ReceiptsSnapshot(source, nodes, ReceiptScreen.Unknown, new List<ReceiptRow>());
        var screen = ScreenOf(tmp);
        return new ReceiptsSnapshot(source, nodes, screen, screen == ReceiptScreen.History ? ParseRows(tmp) : new List<ReceiptRow>());
    }

    public ReceiptsSnapshot? WaitFor(Func<ReceiptsSnapshot, bool> condition, double timeout)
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

    public ReceiptsSnapshot? WaitFor(ReceiptScreen screen, double timeout) => WaitFor(s => s.Screen == screen, timeout);

    public ReceiptsSnapshot? WaitForAny(double timeout, params ReceiptScreen[] screens) => WaitFor(s => screens.Contains(s.Screen), timeout);

    private ReceiptScreen ScreenOf(ReceiptsSnapshot s)
    {
        if (IsPermissionPrompt(s))
        {
            return ReceiptScreen.Permission;
        }

        if (IsPicker(s))
        {
            return ReceiptScreen.Picker;
        }

        // Scanner flow overlays sit on top of the preview: most specific first.
        if (Control(ScanControl.ThanksTitle, s) is not null)
        {
            return ReceiptScreen.Thanks;
        }

        if (Control(ScanControl.SurveyNext, s) is not null)
        {
            return ReceiptScreen.Survey;
        }

        if (Control(ScanControl.NearlyDoneGo, s) is not null)
        {
            return ReceiptScreen.NearlyDone;
        }

        if (Control(ScanControl.DontForgetYes, s) is not null)
        {
            return ReceiptScreen.DontForget;
        }

        if (Control(ScanControl.DialogYes, s) is not null && s.Has("Retake"))
        {
            return ReceiptScreen.RetakeDialog;
        }

        if (Control(ScanControl.PreviewHeader, s) is not null)
        {
            return ReceiptScreen.Preview;
        }

        if (Control(ScanControl.Shutter, s) is not null)
        {
            return ReceiptScreen.Scanner;
        }

        if (s.Has("Get the perfect shot"))
        {
            return ReceiptScreen.CameraTips;
        }

        if (s.Has("Date filter") && s.Has("Last 24 hours") && s.Has("Last 90 days"))
        {
            return ReceiptScreen.DateFilterPopup;
        }

        if (s.Has("Submit a receipt") && s.Has("Snap your receipt"))
        {
            return ReceiptScreen.SubmitSheet;
        }

        if (s.Has("Why are you disputing the review of this receipt?"))
        {
            return ReceiptScreen.ChallengeReasons;
        }

        if (s.Has("Challenge Completed!"))
        {
            return ReceiptScreen.ChallengeDone;
        }

        if (s.Has("Sending receipts") && s.Has("Snap it, forward it, upload it"))
        {
            return ReceiptScreen.SendingReceipts;
        }

        if (s.Has("Send your email receipts") && s.Has("Unlock even more tokens!"))
        {
            return ReceiptScreen.OnlineIntro;
        }

        if (s.Has("Get even more tokens"))
        {
            return ReceiptScreen.Online;
        }

        if (s.Has("My Balance") && (s.Has("Tokens history") || s.Has("Token History")))
        {
            return ReceiptScreen.TokensHistory;
        }

        if (s.Has("My Balance") && s.Has("History") && s.Has("Redeem now"))
        {
            return ReceiptScreen.History;
        }

        if (IsImageFull(s))
        {
            return ReceiptScreen.ImageFull;
        }

        if (s.Has("Token summary") || s.Has("Pending approval"))
        {
            return ReceiptScreen.Details;
        }

        if (s.Has("Store") && s.Texts.Any(t => Regex.IsMatch(t, @"^\d+ vouchers?$")))
        {
            return ReceiptScreen.Store;
        }

        return IsHome(s.Nodes) ? ReceiptScreen.Home : ReceiptScreen.Unknown;
    }

    // ---------- History ----------

    /// <summary>The row is fully on screen (safe to tap).</summary>
    public virtual bool FullyShown(ReceiptRow row, ReceiptsSnapshot s) => row.Node.Height >= FullRowHeight;

    /// <summary>Height of a History row that is fully on screen (Android px; iOS pt).</summary>
    public virtual int FullRowHeight => 100;

    /// <summary>Top of the receipts list: below the search field.</summary>
    public int ListTop(ReceiptsSnapshot s) => (SearchField(s)?.Y2 ?? 700) + 25;

    /// <summary>Bottom of the receipts list: above the bottom tabs.</summary>
    public virtual int ListBottom(ReceiptsSnapshot s)
    {
        var bar = s.Nodes.FirstOrDefault(n => n.Id.EndsWith(":id/bottomLayout", StringComparison.Ordinal));
        if (bar is not null)
        {
            return bar.Y1 - 10;
        }

        var tab = s.Nodes.Where(n => n.Text == "Home" && n.Y1 > ScreenHeight() * 3 / 4).Select(n => n.Y1).DefaultIfEmpty(ScreenHeight() - 230).Min();
        return tab - 100;
    }

    protected virtual List<ReceiptRow> ParseRows(ReceiptsSnapshot s)
    {
        var top = ListTop(s) - 20;
        var (w, _) = ScreenSize();
        var rows = new List<ReceiptRow>();
        foreach (var card in s.Nodes.Where(n => n.Clickable && n.X1 <= w / 15 && n.X2 >= w * 14 / 15 && n.Y1 >= top && n.Height > 40)
                     .OrderBy(n => n.Y1))
        {
            var texts = s.Nodes.Where(n => n != card && n.Text.Length > 0 && n.X1 >= card.X1 && n.X2 <= card.X2 &&
                                           n.CenterY >= card.Y1 && n.CenterY <= card.Y2)
                .OrderBy(n => n.Y1).ThenBy(n => n.X1).Select(n => n.Text).ToList();
            if (texts.Count == 0)
            {
                continue;
            }

            rows.Add(MakeRow(texts, card));
        }

        return rows;
    }

    protected static ReceiptRow MakeRow(List<string> texts, RcNode node)
    {
        if (texts[0] is "Processing..." or "Being reviewed" or "Your challenge is under review…" or "Your challenge is under review...")
        {
            return new ReceiptRow(ReceiptStatus.Pending, texts[0], null, null, null, texts.ElementAtOrDefault(1), texts, node);
        }

        if (texts[0] == "Not approved")
        {
            return new ReceiptRow(ReceiptStatus.Rejected, texts[0], null, null, null, texts.ElementAtOrDefault(1), texts, node);
        }

        var date = texts.FirstOrDefault(t => Date.IsMatch(t));
        var amount = texts.FirstOrDefault(t => t.StartsWith('£'));
        var tokens = texts.FirstOrDefault(t => t.EndsWith(" tokens", StringComparison.Ordinal));
        var title = texts.FirstOrDefault(t => t != date && t != amount && t != tokens) ?? "";
        return new ReceiptRow(tokens is null && date is null ? ReceiptStatus.Unknown : ReceiptStatus.Approved, title, date, amount,
            tokens, null, texts, node);
    }

    /// <summary>Why a row is not complete for its status (null when it is).</summary>
    public static string? RowProblem(ReceiptRow r, DateTime today) => r.Status switch
    {
        ReceiptStatus.Pending => r.Reason == PendingText ? null : $"pending row without \"{PendingText}\"",
        ReceiptStatus.Rejected => RejectReasons.Contains(r.Reason) ? null : $"unknown reject reason \"{r.Reason}\"",
        ReceiptStatus.Approved when r.Title.Length == 0 => "no store",
        ReceiptStatus.Approved when r.PurchaseDate is not { } d => "no purchase date dd/MM/yyyy",
        ReceiptStatus.Approved when r.PurchaseDate > today => "purchase date in the future",
        ReceiptStatus.Approved when r.Amount is null || !Money.IsMatch(r.Amount) => $"no £ total (\"{r.Amount}\")",
        ReceiptStatus.Approved when r.TokenCount is null => $"no \"+N tokens\" (\"{r.Tokens}\")",
        ReceiptStatus.Approved => null,
        _ => "neither approved, pending nor rejected",
    };

    /// <summary>
    /// The rows of up to <paramref name="screens"/> screens of the list, top first, starting where the list is. A slow drag
    /// of a fixed distance (no fling); the distance really moved is measured from rows found on both reads.
    /// </summary>
    public List<ReceiptRow> CollectRows(int screens, ReceiptsSnapshot? start = null)
    {
        var s = start is { Screen: ReceiptScreen.History } ? start : Read();
        // Rows cut by the list edges are left out (read whole on the next screen).
        var rows = s.Rows.Where(r => FullyShown(r, s)).ToList();
        var top = ListTop(s);
        var bottom = ListBottom(s);
        var distance = (bottom - top) * 4 / 5;
        var x = ScreenSize().Width / 2;
        for (var i = 1; i < screens; i++)
        {
            Drag(x, bottom - 10, x, bottom - 10 - distance, 500, 250);
            var next = Read();
            if (next.Screen != ReceiptScreen.History || SameRows(s, next))
            {
                break;
            }

            var shift = MeasuredShift(s, next) ?? distance;
            var full = s.Rows.Where(r => FullyShown(r, s)).ToList();
            var lastY = full.Count > 0 ? full[^1].Node.Y1 : top;
            rows.AddRange(next.Rows.Where(r => FullyShown(r, next) && r.Node.Y1 > lastY - shift + 20));
            s = next;
        }

        return rows;
    }

    private static bool SameRows(ReceiptsSnapshot a, ReceiptsSnapshot b) =>
        a.Rows.Select(r => (r.Key, r.Node.Y1)).SequenceEqual(b.Rows.Select(r => (r.Key, r.Node.Y1)));

    /// <summary>
    /// Number of rows in the list (the list at its top). Rows can be identical ("Processing..."), so rows cannot be matched
    /// between reads: each slow drag moves the list by less than one row pitch, and the distance it really moved is the
    /// change of the row positions modulo the pitch (unique below one pitch).
    /// </summary>
    public int CountRows(ReceiptsSnapshot? start = null)
    {
        var s = start is { Screen: ReceiptScreen.History } ? start : Read();
        var full = s.Rows.Where(r => r.Node.Height >= FullRowHeight).ToList();
        if (s.Rows.Count == 0)
        {
            return 0;
        }

        var pitch = full.Count >= 2 ? full[1].Node.Y1 - full[0].Node.Y1 : FullRowHeight * 13 / 10;
        var bottom = ListBottom(s);

        // The whole list fits: free space below its last row (one read, no drag).
        if (s.Rows[^1].Node.Y2 < bottom - pitch / 2)
        {
            return s.Rows.Count;
        }

        var firstY = s.Rows[0].Node.Y1;
        var x = ScreenSize().Width / 2;
        var scrolled = 0;
        for (var i = 0; i < 60; i++)
        {
            Drag(x, bottom - 20, x, bottom - 20 - pitch * 4 / 5, 900, 250);
            var next = Read();
            if (next.Screen != ReceiptScreen.History || next.Rows.Count == 0)
            {
                break;
            }

            // Compare the first fully visible row (the top one is cut while it scrolls out).
            var a = s.Rows.Where(r => r.Node.Height >= FullRowHeight).Select(r => r.Node.Y1).DefaultIfEmpty(-1).First();
            var b = next.Rows.Where(r => r.Node.Height >= FullRowHeight).Select(r => r.Node.Y1).DefaultIfEmpty(-1).First();
            var moved = a < 0 || b < 0 ? 0 : ((a - b) % pitch + pitch) % pitch;
            s = next;
            if (moved == 0)
            {
                break;
            }

            scrolled += moved;
        }

        var last = s.Rows[^1].Node.Y1;
        return (int)Math.Round((last - firstY + scrolled) / (double)pitch) + 1;
    }

    private int? MeasuredShift(ReceiptsSnapshot a, ReceiptsSnapshot b)
    {
        Dictionary<string, List<int>> Full(ReceiptsSnapshot s) => s.Rows.Where(r => r.Node.Height >= FullRowHeight)
            .GroupBy(r => r.Key).ToDictionary(g => g.Key, g => g.Select(r => r.Node.Y1).ToList());
        var pa = Full(a);
        var pb = Full(b);
        var shifts = pb.Where(kv => kv.Value.Count == 1 && pa.TryGetValue(kv.Key, out var y) && y.Count == 1)
            .Select(kv => pa[kv.Key][0] - kv.Value[0]).Where(d => d >= 0).ToList();
        return shifts.Count == 0 ? null : shifts.GroupBy(d => d).OrderByDescending(g => g.Count()).First().Key;
    }

    /// <summary>
    /// Scrolls the list back to its top. With <paramref name="top"/> (a read taken at the top) one fling is checked against
    /// it, else it stops when a swipe changes nothing.
    /// </summary>
    public ReceiptsSnapshot ScrollToTop(ReceiptsSnapshot? start = null, ReceiptsSnapshot? top = null)
    {
        var s = start ?? Read();
        var listTop = ListTop(s);
        var bottom = ListBottom(s);
        var x = ScreenSize().Width / 2;
        for (var i = 0; i < 25; i++)
        {
            Drag(x, listTop + 20, x, bottom - 20, 150, 0);
            Thread.Sleep(250);
            var next = Read();
            if (SameRows(s, next) || (top is not null && top.Rows.Count > 0 && SameRows(top, next)))
            {
                return next;
            }

            s = next;
        }

        return s;
    }

    /// <summary>Pulls the list down from its top so it reloads, then waits for its rows.</summary>
    public ReceiptsSnapshot PullToRefresh(ReceiptsSnapshot s)
    {
        var top = ListTop(s);
        var x = ScreenSize().Width / 2;
        Drag(x, top + 10, x, top + 560, 450, 200);
        Thread.Sleep(1500);
        return WaitFor(x2 => x2.Screen == ReceiptScreen.History && (x2.Rows.Count > 0 || x2.Has(EmptyTitle)), 10) ?? Read();
    }

    /// <summary>The selected status chips, from the chip colour (the tree does not tell): one screenshot.</summary>
    public virtual List<string> SelectedChips(ReceiptsSnapshot s)
    {
        var image = PngImage.Decode(Driver.GetScreenshot().AsByteArray);
        var selected = new List<string>();
        foreach (var chip in Chips)
        {
            var node = s.Nodes.FirstOrDefault(n => n.Text == chip && n.Y2 < ListTop(s));
            if (node is null)
            {
                continue;
            }

            // The chip background reaches ~20 px left of its text; navy (41, 68, 134) when selected, near white when not.
            var x = Math.Max(1, node.X1 - 10) * image.Width / ScreenSize().Width;
            var y = node.CenterY * image.Height / ScreenHeight();
            var (r, g, b) = image.Pixel(x, y);
            if (b > 100 && r < 90 && g < 110)
            {
                selected.Add(chip);
            }
        }

        return selected;
    }

    /// <summary>The date range shown on the filter button (null: no range, the plain filter icon).</summary>
    public string? SelectedRange(ReceiptsSnapshot s)
    {
        var field = SearchField(s);
        return field is null
            ? null
            : s.Nodes.FirstOrDefault(n => DateRanges.Contains(n.Text) && n.X1 >= field.X1 && n.CenterY > field.Y1 && n.CenterY < field.Y2)?.Text;
    }

    /// <summary>Taps the date filter (icon or range button) and waits for its popup.</summary>
    public ReceiptsSnapshot? OpenDateFilter(ReceiptsSnapshot s)
    {
        var range = SelectedRange(s);
        var node = range is not null ? s.Nodes.First(n => n.Text == range && n.Y1 > (SearchField(s)?.Y1 ?? 0) - 5)
            : DateFilterIcon(s);
        if (node is null)
        {
            return null;
        }

        TapXy(node.CenterX, node.CenterY);
        return WaitFor(ReceiptScreen.DateFilterPopup, 5);
    }

    /// <summary>The reset icon of the date filter popup (not the balance refresh icon, which has the same label).</summary>
    public virtual RcNode? PopupReset(ReceiptsSnapshot popup)
    {
        var title = popup.Text("Date filter");
        return popup.Nodes.Where(n => n.Desc == "Reset date filter" && title is not null && Math.Abs(n.CenterY - title.CenterY) < 40)
            .FirstOrDefault();
    }

    /// <summary>
    /// Types <paramref name="text"/> in the search field, replacing what is there: a text already typed is removed with
    /// the field's clear icon first (Android Compose appends on set-text). Android set-text needs no focus, so usually no
    /// keyboard opens; the keyboard is closed only when one is shown.
    /// </summary>
    public void Search(string text, ReceiptsSnapshot s)
    {
        var element = FindAll(SearchLocator).FirstOrDefault() ?? throw new InvalidOperationException("History search field not found");
        if (Driver is OpenQA.Selenium.Appium.iOS.IOSDriver)
        {
            element.Click();
            element.Clear();
            // The keyboard's search key closes the keyboard.
            element.SendKeys(text + "\n");
            return;
        }

        if (s.Nodes.FirstOrDefault(n => n.Desc == "Clear search") is { } clear)
        {
            Tap(clear);
            Thread.Sleep(300);
        }

        element.SendKeys(text);
        HideKeyboard();
    }

    protected abstract OpenQA.Selenium.By SearchLocator { get; }

    /// <summary>Session settings for fast reads, set once per session (Android: no idle wait).</summary>
    public virtual void StartSession()
    {
    }

    /// <summary>Puts the session settings of <see cref="StartSession"/> back.</summary>
    public virtual void EndSession()
    {
    }

    /// <summary>The page source of one read (iOS: without the attributes the Receipts reads do not use).</summary>
    protected virtual string ReadSource() => PageSource();

    /// <summary>The date filter icon of History (no range picked).</summary>
    public virtual RcNode? DateFilterIcon(ReceiptsSnapshot s) => s.Nodes.FirstOrDefault(n => n.Desc == "Date filter");

    /// <summary>The full screen receipt image is shown.</summary>
    protected virtual bool IsImageFull(ReceiptsSnapshot s) =>
        s.Nodes.Any(n => n.Desc == "Receipt image") && !s.Has("Receipt image preview");

    /// <summary>The receipt image of the details (null when none is shown).</summary>
    public virtual RcNode? ReceiptImage(ReceiptsSnapshot s) => s.Nodes.FirstOrDefault(n => n.Desc == "Receipt image");

    /// <summary>Taps the receipt image of the details.</summary>
    public virtual void TapReceiptImage(ReceiptsSnapshot s) => ClickLabel("Receipt image");

    /// <summary>The token balance Home shows.</summary>
    public virtual string? HomeBalance(ReceiptsSnapshot s) =>
        s.Nodes.FirstOrDefault(n => n.Id.EndsWith("token_counter_value", StringComparison.Ordinal))?.Text;

    /// <summary>What tells the flash setting (Android: the icon pixels; iOS: the button name).</summary>
    public virtual string FlashState(RcNode flash) => AreaFingerprint(flash);

    /// <summary>The back arrow of History (iOS has none).</summary>
    public virtual RcNode? HistoryBackArrow(ReceiptsSnapshot s) => s.Nodes.FirstOrDefault(n => n.Desc == "Back" && n.Y2 < ScreenHeight() / 6);

    public void HideKeyboard()
    {
        try
        {
            if (Driver is OpenQA.Selenium.Appium.Android.AndroidDriver android && !android.IsKeyboardShown())
            {
                return;
            }

            if (Driver is OpenQA.Selenium.Appium.iOS.IOSDriver)
            {
                // iOS: the keyboard's search / done key (hideKeyboard is unreliable on a real iPhone).
                var key = Driver.FindElements(OpenQA.Selenium.By.XPath(
                    "//XCUIElementTypeKeyboard//XCUIElementTypeButton[@name='search' or @name='Search' or @name='Done' or @name='return']"));
                if (key.Count > 0)
                {
                    key[0].Click();
                }

                return;
            }

            Driver.HideKeyboard();
        }
        catch
        {
            // no keyboard
        }
    }

    // ---------- Taps ----------

    public void Tap(RcNode node) => TapXy(node.CenterX, node.CenterY);

    /// <summary>Taps a survey choice: its radio button on iOS (the text next to it does not select), the text on Android.</summary>
    public bool TapChoice(string text, ReceiptsSnapshot s)
    {
        var label = s.Text(text);
        var radio = label is null || TestHost.Platform != MobilePlatform.Ios
            ? null
            : s.Nodes.FirstOrDefault(n => n.Class == "Button" && Math.Abs(n.CenterY - label.CenterY) < 20 && n.X2 <= label.X1 + 5);
        if (radio is null)
        {
            return TapText(text, s);
        }

        Tap(radio);
        return true;
    }

    /// <summary>Taps a status chip (above the list: a rejected row also shows "Not approved"); false when not shown.</summary>
    public bool TapChip(string chip, ReceiptsSnapshot s)
    {
        var top = ListTop(s);
        var node = s.Nodes.Where(n => n.Text == chip && n.Y2 <= top).OrderBy(n => n.Class == "Button" ? 0 : 1).FirstOrDefault();
        if (node is null)
        {
            return false;
        }

        Tap(node);
        return true;
    }

    /// <summary>Taps a range of the open date filter popup (the lowest node with its text: the filter button above the
    /// popup shows the picked range too); false when the popup has none.</summary>
    public bool TapRange(string range, ReceiptsSnapshot popup)
    {
        var node = popup.Nodes.Where(n => n.Text == range).OrderByDescending(n => n.CenterY).FirstOrDefault();
        if (node is null)
        {
            return false;
        }

        Tap(node);
        return true;
    }

    /// <summary>Taps the element showing exactly <paramref name="text"/> (text or accessibility label); false when there is none.</summary>
    public bool TapText(string text, ReceiptsSnapshot s)
    {
        var node = s.Text(text);
        if (node is null)
        {
            return false;
        }

        if (TestHost.Platform == MobilePlatform.Ios)
        {
            // iOS keeps off-screen elements in the source: scrolled into view first.
            var height = ScreenHeight();
            for (var i = 0; i < 4 && node is not null && (node.CenterY > height - 110 || node.CenterY < 110); i++)
            {
                if (node.CenterY > height - 110)
                {
                    SwipeUp();
                }
                else
                {
                    SwipeDown();
                }

                Thread.Sleep(400);
                node = Read().Text(text);
            }

            if (node is null)
            {
                return false;
            }

            Console.WriteLine($"[tap] \"{text}\" -> {node.Class} '{node.Text}'/'{node.Desc}' @{node.X1},{node.Y1} {node.Width}x{node.Height}");
        }

        Tap(node);
        return true;
    }

    public bool TapControl(ScanControl control, ReceiptsSnapshot s)
    {
        var node = Control(control, s);
        if (node is null)
        {
            return false;
        }

        Tap(node);
        return true;
    }

    /// <summary>An element click by accessibility label (when a coordinate gesture is ignored).</summary>
    public void ClickLabel(string label, double timeout = 5) => FindClickable(AppiumBy.AccessibilityId(label), timeout).Click();

    /// <summary>An element click (some native buttons, e.g. Flash, ignore a coordinate gesture); a tap where there is no id.</summary>
    public virtual void Click(ScanControl control, ReceiptsSnapshot s) => TapControl(control, s);

    /// <summary>A small screenshot fingerprint of <paramref name="node"/>'s area (e.g. the flash icon, which has no state).</summary>
    public string AreaFingerprint(RcNode node)
    {
        var image = PngImage.Decode(Driver.GetScreenshot().AsByteArray);
        var sx = (double)image.Width / ScreenSize().Width;
        var sy = (double)image.Height / ScreenHeight();
        var sb = new System.Text.StringBuilder();
        for (var y = node.Y1 + 4; y < node.Y2 - 4; y += 4)
        {
            for (var x = node.X1 + 4; x < node.X2 - 4; x += 4)
            {
                var (r, g, b) = image.Pixel((int)(x * sx), (int)(y * sy));
                sb.Append((r + g + b) / 3 > 160 ? '1' : '0');
            }
        }

        return sb.ToString();
    }

    public string Clipboard()
    {
        try
        {
            return ((OpenQA.Selenium.Appium.Interfaces.IHasClipboard)Driver).GetClipboardText();
        }
        catch (Exception ex)
        {
            return "(clipboard not readable: " + ex.Message.Split('\n')[0] + ")";
        }
    }

    // ---------- Gestures ----------

    /// <summary>Slow drag up by half a screen (Compose pages do not scroll with UiScrollable).</summary>
    public void SwipeUp()
    {
        var (w, h) = ScreenSize();
        Drag(w / 2, h * 8 / 10, w / 2, h * 3 / 10, 500, 150);
    }

    /// <summary>Quick drag down (content back towards its top).</summary>
    public void SwipeDown()
    {
        var (w, h) = ScreenSize();
        Drag(w / 2, h * 2 / 10, w / 2, h * 8 / 10, 200, 0);
        Thread.Sleep(300);
    }

    private static (object Driver, int Width, int Height)? s_size;

    protected (int Width, int Height) ScreenSize()
    {
        if (s_size is not { } size || !ReferenceEquals(size.Driver, Driver))
        {
            var s = Driver.Manage().Window.Size;
            s_size = size = (Driver, s.Width, s.Height);
        }

        return (size.Width, size.Height);
    }

    protected int ScreenHeight() => ScreenSize().Height;

    public void Drag(int x1, int y1, int x2, int y2, int ms, int holdMs)
    {
        var finger = new PointerInputDevice(PointerKind.Touch, "finger");
        var drag = new ActionSequence(finger, 0);
        drag.AddAction(finger.CreatePointerMove(CoordinateOrigin.Viewport, x1, y1, TimeSpan.Zero));
        drag.AddAction(finger.CreatePointerDown(MouseButton.Left));
        drag.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(50)));
        drag.AddAction(finger.CreatePointerMove(CoordinateOrigin.Viewport, x2, y2, TimeSpan.FromMilliseconds(ms)));
        if (holdMs > 0)
        {
            drag.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(holdMs)));
        }

        drag.AddAction(finger.CreatePointerUp(MouseButton.Left));
        Driver.PerformActions(new List<ActionSequence> { drag });
    }

    protected static string Html(string value) => Norm(System.Net.WebUtility.HtmlDecode(value));
}
