using System.Text.RegularExpressions;
using System.Xml.Linq;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Rewards;

namespace Shoppix.MobileApp.Automation.Pages.Notifications;

/// <summary>
/// iOS (SwiftUI): the list is the scroll view "notifications.content" and keeps every loaded row in the tree, also below
/// the screen (visible="false" with its real y). A row is either one button "heading, message, age" named
/// notifications.row.&lt;id&gt; (notifications without a card button) or a card whose icon, texts and button are each named
/// notifications.row.&lt;id&gt;. The icon tells the read state: notifications_&lt;type&gt;_unread / _read (probe nt/n18).
/// The Home bell is the button labelled "Notifications" (named "bell.fill" without a badge); its badge is a number text
/// inside it (probe nt/n05, np/p03).
/// </summary>
public sealed class NotificationsPageIos : NotificationsPage
{
    private const string RowPrefix = "notifications.row.";
    private static readonly Regex Badge = new(@"^(\d+)\+?$");

    public NotificationsPageIos(AppiumDriver driver) : base(driver)
    {
    }

    private static string A(XElement e, string name) => e.Attribute(name)?.Value ?? "";

    private static int I(XElement e, string name) => int.TryParse(A(e, name), out var v) ? v : 0;

    private static string Type(XElement e) => e.Name.LocalName.Replace("XCUIElementType", "");

    private static bool Visible(XElement e) => A(e, "visible") == "true";

    private static UiNode Node(XElement e) => new(
        Html(A(e, "label")), A(e, "name"), "", I(e, "x"), I(e, "y"), I(e, "x") + I(e, "width"), I(e, "y") + I(e, "height"),
        Type(e) is "Button" or "Cell" or "Link");

    private static XDocument? Parse(string source)
    {
        try
        {
            return XDocument.Parse(source);
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }

    protected override bool IsListSource(string source) => source.Contains("name=\"notifications.content\"", StringComparison.Ordinal);

    protected override List<NotificationItem> ParseItems(string source)
    {
        var doc = Parse(source);
        if (doc is null)
        {
            return new List<NotificationItem>();
        }

        // Elements of each row (in document order = top first), with everything inside them.
        var rows = new List<(string Id, List<XElement> Elements)>();
        foreach (var e in doc.Descendants())
        {
            var name = A(e, "name");
            if (!name.StartsWith(RowPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var id = name[RowPrefix.Length..];
            var row = rows.FirstOrDefault(r => r.Id == id);
            if (row.Id is null)
            {
                row = (id, new List<XElement>());
                rows.Add(row);
            }

            row.Elements.Add(e);
        }

        var items = new List<NotificationItem>();
        foreach (var (id, elements) in rows)
        {
            var all = new List<XElement>();
            var seen = new HashSet<XElement>();
            foreach (var e in elements.SelectMany(e => new[] { e }.Concat(e.Descendants())))
            {
                if (seen.Add(e))
                {
                    all.Add(e);
                }
            }

            string? icon = null;
            XElement? container = null;
            XElement? button = null;
            var texts = new List<XElement>();
            foreach (var e in all)
            {
                var label = Html(A(e, "label"));
                switch (Type(e))
                {
                    case "Image" when icon is null && label.StartsWith("notifications_", StringComparison.Ordinal) &&
                                      !label.EndsWith("_bg", StringComparison.Ordinal):
                        icon = label;
                        break;
                    case "Button" when Regex.IsMatch(label, @", [^,]+$") && Age.IsMatch(label[(label.LastIndexOf(", ", StringComparison.Ordinal) + 2)..]):
                        container = e;
                        break;
                    case "Button" when button is null && label.Length > 0:
                        button = e;
                        break;
                    case "StaticText" when label.Length > 0:
                        texts.Add(e);
                        break;
                }
            }

            var buttonLabel = button is null ? null : Html(A(button, "label"));
            texts = texts.Where(t => Html(A(t, "label")) != buttonLabel).ToList();

            // "Scratch now" is a button as big as the card whose label text sits in its middle: tap that text (probe
            // np/np_sc, 18/12/2026; a tap near the frame's bottom did nothing).
            var buttonText = button?.Descendants().FirstOrDefault(d => Type(d) == "StaticText" && Html(A(d, "label")) == buttonLabel);
            var labels = texts.Select(t => Html(A(t, "label"))).ToList();
            var age = labels.FirstOrDefault(l => Age.IsMatch(l)) ?? (labels.Count > 2 ? labels[2] : "");
            var words = labels.Where(l => l != age).ToList();
            var heading = texts.FirstOrDefault();
            var body = heading ?? container ?? elements[0];
            items.Add(new NotificationItem(
                id,
                words.ElementAtOrDefault(0) ?? "",
                words.ElementAtOrDefault(1) ?? "",
                age,
                icon,
                buttonLabel,
                Node(body),
                button is null ? null : Node(buttonText ?? button),
                Visible(body)));
        }

        return items;
    }

    protected override List<string> ParseTexts(string source)
    {
        var doc = Parse(source);
        return doc is null
            ? new List<string>()
            : doc.Descendants()
                .Where(e => Visible(e) && Type(e) is "StaticText" or "Button" or "Link" or "Cell" or "TextView" && A(e, "label").Length > 0)
                .Select(e => Html(A(e, "label")))
                .ToList();
    }

    protected override UiNode? TextNode(string text, string source)
    {
        var doc = Parse(source);
        var e = doc?.Descendants().FirstOrDefault(x => Visible(x) && Html(A(x, "label")) == text && Type(x) != "Other");
        return e is null ? null : Node(e);
    }

    protected override int? ParseBellCount(string source)
    {
        var doc = Parse(source);
        var bell = doc?.Descendants().FirstOrDefault(e => Visible(e) && Type(e) == "Button" && A(e, "label") == "Notifications" && I(e, "y") < 200);
        if (bell is null)
        {
            return null;
        }

        var (x1, y1, x2, y2) = (I(bell, "x") - 8, I(bell, "y") - 8, I(bell, "x") + I(bell, "width") + 8, I(bell, "y") + I(bell, "height") + 8);
        var badge = doc!.Descendants().FirstOrDefault(e => Visible(e) && Type(e) == "StaticText" && Badge.IsMatch(A(e, "label")) &&
                                                          I(e, "x") >= x1 && I(e, "x") <= x2 && I(e, "y") >= y1 && I(e, "y") <= y2);
        return badge is null ? 0 : int.Parse(Badge.Match(A(badge, "label")).Groups[1].Value);
    }

    public override void TapBell()
    {
        // The bell is rebuilt when its badge changes (name "Notifications" / "bell.fill"): a found bell can be stale at the
        // click (run rr2_I_notifications). Find it again then.
        for (var i = 0; ; i++)
        {
            try
            {
                FindClickable(new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label == 'Notifications'"), 10).Click();
                return;
            }
            catch (OpenQA.Selenium.StaleElementReferenceException) when (i < 2)
            {
                Thread.Sleep(500);
            }
        }
    }

    public override void BackFromList() => IosTapNavBack();

    // Screens name their back "chevron.left" (label "Back"); the camera's is "backArrowWhite" (probe p2/a13).
    private static readonly HashSet<string> BackNames = new() { "chevron.left", "backArrowWhite", "Back" };

    public override void BackFromScreen(string? source = null)
    {
        var doc = source is null ? null : Parse(source);
        var back = doc?.Descendants().FirstOrDefault(e => Visible(e) && Type(e) == "Button" && I(e, "y") < 160 &&
                                                          (BackNames.Contains(A(e, "name")) || A(e, "label") == "Back"));
        if (back is null)
        {
            IosTapNavBack();
            return;
        }

        var node = Node(back);
        TapXy(node.CenterX, node.CenterY);
    }

    // The tab bar's selected tab button has value "1" (probe np/p02).
    protected override string? ParseSelectedTab(string source)
    {
        var doc = Parse(source);
        var bar = doc?.Descendants().FirstOrDefault(e => Type(e) == "TabBar" && Visible(e));
        return bar?.Descendants().FirstOrDefault(e => Type(e) == "Button" && A(e, "value") == "1") is { } tab ? A(tab, "label") : null;
    }

    protected override (int Top, int Bottom) ListArea()
    {
        var h = ScreenSize().Height;
        return (h * 140 / 874, h - 50);
    }

    // Tab bar coordinate taps are lost now and then (probe nt, run nt_ios1): the element is clicked instead; when it is
    // not clickable in time (run nt_ios4, Home from History), its place in the page source is tapped.
    public override void TapTab(string tab)
    {
        try
        {
            FindClickable(new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label == {PredicateLiteral(tab)}"), 4).Click();
        }
        catch (OpenQA.Selenium.WebDriverException)
        {
            base.TapTab(tab);
        }
    }
}
