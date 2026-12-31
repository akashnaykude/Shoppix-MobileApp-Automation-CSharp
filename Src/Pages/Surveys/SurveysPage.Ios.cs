using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;

namespace Shoppix.MobileApp.Automation.Pages.Surveys;

/// <summary>
/// iOS: NOT verified - no iOS build with the new Surveys UI yet (user, 28/12/2026). Written from the Android discovery and
/// the iOS Home / Online readers (Buttons "Menu" and "Rewards" on Home; Back is a Button). Verify on the first iOS build
/// and fix the parts that differ (Home survey card, Tivian WebView, ticked answer).
/// </summary>
public sealed class SurveysPageIos : SurveysPage
{
    public SurveysPageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override bool IsHome(ReceiptsSnapshot raw) =>
        raw.Nodes.Any(n => n.Class == "Button" && n.Text == "Menu") && raw.Nodes.Any(n => n.Class == "Button" && n.Text == "Rewards") &&
        raw.Nodes.All(n => !(n.Class == "Button" && n.Text == "Back"));

    public override RcNode? BackArrow(SvSnapshot s) =>
        s.Nodes.FirstOrDefault(n => n.Class == "Button" && (n.Label == "Back" || n.Label.Contains("button_back", StringComparison.Ordinal)) &&
                                    n.Y2 < ScreenHeight() / 5);

    public override (string Title, string Text, RcNode Begin)? HomeSurveyCard(SvSnapshot s)
    {
        var begin = s.Nodes.FirstOrDefault(n => n.Class == "Button" && Norm(n.Label) == "Begin");
        if (begin is null)
        {
            return null;
        }

        var text = s.Nodes.LastOrDefault(n => n.Y2 <= begin.Y1 + 4 && Norm(n.Label).StartsWith("Take part in this survey", StringComparison.Ordinal));
        var title = text is null ? null : s.Nodes.LastOrDefault(n => n.Y2 <= text.Y1 + 4 && n.Class == "StaticText" && n.Label.Length > 0);
        return (Norm(title?.Label), Norm(text?.Label), begin);
    }

    public override (RcNode? Answer, RcNode? Continue, bool Ticked) SurveyControls(SvSnapshot s)
    {
        var answer = s.Nodes.FirstOrDefault(n => Norm(n.Label) == "Akash");
        var cont = s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Label.Contains("CONTINUE", StringComparison.OrdinalIgnoreCase));
        var box = answer is null ? null : s.Nodes.FirstOrDefault(n => n.Class is "CheckBox" or "Switch" && Math.Abs(n.CenterY - answer.CenterY) < 30);
        return (answer, cont, box?.Value is "1" or "true");
    }

    public override (long? Tokens, int? Scratchcards) HomeCounts(SvSnapshot s)
    {
        var tokens = (s.Nodes.Select(n => Regex.Match(n.Label, @"^You've got ([\d,]+) tokens")).FirstOrDefault(m => m.Success)?.Groups[1].Value
                      ?? R.HomeBalance(s.Raw))?.Replace(",", "");
        var cards = s.Nodes.Select(n => Regex.Match(n.Label, @"You have (\d+) scratchcards?")).FirstOrDefault(m => m.Success);
        return (long.TryParse(tokens, out var t) ? t : null, cards is null ? null : int.Parse(cards.Groups[1].Value));
    }

    public override bool SetNetwork(bool on) => BrowserStackNetwork(on);
}
