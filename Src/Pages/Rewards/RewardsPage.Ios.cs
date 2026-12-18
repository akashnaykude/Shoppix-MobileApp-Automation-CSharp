using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Core;

namespace Shoppix.MobileApp.Automation.Pages.Rewards;

/// <summary>
/// iOS Rewards (SwiftUI, probes artifacts/discovery/ri and re2, 15/12/2026): page-source parsing (label and frame), Home
/// read from its labels, the navigation-bar back of the last read. Differences from Android: "Token History" title,
/// "View store", "Ok" on the device-change message, a card's prize only in the tree once scratched.
/// </summary>
public sealed class RewardsPageIos : RewardsPage
{
    private static readonly Regex NodePattern = new(@"<(XCUIElementType\w+) ([^>]*?)/?>", RegexOptions.Compiled);
    private static readonly Regex TokenCard = new(@"^You've got (\d[\d,]*) tokens");
    private static readonly Regex ScratchButton = new(@"^You have (a|\d+) scratchcards?$");
    private static readonly HashSet<string> BackNames = new() { "chevron.left", "backArrowWhite", "Back" };

    // Height of the Home banner above its page indicator (probe ri/i06: indicator 284-310, banner from about 141).
    private const int BannerHeight = 165;

    public RewardsPageIos(AppiumDriver driver) : base(driver)
    {
    }

    public override bool PrizeShownBeforeScratch => false;

    private static UiNode? RewardsButton(IEnumerable<UiNode> nodes) =>
        nodes.FirstOrDefault(n => n.Clickable && n.Text == "Rewards" && n.Y2 < 130);

    protected override bool IsHome(List<UiNode> nodes) =>
        RewardsButton(nodes) is not null && nodes.Any(n => n.Clickable && n.Text == "Menu");

    protected override bool ListLoadsPages => true;

    public override bool HistoryRowsOffScreen => true;

    // Tokens history footer (pointsHistory.loadMore, artifacts/discovery/th/t07_3.xml); hidden while nothing loads.
    protected override bool IsLoadingMore(RewardsSnapshot snapshot) => snapshot.Has("Loading more tokens...");

    protected override bool IsScrolledStore(List<UiNode> nodes) => nodes.Any(n => n.Desc == "rewardsStore.list");

    public override UiNode? HomeNode(HomeEntry entry, RewardsSnapshot snapshot)
    {
        var nodes = snapshot.Nodes;
        switch (entry)
        {
            case HomeEntry.Rewards:
                return RewardsButton(nodes);
            case HomeEntry.TokenCard:
                return nodes.FirstOrDefault(n => n.Clickable && TokenCard.IsMatch(n.Text));
            case HomeEntry.Scratchcards:
                return nodes.FirstOrDefault(n => n.Clickable && ScratchButton.IsMatch(n.Text));
            case HomeEntry.Banner:
                // The slides are images without elements: the banner is the area above its page indicator.
                var indicator = nodes.FirstOrDefault(n => Regex.IsMatch(n.Text, @"^page \d+ of \d+$"));
                return indicator is null ? null
                    : indicator with { Y1 = Math.Max(indicator.Y2 - BannerHeight, 0), Clickable = true };
            default:
                return nodes.FirstOrDefault(n => n.Clickable && n.Text == "Surveys" && n.Y1 > 600);
        }
    }

    public override int? HomeBalance(RewardsSnapshot snapshot)
    {
        var match = snapshot.Nodes.Select(n => TokenCard.Match(n.Text)).FirstOrDefault(m => m.Success);
        return match is null ? null : ParseNumber(match.Groups[1].Value);
    }

    public override string? HomeBalanceMessage(RewardsSnapshot snapshot)
    {
        var card = HomeNode(HomeEntry.TokenCard, snapshot);
        return card is null ? null
            : snapshot.Nodes.FirstOrDefault(n => !n.Clickable && n.Text.Length > 0 && !TokenCard.IsMatch(n.Text) &&
                                                 n.Y1 >= card.Y1 && n.Y2 <= card.Y2 && n.X1 >= card.X1 && n.X2 <= card.X2)?.Text;
    }

    public override string? HomeScratchButton(RewardsSnapshot snapshot) => HomeNode(HomeEntry.Scratchcards, snapshot)?.Text;

    protected override List<UiNode> ParseNodes(string source)
    {
        var nodes = new List<UiNode>();
        foreach (Match m in NodePattern.Matches(source))
        {
            var attrs = m.Groups[2].Value;
            int Int(string name) => int.TryParse(Attr(attrs, name), out var v) ? v : 0;
            var (x, y) = (Int("x"), Int("y"));
            var visible = Attr(attrs, "visible");

            // The lean source has no "visible": a node is on screen when its frame is (the same for the nodes of this screen,
            // which only leaves out the ones scrolled or paged away).
            if (visible == "false" || (visible.Length == 0 && !OnScreen(x, y, Int("width"), Int("height"))))
            {
                continue;
            }
            var type = m.Groups[1].Value;

            // The Home banner's page indicator has its "page 1 of 3" only as its value.
            var label = Attr(attrs, "label");
            if (label.Length == 0 && type == "XCUIElementTypePageIndicator")
            {
                label = Attr(attrs, "value");
            }

            nodes.Add(new UiNode(
                Normalize(Html(label)),
                Normalize(Html(Attr(attrs, "name"))),
                "",
                x, y, x + Int("width"), y + Int("height"),
                type is "XCUIElementTypeButton" or "XCUIElementTypeCell" or "XCUIElementTypeLink"));
        }

        return nodes;
    }

    private bool OnScreen(int x, int y, int width, int height)
    {
        var (w, h) = ScreenSize();
        return width > 0 && height > 0 && x < w && x + width > 0 && y < h && y + height > 0;
    }

    /// <summary>
    /// Rewards reads the lean source (no visible / accessible / enabled / index / traits): ~3x faster on BrowserStack. A modal
    /// (an alert or an "OK" message) hides the screen below it only through "visible" (run rw_ios_f3: the redeem messages
    /// were not recognised), so such a read is taken again with the full source.
    /// </summary>
    protected override string ReadSource()
    {
        try
        {
            IosSourceMode.Lean(Driver);
            var source = Driver.PageSource ?? "";
            if (ModalPattern.IsMatch(source))
            {
                IosSourceMode.Full(Driver);
                source = Driver.PageSource ?? "";
            }

            return source;
        }
        catch
        {
            return "";
        }
    }

    private static readonly Regex ModalPattern = new("<XCUIElementTypeAlert\\b|<XCUIElementTypeButton\\b[^>]*\\blabel=\"O[Kk]\"", RegexOptions.Compiled);

    private static string Attr(string attrs, string name)
    {
        var match = Regex.Match(attrs, $"\\b{Regex.Escape(name)}=\"([^\"]*)\"");
        return match.Success ? match.Groups[1].Value : "";
    }

    /// <summary>The back button of the last read (one tap, no lookup); a lookup when that read had none.</summary>
    public override void Back()
    {
        var back = LastSnapshot?.Nodes.FirstOrDefault(n => n.Clickable && n.Y2 < 130 && (BackNames.Contains(n.Desc) || n.Text == "Back"));
        if (back is not null)
        {
            Tap(back);
            return;
        }

        IosTapNavBack();
    }

    /// <summary>
    /// From Home: the Surveys tab, the first Available survey, Begin, its one question (the Tivian web page is in the tree
    /// on iOS: an option switch and CONTINUE), Done, then the Home tab (probe rs/s01-s06, 15/12/2026).
    /// </summary>
    public override bool CompleteFirstAvailableSurvey(out string detail)
    {
        detail = "";
        if (!TapHome(HomeEntry.Surveys, Read()))
        {
            detail = "the Surveys tab was not on Home";
            return false;
        }

        static bool IsList(RewardsSnapshot s) => s.Has("Surveys") && s.Nodes.Any(n => n.Text.StartsWith("Available", StringComparison.Ordinal) ||
                                                                                     n.Text.StartsWith("You have no surveys", StringComparison.Ordinal));

        var list = WaitFor(s => IsList(s) || s.Has("Share your opinion, earn tokens"), 15);
        if (list is not null && list.Has("Share your opinion, earn tokens"))
        {
            Back();
            list = WaitFor(IsList, 10);
        }

        // Without an Available survey the list is not recognised within the wait (its empty text is not known on iOS).
        var available = list?.Nodes.FirstOrDefault(n => n.Text.StartsWith("Available", StringComparison.Ordinal));
        if (available is null)
        {
            detail = "no Available survey";
            TapHomeTab(Read());
            return false;
        }

        var (w, _) = ScreenSize();
        TapXy(w / 2, available.CenterY);
        var begin = WaitFor(s => s.Has("Begin"), 10);
        if (begin is null)
        {
            detail = "the survey detail did not open";
            return false;
        }

        TapText("Begin", begin);
        var question = WaitFor(s => s.Has("Select data") && Continue(s) is not null, 20);
        var option = question is null ? null : FirstOption(question);
        if (option is null)
        {
            detail = "the survey question did not show";
            return false;
        }

        Tap(option);
        Tap(Continue(question!)!);
        var done = WaitFor(s => s.Has("Survey Complete") && s.Has("Done"), 25);
        if (done is null)
        {
            detail = "the survey did not reach \"Survey Complete\"";
            return false;
        }

        TapText("Done", done);

        // A tap while the list is still coming back can be lost: tapped again until Home shows.
        for (var i = 0; i < 3 && Read().Screen != RewardsScreen.Home; i++)
        {
            TapHomeTab(WaitFor(IsList, 6) ?? Read());
            WaitFor(s => s.Screen == RewardsScreen.Home, 4);
        }

        return true;
    }

    private static UiNode? Continue(RewardsSnapshot s) => s.Nodes.FirstOrDefault(n => n.Clickable && n.Text.EndsWith("CONTINUE", StringComparison.Ordinal));

    /// <summary>The first answer of the question: the first option row below "Select data".</summary>
    private static UiNode? FirstOption(RewardsSnapshot s)
    {
        var title = s.Node("Select data");
        return title is null ? null
            : s.Nodes.Where(n => n.Text.Length > 0 && n.Y1 >= title.Y2 && n.Height >= 40 && n.Height < 100).OrderBy(n => n.Y1).FirstOrDefault();
    }

}
