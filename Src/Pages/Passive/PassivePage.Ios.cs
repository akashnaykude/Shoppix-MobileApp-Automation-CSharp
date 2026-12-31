using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;

namespace Shoppix.MobileApp.Automation.Pages.Passive;

/// <summary>
/// iOS: providers, inboxes and scan rows are Buttons with one label ("subject, (sender), dd/MM/yy"; "email, state"); the
/// selection is an Image (passive_mail_selected / passive_mail_unselected). Google / Yahoo pages are a WebView inside the
/// app (its content is readable); Microsoft sign-in is a web authentication sheet ("TopBrowserBar") after a system prompt.
/// Discovery artifacts/discovery/pi.
/// </summary>
public sealed class PassivePageIos : PassivePage
{
    private static readonly Regex MailLabel = new(@"^(?<subject>.+), \((?<sender>[^()]+@[^()]+)\), (?<date>\d{1,2}/\d{1,2}/\d{2,4})$");

    public PassivePageIos(AppiumDriver driver) : base(driver)
    {
    }

    public override RcNode? Banner(PvSnapshot s) => s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Text == "Passive receipt submission");

    public override (RcNode? Row, bool Enabled) Provider(string provider, PvSnapshot s)
    {
        var row = s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Text == Norm(provider));
        if (row is null)
        {
            // With "All accounts" on top the provider rows can be deeper than the source snapshot (run pv_ios3): a lookup.
            try
            {
                var e = Driver.FindElements(AppiumBy.AccessibilityId(provider)).FirstOrDefault(x => x.TagName == "XCUIElementTypeButton");
                if (e is not null)
                {
                    var r = e.Rect;
                    row = new RcNode(provider, provider, provider, "Button", r.X, r.Y, r.X + r.Width, r.Y + r.Height, true, e.Enabled);
                }
            }
            catch (WebDriverException)
            {
                // not shown
            }
        }

        return (row, row?.Enabled ?? false);
    }

    public override List<PvInbox> Inboxes(PvSnapshot s)
    {
        var title = s.Node(LandingTitle);
        var limit = title?.Y1 ?? int.MaxValue;
        var list = new List<PvInbox>();
        foreach (var b in s.Nodes.Where(n => n.Class == "Button" && n.Y2 <= limit))
        {
            var comma = b.Text.IndexOf(", ", StringComparison.Ordinal);
            var email = comma < 0 ? b.Text : b.Text[..comma];
            if (Email.IsMatch(email))
            {
                list.Add(new PvInbox(email, comma < 0 ? null : b.Text[(comma + 2)..], b));
            }
        }

        return list;
    }

    public override List<PvMail> Mails(PvSnapshot s)
    {
        var mails = new List<PvMail>();
        foreach (var b in s.Nodes.Where(n => n.Class == "Button"))
        {
            var m = MailLabel.Match(b.Text);
            if (!m.Success)
            {
                continue;
            }

            var icon = s.Nodes.FirstOrDefault(n => n.Class == "Image" && n.Desc.StartsWith("passive_mail_", StringComparison.Ordinal) &&
                                                   n.CenterY >= b.Y1 && n.CenterY <= b.Y2);
            bool? selected = icon is null ? null : icon.Desc == "passive_mail_selected";
            mails.Add(new PvMail(m.Groups["subject"].Value, m.Groups["sender"].Value, m.Groups["date"].Value, selected, b));
        }

        return mails;
    }

    public override bool TypeField(int index, string text)
    {
        try
        {
            var type = index == 0 ? "XCUIElementTypeTextField" : "XCUIElementTypeSecureTextField";
            var fields = Driver.FindElements(By.XPath("//" + type));
            for (var i = 0; i < 20 && fields.Count == 0; i++)
            {
                Thread.Sleep(250);
                fields = Driver.FindElements(By.XPath("//" + type));
            }

            if (fields.Count == 0)
            {
                return false;
            }

            var field = fields[0];
            field.Click();
            field.Clear();
            if (text.Length > 0)
            {
                field.SendKeys(text);
            }

            return true;
        }
        catch (WebDriverException)
        {
            return false;
        }
    }

    public override bool HasPasswordField(PvSnapshot s) => s.Nodes.Any(n => n.Class == "SecureTextField");

    public override string EmailFieldValue(PvSnapshot s)
    {
        var field = s.Nodes.FirstOrDefault(n => n.Class == "TextField");
        if (field is null)
        {
            return "";
        }

        var value = field.Value.Length > 0 ? field.Value : field.Text;
        return value == "Enter your email" ? "" : value;
    }

    public override bool ConnectEnabled(PvSnapshot s) => s.Nodes.Any(n => n.Class == "Button" && n.Text == "Connect inbox" && n.Enabled);

    public override void Back(PvSnapshot s)
    {
        var back = s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Text == "Back" && n.Y2 < 160);
        if (back is not null)
        {
            Tap(back);
            return;
        }

        R.Back(s.Raw);
    }

    public override void CloseBrowser(PvSnapshot s)
    {
        var cancel = s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Text == "Cancel" && n.Y2 < 160);
        if (cancel is not null)
        {
            Tap(cancel);
        }
    }

    public override void AnswerSystemAlert(bool accept)
    {
        try
        {
            Driver.ExecuteScript("mobile: alert", new Dictionary<string, object>
            {
                ["action"] = accept ? "accept" : "dismiss",
                ["buttonLabel"] = accept ? "Continue" : "Cancel",
            });
        }
        catch (WebDriverException)
        {
            // the prompt is gone
        }
    }

    public override string? WebTitle(PvSnapshot s) => s.Nodes
        .Where(n => n.Class == "StaticText" && n.Text.Length > 0 && n.Y2 < 125).Select(n => n.Text).FirstOrDefault();

    public override string BrowserHint(PvSnapshot s)
    {
        var address = s.Nodes.FirstOrDefault(n => n.Desc == "Address" || n.Text == "Address")?.Value ?? "";
        return $"{address.Trim('\u200e')} | {string.Join(" | ", s.Texts.Distinct().Take(20))}";
    }

    protected override bool IsWebPage(ReceiptsSnapshot raw) => raw.Source.Contains("XCUIElementTypeWebView", StringComparison.Ordinal);

    protected override bool IsBrowser(ReceiptsSnapshot raw) => raw.Source.Contains("TopBrowserBar", StringComparison.Ordinal);

    protected override bool IsSystemAlert(ReceiptsSnapshot raw) => raw.Nodes.Any(n => n.Class == "Alert");

    protected override bool IsHome(ReceiptsSnapshot raw) =>
        raw.Nodes.Any(n => n.Class == "Button" && n.Text == "Menu") && raw.Nodes.Any(n => n.Class == "Button" && n.Text == "Rewards") &&
        raw.Nodes.All(n => !(n.Class == "Button" && n.Text == "Back"));
}
