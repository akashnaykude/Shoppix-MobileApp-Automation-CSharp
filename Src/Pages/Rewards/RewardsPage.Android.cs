using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Rewards;

/// <summary>
/// Android Rewards: Home ids (View-based Home), Compose Rewards screens read from texts and bounds
/// (artifacts/discovery/rw, rp), hardware back, and the survey flow of the Surveys tab (artifacts/tools/do_survey.ps1).
/// </summary>
public sealed class RewardsPageAndroid : RewardsPage
{
    private const string Pkg = "com.kantarworldpanel.shoppix:id/";

    private static readonly Regex NodePattern = new(@"<([\w.]+) ([^>]*?)/?>", RegexOptions.Compiled);
    private static readonly Regex BoundsPattern = new(@"\[(-?\d+),(-?\d+)\]\[(-?\d+),(-?\d+)\]", RegexOptions.Compiled);

    public RewardsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    private const string HomeRewardsButtonId = "id/menu_rewards";

    private const string HomeTokenCardId = "id/home_item_header_token_counter";

    private const string HomeTokenValueId = "id/token_counter_value";

    private const string HomeTokenMessageId = "id/token_counter_value_bottom";

    private const string HomeScratchButtonId = "id/home_item_header_button";

    private const string HomeBannerId = "id/ivBanner";

    private const string HomeSurveysTabId = "id/main_button_action_survey_layout";

    public override UiNode? HomeNode(HomeEntry entry, RewardsSnapshot snapshot) => snapshot.NodeById(entry switch
    {
        HomeEntry.Rewards => HomeRewardsButtonId,
        HomeEntry.TokenCard => HomeTokenCardId,
        HomeEntry.Scratchcards => HomeScratchButtonId,
        HomeEntry.Banner => HomeBannerId,
        _ => HomeSurveysTabId,
    });

    protected override bool IsHome(List<UiNode> nodes) => nodes.Any(n => n.Id.EndsWith(HomeTokenCardId, StringComparison.Ordinal));

    public override int? HomeBalance(RewardsSnapshot snapshot)
    {
        var node = snapshot.NodeById(HomeTokenValueId);
        return node is not null && Number.IsMatch(node.Text) ? ParseNumber(node.Text) : null;
    }

    public override string? HomeBalanceMessage(RewardsSnapshot snapshot) => snapshot.NodeById(HomeTokenMessageId)?.Text;

    public override string? HomeScratchButton(RewardsSnapshot snapshot) => snapshot.NodeById(HomeScratchButtonId)?.Text;

    protected override List<UiNode> ParseNodes(string source)
    {
        var nodes = new List<UiNode>();
        foreach (Match m in NodePattern.Matches(source))
        {
            var attrs = m.Groups[2].Value;
            var bounds = BoundsPattern.Match(Attr(attrs, "bounds"));
            if (!bounds.Success)
            {
                continue;
            }

            nodes.Add(new UiNode(
                Normalize(Html(Attr(attrs, "text"))),
                Normalize(Html(Attr(attrs, "content-desc"))),
                Attr(attrs, "resource-id"),
                int.Parse(bounds.Groups[1].Value), int.Parse(bounds.Groups[2].Value),
                int.Parse(bounds.Groups[3].Value), int.Parse(bounds.Groups[4].Value),
                Attr(attrs, "clickable") == "true"));
        }

        return nodes;
    }

    private static string Attr(string attrs, string name)
    {
        var match = Regex.Match(attrs, $"\\b{Regex.Escape(name)}=\"([^\"]*)\"");
        return match.Success ? match.Groups[1].Value : "";
    }

    /// <summary>
    /// The app's top-left arrow on Rewards screens: the hardware back from Tokens history or Prize draw leaves the landing
    /// page blank on the Redmi 9A / Android 10 (probe rb/b1-b3, 14/12/2026), the arrow does not. Hardware back elsewhere.
    /// </summary>
    public override void Back()
    {
        if (ComposeScreens.Contains(LastScreen) && ArrowPoint is { } arrow)
        {
            TapXy(arrow.X, arrow.Y);
            return;
        }

        Driver.Navigate().Back();
    }

    public override bool CompleteFirstAvailableSurvey(out string detail)
    {
        detail = "";
        var home = Read();
        if (!TapHome(HomeEntry.Surveys, home))
        {
            detail = "the Surveys tab was not on Home";
            return false;
        }

        // The Surveys introduction can show again (after a new login): its back leads to the list.
        var list = WaitFor(s => s.Nodes.Any(n => n.Id.EndsWith("id/survey_item_status", StringComparison.Ordinal)) ||
                                s.Texts.Any(t => t.StartsWith("You have no surveys", StringComparison.Ordinal)) ||
                                s.Texts.Any(t => t.StartsWith("Share your opinion", StringComparison.Ordinal)), 15);
        if (list is not null && list.Texts.Any(t => t.StartsWith("Share your opinion", StringComparison.Ordinal)))
        {
            Back();
            list = WaitFor(s => s.Nodes.Any(n => n.Id.EndsWith("id/survey_item_status", StringComparison.Ordinal)) ||
                                s.Texts.Any(t => t.StartsWith("You have no surveys", StringComparison.Ordinal)), 10);
        }

        var available = list?.Nodes.FirstOrDefault(n => n.Id.EndsWith("id/survey_item_status", StringComparison.Ordinal) &&
                                                        n.Text.StartsWith("Available", StringComparison.Ordinal));
        if (available is null)
        {
            detail = "no Available survey";
            return false;
        }

        var (w, h) = ScreenSize();
        TapXy(w / 2, available.CenterY);
        var begin = WaitFor(s => s.Nodes.Any(n => n.Id.EndsWith("id/survey_detail_action_begin", StringComparison.Ordinal)), 10);
        if (begin is null)
        {
            detail = "the survey detail did not open";
            return false;
        }

        Tap(begin.Nodes.First(n => n.Id.EndsWith("id/survey_detail_action_begin", StringComparison.Ordinal)));

        // The Tivian WebView has no readable context; its text is only sometimes in the tree. Wait for the question when
        // it shows, else give the page the time it took during discovery.
        var loaded = WaitFor(s => s.Texts.Any(t => t.Contains("Select data", StringComparison.Ordinal)), 12);
        if (loaded is null)
        {
            Thread.Sleep(2000);
        }

        TapXy(w * 111 / 1000, h * 380 / 1000);
        Thread.Sleep(500);
        Drag(w / 2, h * 75 / 100, w / 2, h * 375 / 1000, 400, 150);
        Thread.Sleep(500);
        TapXy(w * 866 / 1000, h * 789 / 1000);

        var done = WaitFor(s => s.Has("Survey Complete") || s.Has("Done"), 25);
        if (done?.Node("Done") is { } button)
        {
            Tap(button);
            Thread.Sleep(1000);
            return true;
        }

        detail = "the survey did not reach \"Survey Complete\"";
        LeaveSurvey();
        return false;
    }

    /// <summary>Back out of an unfinished survey, answering every "Leave survey?" (it can open twice) with Exit.</summary>
    private void LeaveSurvey()
    {
        Back();
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 10)
        {
            var s = Read();
            var exit = s.Node("Exit survey");
            if (exit is null)
            {
                return;
            }

            Tap(exit);
            Thread.Sleep(800);
        }
    }
}
