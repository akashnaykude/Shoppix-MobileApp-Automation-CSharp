using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;

namespace Shoppix.MobileApp.Automation.Pages.Challenge;

/// <summary>
/// Android: Home is View-based (resource ids, artifacts/discovery/wa a02-a16), the challenge and the guide are Jetpack
/// Compose (texts and bounds; a locked card's "Scratch now" button is enabled="false", wa c05). Android 14.0.0 (1797496376).
/// </summary>
public sealed class ChallengePageAndroid : ChallengePage
{
    private const string P = "com.kantarworldpanel.shoppix:id/";

    public ChallengePageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    private static RcNode? Id(HcSnapshot s, string id) => s.Nodes.FirstOrDefault(n => n.Id == P + id);

    protected override bool IsLocked(RcNode? scratch, (int X1, int Y1, int X2, int Y2) area, HcSnapshot s)
    {
        if (scratch is null)
        {
            return false;
        }

        // The button is the clickable element around the "Scratch now" text.
        var button = s.Nodes.FirstOrDefault(n => n.Clickable && n.Text.Length == 0 && n.X1 <= scratch.CenterX && n.X2 >= scratch.CenterX &&
                                                 n.Y1 <= scratch.CenterY && n.Y2 >= scratch.CenterY && n.Width < (area.X2 - area.X1));
        return button is not null ? !button.Enabled : !scratch.Enabled;
    }

    public override RcNode? InfoIcon(HcSnapshot s)
    {
        var (w, h) = ScreenSize();
        return s.Nodes.FirstOrDefault(n => n.Clickable && n.Label.Length == 0 && n.X1 > w * 3 / 4 && n.Y2 < h / 8);
    }

    public override RcNode? CopyIcon(HcSnapshot s)
    {
        var address = Address(s);
        if (address is null)
        {
            return null;
        }

        // The row and the icon are both clickable; the icon is the small one at its right end.
        return s.Nodes.Where(n => n.Clickable && n.Label.Length == 0 && n.X1 > address.X2 && n.Y1 <= address.CenterY && n.Y2 >= address.CenterY)
            .OrderBy(n => n.Width).FirstOrDefault();
    }

    public override RcNode? HomePart(string part, HcSnapshot s) => part switch
    {
        "bell" => Id(s, "notificationLayout"),
        "logo" => Id(s, "img_header"),
        "Rewards" => Id(s, "menu_rewards"),
        "menu" => Id(s, "menu_action_setting"),
        "token card" => Id(s, "home_item_header_token_counter"),
        "scratchcard button" => Id(s, "home_item_header_button"),
        "passive banner" => Id(s, "passiveLayout"),
        "banner" => Id(s, "ivBanner"),
        "progress" => Id(s, "rounded_progress_bar"),
        _ => null,
    };

    public override int? BellCount(HcSnapshot s) =>
        Id(s, "count") is { } count && int.TryParse(count.Text, out var n) ? n : null;

    public override (int? Balance, string? Message) TokenCard(HcSnapshot s)
    {
        var value = Id(s, "token_counter_value");
        int? balance = value is not null && int.TryParse(value.Text.Replace(",", ""), out var b) ? b : null;
        return (balance, Id(s, "token_counter_value_bottom") is { } m ? Norm(m.Text) : null);
    }

    public override List<InfoCard> InfoCards(HcSnapshot s)
    {
        // Each card is an "action_layout" with a title, a text (or, "Receipt approved!", a token summary) and a button inside.
        // Only whole cards are read: the title is at the top of a card and the button at its bottom (a card cut by the list
        // edge misses one of them; Android clips its bounds to the list, so they do not tell).
        var cards = new List<InfoCard>();
        foreach (var layout in s.Nodes.Where(n => n.Id == P + "action_layout"))
        {
            bool In(RcNode n) => n.CenterY > layout.Y1 && n.CenterY < layout.Y2 && n != layout;
            var title = s.Nodes.FirstOrDefault(n => n.Id == P + "home_item_info_title" && In(n));
            var text = s.Nodes.FirstOrDefault(n => n.Id == P + "home_item_info_text" && In(n));
            var button = s.Nodes.FirstOrDefault(n => n.Id.StartsWith(P + "home_item_info_button", StringComparison.Ordinal) && In(n));
            var texts = s.Nodes.Where(n => In(n) && n.Text.Length > 0 && n != title && n != button).Select(n => Norm(n.Text)).ToList();
            if (title is null && text is not null && Norm(text.Text) == RememberCard)
            {
                continue;
            }

            if (title is not null && button is not null)
            {
                cards.Add(new InfoCard(Norm(title.Text), text is null ? texts.FirstOrDefault() : Norm(text.Text), button, texts));
            }
        }

        return cards;
    }

    /// <summary>The page dots under the banner (the tab strip holds one view per slide).</summary>
    private static List<RcNode> Dots(HcSnapshot s)
    {
        var strip = Id(s, "tabLayout");
        return strip is null
            ? new List<RcNode>()
            : s.Nodes.Where(n => n != strip && n.Class == "android.widget.LinearLayout" && n.Width < strip.Width / 2 &&
                                 n.CenterX > strip.X1 && n.CenterX < strip.X2 && n.CenterY > strip.Y1 && n.CenterY < strip.Y2)
                .OrderBy(n => n.X1).ToList();
    }

    public override int? BannerSlides(HcSnapshot s) => Id(s, "ivBanner") is null ? null : Dots(s).Count;

    public override void ShowBannerSlide(int number, HcSnapshot s)
    {
        // The dots are clickable tabs: a tap selects the slide (Redmi). On the Samsung S23 the taps did not page it (run
        // hc_abs1): from the first slide the banner is swiped number - 1 times instead.
        var dots = Dots(s);
        if (dots.Count > 0)
        {
            Tap(dots[0]);
            Thread.Sleep(500);
        }

        var banner = Id(s, "ivBanner");
        if (banner is null || number <= 1)
        {
            return;
        }

        for (var i = 1; i < number; i++)
        {
            Drag(banner.X1 + (banner.Width * 85 / 100), banner.CenterY, banner.X1 + (banner.Width * 15 / 100), banner.CenterY, 200, 0);
            Thread.Sleep(600);
        }
    }

    public override (int Top, int Bottom) HomeViewport()
    {
        var (_, h) = ScreenSize();
        // Below the header (bottom ~ 10.5 % of the screen) and above the tabs (from ~ 85 %).
        return (h * 11 / 100, h * 85 / 100);
    }
}
