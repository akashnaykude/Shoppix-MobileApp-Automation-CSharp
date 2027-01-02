using System.Text.RegularExpressions;
using System.Xml.Linq;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Rewards;

namespace Shoppix.MobileApp.Automation.Pages.Notifications;

/// <summary>
/// Android (Jetpack Compose, no ids or read state in the tree): the list is the "Notifications" title under a Back image;
/// each row is its heading, message and age texts, then the card button text when it has one (probe an/a05, f03). The
/// Home bell is id/notificationLayout with its count in id/count (probe an/a01). Not verified by a test run yet.
/// </summary>
public sealed class NotificationsPageAndroid : NotificationsPage
{
    private const string Bell = "com.kantarworldpanel.shoppix:id/notificationLayout";
    private const string Count = "com.kantarworldpanel.shoppix:id/count";

    private static readonly HashSet<string> CardButtons = new()
    {
        "View voucher", "Scratch now", "Start now", "Snap now", "Forward my e-receipt", "See Receipt", "Connect now", "Learn how",
    };

    public NotificationsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    private static string A(XElement e, string name) => e.Attribute(name)?.Value ?? "";

    private static UiNode? Node(XElement e)
    {
        var b = ParseBounds(A(e, "bounds"));
        return b is null ? null : new UiNode(Html(A(e, "text")), A(e, "content-desc"), A(e, "resource-id"),
            b.Value.X1, b.Value.Y1, b.Value.X2, b.Value.Y2, A(e, "clickable") == "true");
    }

    private static List<UiNode> Nodes(string source)
    {
        try
        {
            return XDocument.Parse(source).Descendants().Select(Node).Where(n => n is not null).Select(n => n!).ToList();
        }
        catch (System.Xml.XmlException)
        {
            return new List<UiNode>();
        }
    }

    protected override bool IsListSource(string source)
    {
        if (source.Contains(Bell, StringComparison.Ordinal))
        {
            return false;
        }

        var nodes = Nodes(source);
        var (_, h) = ScreenSize();
        // Header bottom: y 297 of 2376 on the Realme 7342ffa0 (= h / 8), so h / 6 (run sanity_v14_1229).
        return nodes.Any(n => (n.Desc == "Back" || n.Desc == "notifications_button_back") && n.Y2 <= h / 6) &&
               nodes.Any(n => n.Text == "Notifications" && n.Y2 <= h / 6);
    }

    protected override List<NotificationItem> ParseItems(string source)
    {
        var (_, h) = ScreenSize();
        var texts = Nodes(source).Where(n => n.Text.Length > 0 && n.Y1 > h / 8).ToList();
        var items = new List<NotificationItem>();
        var pending = new List<UiNode>();
        for (var i = 0; i < texts.Count; i++)
        {
            var t = texts[i];
            if (!Age.IsMatch(t.Text))
            {
                // A card button sits centred under the age, a heading starts at the left with the other texts ("Learn how"
                // of "Earn more with email receipts" was read as the next heading, run sanity_v14_1229f).
                var centred = items.Count > 0 && t.X1 > items[^1].Body.X1 + 80;
                if ((CardButtons.Contains(t.Text) || centred) && items.Count > 0 && pending.Count == 0 && items[^1].Button is null)
                {
                    items[^1] = items[^1] with { Button = t.Text, ButtonNode = t };
                    continue;
                }

                pending.Add(t);
                continue;
            }

            if (pending.Count > 0)
            {
                var heading = pending[0];
                items.Add(new NotificationItem($"{heading.Text}@{heading.Y1}", heading.Text,
                    pending.Count > 1 ? pending[1].Text : "", t.Text, null, null, heading, null, true));
            }

            pending.Clear();
        }

        return items;
    }

    protected override List<string> ParseTexts(string source) =>
        Nodes(source).Select(n => n.Text.Length > 0 ? n.Text : n.Desc).Where(t => t.Length > 0).ToList();

    protected override UiNode? TextNode(string text, string source) => Nodes(source).FirstOrDefault(n => n.Text == text);

    protected override int? ParseBellCount(string source)
    {
        if (!source.Contains(Bell, StringComparison.Ordinal))
        {
            return null;
        }

        var count = Nodes(source).FirstOrDefault(n => n.Id == Count);
        return count is not null && Regex.Match(count.Text, @"^(\d+)").Success
            ? int.Parse(Regex.Match(count.Text, @"^(\d+)").Groups[1].Value)
            : 0;
    }

    public override void TapBell() => FindClickable(AppiumBy.Id(Bell), 10).Click();

    public override void BackFromList() => SafeBack();

    public override void BackFromScreen(string? source = null)
    {
        // A first-visit tutorial (e.g. tutorial_surveys_button_back) ignores the system Back (run fx7_L_notifications): its
        // own Back button leaves it.
        if (source is not null && Regex.IsMatch(source, "content-desc=\"tutorial\\w*_button_back\""))
        {
            var back = Driver.FindElements(AppiumBy.AndroidUIAutomator("new UiSelector().descriptionMatches(\"tutorial\\\\w*_button_back\")")).FirstOrDefault();
            if (back is not null)
            {
                back.Click();
                return;
            }
        }

        SafeBack();
    }

    protected override (int Top, int Bottom) ListArea()
    {
        var (_, h) = ScreenSize();
        // Bottom above a 3-button navigation bar (Realme 7342ffa0: bar from y 2244 of 2376; h - 80 started the scroll in it).
        return (h * 200 / 1600, Math.Min(h - 80, h * 92 / 100));
    }
}
