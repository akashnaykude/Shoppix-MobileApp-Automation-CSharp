using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Surveys;

/// <summary>
/// Android: the Surveys screens are Jetpack Compose (texts, content-desc Back / Info, no ids); the tutorial has ids
/// tutorial_surveys_*; Home is the old View UI (token_counter_value, home_item_header_button, home_item_info_* cards with
/// "Begin"). The Tivian page is in the tree when it has loaded: answers v_&lt;n&gt;x1 (CheckBox) with their labels
/// v_&lt;n&gt;x1-label, CONTINUE id "os". Discovery artifacts/discovery/sv (Redmi, 28/12/2026).
/// </summary>
public sealed class SurveysPageAndroid : SurveysPage
{
    public SurveysPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    protected override bool IsHome(ReceiptsSnapshot raw) =>
        raw.Nodes.Any(n => n.Id.EndsWith("id/token_counter_value", StringComparison.Ordinal)) ||
        raw.Nodes.Any(n => n.Id.EndsWith("id/notificationLayout", StringComparison.Ordinal));

    public override (string Title, string Text, RcNode Begin)? HomeSurveyCard(SvSnapshot s)
    {
        var begin = s.Nodes.FirstOrDefault(n => n.Id.Contains("home_item_info_button", StringComparison.Ordinal) && Norm(n.Text) == "Begin");
        if (begin is null)
        {
            return null;
        }

        var above = s.Nodes.Where(n => n.Y2 <= begin.Y1 + 4 && n.Text.Length > 0).ToList();
        var title = above.LastOrDefault(n => n.Id.EndsWith("id/home_item_info_title", StringComparison.Ordinal));
        var text = above.LastOrDefault(n => n.Id.EndsWith("id/home_item_info_text", StringComparison.Ordinal));
        return (Norm(title?.Text), Norm(text?.Text), begin);
    }

    public override (RcNode? Answer, RcNode? Continue, bool Ticked) SurveyControls(SvSnapshot s)
    {
        var answer = s.Nodes.FirstOrDefault(n => n.Id == "v_1x1-label") ?? s.Nodes.FirstOrDefault(n => Norm(n.Text) == "Akash");
        var cont = s.Nodes.FirstOrDefault(n => n.Id == "os") ??
                   s.Nodes.FirstOrDefault(n => n.Class.EndsWith("Button", StringComparison.Ordinal) && n.Text.Contains("CONTINUE", StringComparison.OrdinalIgnoreCase));
        var ticked = Regex.IsMatch(s.Raw.Source, "<[^>]*resource-id=\"v_1x1\"[^>]*checked=\"true\"|<[^>]*checked=\"true\"[^>]*resource-id=\"v_1x1\"");
        return (answer, cont, ticked);
    }

    public override (long? Tokens, int? Scratchcards) HomeCounts(SvSnapshot s)
    {
        var tokens = s.Nodes.FirstOrDefault(n => n.Id.EndsWith("id/token_counter_value", StringComparison.Ordinal))?.Text?.Replace(",", "");
        var cards = s.Nodes.FirstOrDefault(n => n.Id.EndsWith("id/home_item_header_button", StringComparison.Ordinal))?.Text ?? "";
        var m = Regex.Match(cards, @"(\d+) scratchcards?");
        return (long.TryParse(tokens, out var t) ? t : null,
            m.Success ? int.Parse(m.Groups[1].Value) : cards.Contains("a scratchcard", StringComparison.Ordinal) ? 1 : cards.Length > 0 ? 0 : null);
    }

    public override bool SetNetwork(bool on)
    {
        var udid = Hooks.LocalUdid;
        if (string.IsNullOrEmpty(udid))
        {
            return BrowserStackNetwork(on);
        }

        var state = on ? "enable" : "disable";
        ReceiptFiles.Run("adb", $"-s {udid} shell svc wifi {state}", 20);
        ReceiptFiles.Run("adb", $"-s {udid} shell svc data {state}", 20);
        if (!on)
        {
            return true;
        }

        // Back online: wait until the phone reaches the internet again (Wi-Fi reconnects in about 2 s).
        for (var i = 0; i < 20; i++)
        {
            var (_, output, _) = ReceiptFiles.Run("adb", $"-s {udid} shell ping -c 1 -W 1 8.8.8.8", 10);
            if (output.Contains("1 received", StringComparison.Ordinal))
            {
                return true;
            }

            Thread.Sleep(500);
        }

        return false;
    }
}
