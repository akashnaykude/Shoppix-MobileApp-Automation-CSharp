using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;

namespace Shoppix.MobileApp.Automation.Pages.Challenge;

/// <summary>
/// iOS: elements by label (artifacts/discovery/wi). A locked card has the image "mini_scratchcard_lock_overlay" over it
/// (its "Scratch now" stays enabled); the cards are "Email award" / "Paper award" (Android: "reward"). The lean source of
/// the Receipts reader keeps off-screen elements with their real position, so the whole challenge is one read.
/// iOS 13.0.0 (261209114313).
/// </summary>
public sealed class ChallengePageIos : ChallengePage
{
    private static readonly Regex TokenCardPattern = new(@"^You've got (\d[\d,]*) tokens$");

    public ChallengePageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override bool IsLocked(RcNode? scratch, (int X1, int Y1, int X2, int Y2) area, HcSnapshot s) =>
        s.Nodes.Any(n => (n.Desc == "mini_scratchcard_lock_overlay" || n.Text == "mini_scratchcard_lock_overlay") &&
                         n.CenterX > area.X1 && n.CenterX < area.X2 && n.CenterY > area.Y1 && n.CenterY < area.Y2);

    public override RcNode? InfoIcon(HcSnapshot s) => s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Label == "Info" && n.Y2 < 160);

    public override RcNode? CopyIcon(HcSnapshot s) => s.Nodes.FirstOrDefault(n => n.Label == "email_tap_copy_img" || n.Desc == "email_tap_copy_img");

    private static RcNode? Button(HcSnapshot s, Func<string, bool> label, int maxY = int.MaxValue) =>
        s.Nodes.FirstOrDefault(n => n.Class == "Button" && label(Norm(n.Label)) && n.Y2 < maxY);

    public override RcNode? HomePart(string part, HcSnapshot s) => part switch
    {
        "bell" => Button(s, l => l is "Notifications" or "bell.fill", 160),
        "Rewards" => Button(s, l => l == "Rewards", 160),
        "menu" => Button(s, l => l is "Menu" or "line.3.horizontal", 160),
        "token card" => s.Nodes.FirstOrDefault(n => n.Class == "Button" && Norm(n.Label).StartsWith("You've got ", StringComparison.Ordinal)),
        "scratchcard button" => Button(s, l => ScratchButtonPattern.IsMatch(l)),
        "passive banner" => Button(s, l => l == "Passive receipt submission"),
        "banner" => Indicator(s) is { } indicator ? indicator with { Y1 = Math.Max(indicator.Y2 - 165, 0) } : null,
        _ => null,
    };

    /// <summary>The banner's page indicator; its "page 1 of 3" is the label or the value.</summary>
    private static RcNode? Indicator(HcSnapshot s) =>
        s.Nodes.FirstOrDefault(n => Regex.IsMatch(n.Label, @"^page \d+ of \d+$") || Regex.IsMatch(n.Value, @"^page \d+ of \d+$"));

    public override int? BellCount(HcSnapshot s)
    {
        var bell = HomePart("bell", s);
        if (bell is null)
        {
            return null;
        }

        var count = s.Nodes.FirstOrDefault(n => n.Class == "StaticText" && Regex.IsMatch(n.Text, @"^\d+$") &&
                                                n.CenterX >= bell.X1 && n.CenterX <= bell.X2 + 10 && n.CenterY >= bell.Y1 - 10 && n.CenterY <= bell.Y2);
        return count is not null ? int.Parse(count.Text) : null;
    }

    public override (int? Balance, string? Message) TokenCard(HcSnapshot s)
    {
        var card = HomePart("token card", s);
        if (card is null)
        {
            return (null, null);
        }

        var value = s.Nodes.Select(n => TokenCardPattern.Match(Norm(n.Label))).FirstOrDefault(m => m.Success);
        int? balance = value is null ? null : int.Parse(value.Groups[1].Value.Replace(",", ""));
        var message = s.Nodes.FirstOrDefault(n => n.Class == "StaticText" && n.CenterY > card.Y1 && n.CenterY < card.Y2 &&
                                                  !Norm(n.Text).StartsWith("You've got", StringComparison.Ordinal) && n.Text.Length > 0);
        return (balance, message is null ? null : Norm(message.Text));
    }

    public override List<InfoCard> InfoCards(HcSnapshot s)
    {
        // Laid out cards only (cells not shown yet sit at one placeholder frame): a title is the text above a card text.
        var titles = new[] { "Your voucher is ready!", "Your PayPal voucher is on its way!", "Shoppix Online", "Receipt approved!" };
        var cards = new List<InfoCard>();
        // Cells not laid out yet sit at one placeholder frame at the left edge (x 0): only laid out ones are read.
        var titleNodes = s.Nodes.Where(n => n.Class == "StaticText" && n.X1 > 5 && titles.Any(t => Norm(n.Text).StartsWith(t, StringComparison.Ordinal))).OrderBy(n => n.Y1).ToList();
        foreach (var title in titleNodes)
        {
            var next = titleNodes.FirstOrDefault(n => n.Y1 > title.Y2);
            // A card's button spans the card (~360 pt), below its title and above the next card.
            var button = s.Nodes.Where(n => n.Class == "Button" && n.X1 > 5 && n.Width > 300 && n.Y1 >= title.Y2 - 2 && n.Y1 - title.Y2 < 600 &&
                                            n.Y1 < (next?.Y1 ?? int.MaxValue)).OrderBy(n => n.Y1).FirstOrDefault();
            var bottom = button?.Y1 ?? next?.Y1 ?? title.Y2 + 200;
            // Rows of the token summary that do not apply are in the tree with a height of 1.
            var below = s.Nodes.Where(n => n != title && n.Class == "StaticText" && n.Text.Length > 0 && n.Height > 2 && n.Y1 >= title.Y2 - 2 && n.Y2 <= bottom + 2)
                .OrderBy(n => n.Y1).ThenBy(n => n.X1).ToList();
            if (below.FirstOrDefault() is { } first && first.Y1 == title.Y1)
            {
                continue;
            }

            cards.Add(new InfoCard(Norm(title.Text), below.FirstOrDefault() is { } t ? Norm(t.Text) : null, button, below.Select(n => Norm(n.Text)).ToList()));
        }

        return cards;
    }

    public override int? BannerSlides(HcSnapshot s)
    {
        var indicator = Indicator(s);
        var m = indicator is null ? null : Regex.Match(indicator.Label.Length > 0 ? indicator.Label : indicator.Value, @"of (\d+)$");
        return m is { Success: true } ? int.Parse(m.Groups[1].Value) : null;
    }

    public override void ShowBannerSlide(int number, HcSnapshot s)
    {
        var indicator = Indicator(s);
        if (indicator is null)
        {
            return;
        }

        for (var i = 0; i < 4; i++)
        {
            var now = Indicator(Read());
            var m = now is null ? null : Regex.Match(now.Label.Length > 0 ? now.Label : now.Value, @"^page (\d+) of");
            var current = m is { Success: true } ? int.Parse(m.Groups[1].Value) : 1;
            if (current == number)
            {
                return;
            }

            // A swipe on the banner pages it (left = next).
            var y = indicator.Y2 - 80;
            var (w, _) = ScreenSize();
            if (current < number)
            {
                Drag(w * 85 / 100, y, w * 15 / 100, y, 200, 0);
            }
            else
            {
                Drag(w * 15 / 100, y, w * 85 / 100, y, 200, 0);
            }

            Thread.Sleep(600);
        }
    }

    public override (int Top, int Bottom) HomeViewport()
    {
        var (_, h) = ScreenSize();
        // Below the header (~ 130 of 874) and above the tab bar (from ~ 791).
        return (h * 15 / 100, h * 90 / 100);
    }
}
