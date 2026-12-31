using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;

namespace Shoppix.MobileApp.Automation.Pages.Passive;

/// <summary>
/// Android: the passive screens are Jetpack Compose (texts and bounds, no ids; the disabled state sits on the clickable
/// row around a text). The Google / Yahoo pages are an in-app WebView without readable content (its screen title is);
/// Microsoft sign-in opens in a Chrome custom tab. Discovery artifacts/discovery/pa.
/// </summary>
public sealed class PassivePageAndroid : PassivePage
{
    private const string EditText = "android.widget.EditText";

    public PassivePageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    public override RcNode? Banner(PvSnapshot s) => s.Nodes.FirstOrDefault(n => n.Id.EndsWith("id/passiveLayout", StringComparison.Ordinal));

    /// <summary>The smallest clickable element around <paramref name="text"/> (Compose puts enabled=false on it).</summary>
    private static RcNode? Row(RcNode text, PvSnapshot s) => s.Nodes
        .Where(n => n.Clickable && n.X1 <= text.CenterX && n.X2 >= text.CenterX && n.Y1 <= text.CenterY && n.Y2 >= text.CenterY)
        .OrderBy(n => n.Width * n.Height).FirstOrDefault();

    public override (RcNode? Row, bool Enabled) Provider(string provider, PvSnapshot s)
    {
        var text = s.Nodes.FirstOrDefault(n => n.Text == Norm(provider) && n.Class.EndsWith("TextView", StringComparison.Ordinal));
        if (text is null)
        {
            return (null, false);
        }

        var row = Row(text, s);
        return (row ?? text, row?.Enabled ?? text.Enabled);
    }

    public override List<PvInbox> Inboxes(PvSnapshot s)
    {
        var title = s.Node(LandingTitle);
        var limit = title?.Y1 ?? int.MaxValue;
        return s.Nodes.Where(n => n.Class.EndsWith("TextView", StringComparison.Ordinal) && Email.IsMatch(n.Text) && n.Y2 <= limit)
            .Select(n =>
            {
                var state = s.Nodes.FirstOrDefault(x => x != n && x.Text.Length > 0 && Math.Abs(x.X1 - n.X1) < 10 && x.Y1 >= n.Y2 - 4 &&
                                                        x.Y1 - n.Y2 < 40 && !Email.IsMatch(x.Text));
                return new PvInbox(n.Text, state?.Text, Row(n, s) ?? n);
            }).ToList();
    }

    public override List<PvMail> Mails(PvSnapshot s)
    {
        var mails = new List<PvMail>();
        foreach (var sender in s.Nodes.Where(n => n.Text.Length > 0 && Email.IsMatch(n.Text)))
        {
            var subject = s.Nodes.Where(n => n != sender && n.Text.Length > 0 && Math.Abs(n.X1 - sender.X1) < 6 && n.Y2 <= sender.Y1 + 6 &&
                                             sender.Y1 - n.Y2 < 60)
                .OrderByDescending(n => n.Y2).FirstOrDefault();
            if (subject is null)
            {
                continue;
            }

            var date = s.Nodes.FirstOrDefault(n => System.Text.RegularExpressions.Regex.IsMatch(n.Text, @"^\d{1,2}/\d{1,2}/\d{2,4}$") &&
                                                   n.X1 > sender.X1 && n.CenterY >= subject.Y1 && n.CenterY <= sender.Y2);
            mails.Add(new PvMail(subject.Text, sender.Text, date?.Text ?? "", null, Row(subject, s) ?? subject));
        }

        return mails;
    }

    public override bool TypeField(int index, string text)
    {
        try
        {
            var fields = Driver.FindElements(By.XPath("//" + EditText));
            for (var i = 0; i < 20 && fields.Count <= index; i++)
            {
                Thread.Sleep(250);
                fields = Driver.FindElements(By.XPath("//" + EditText));
            }

            if (fields.Count <= index)
            {
                return false;
            }

            var field = fields[index];
            field.Clear();
            if (text.Length > 0)
            {
                field.SendKeys(text);
            }

            return true;
        }
        catch (WebDriverException)
        {
            // The email field is locked once the app password field shows.
            return false;
        }
    }

    public override bool HasPasswordField(PvSnapshot s) => s.Nodes.Count(n => n.Class == EditText) >= 2 || s.Has("App password");

    public override string EmailFieldValue(PvSnapshot s) => s.Nodes.FirstOrDefault(n => n.Class == EditText)?.Text ?? "";

    public override bool ConnectEnabled(PvSnapshot s)
    {
        var text = s.Node("Connect inbox");
        return text is not null && (Row(text, s)?.Enabled ?? text.Enabled);
    }

    public override void Back(PvSnapshot s)
    {
        var back = s.Nodes.FirstOrDefault(n => n.Desc == "Back" && n.Y2 < 260);
        if (back is not null)
        {
            Tap(back);
            return;
        }

        SafeBack();
    }

    public override void CloseBrowser(PvSnapshot s)
    {
        var close = s.Nodes.FirstOrDefault(n => n.Id == "com.android.chrome:id/close_button");
        if (close is not null)
        {
            Tap(close);
            return;
        }

        SafeBack();
    }

    public override void AnswerSystemAlert(bool accept)
    {
        // Android shows no prompt before the Microsoft sign-in.
    }

    public override string? WebTitle(PvSnapshot s) => s.Nodes
        .Where(n => n.Class.EndsWith("TextView", StringComparison.Ordinal) && n.Text.Length > 0 && n.Y2 < 260).Select(n => n.Text)
        .FirstOrDefault();

    public override string BrowserHint(PvSnapshot s) => string.Join(" | ", s.Texts.Distinct());

    // BrowserStack Galaxy S23 leaves the WebView out of the source (README, Menu): only Back and the screen title remain.
    protected override bool IsWebPage(ReceiptsSnapshot raw) =>
        raw.Source.Contains("package=\"com.kantarworldpanel.shoppix\"", StringComparison.Ordinal) &&
        (raw.Source.Contains("android.webkit.WebView", StringComparison.Ordinal) ||
         (raw.Nodes.Any(n => n.Desc == "Back" && n.Y2 < 260) &&
          raw.Nodes.Any(n => n.Text.Length > 0 && n.Y2 < 260) &&
          raw.Nodes.All(n => n.Y2 < 260 || (n.Text.Length == 0 && n.Desc.Length == 0))));

    protected override bool IsBrowser(ReceiptsSnapshot raw) => raw.Source.Contains("package=\"com.android.chrome\"", StringComparison.Ordinal);

    protected override bool IsSystemAlert(ReceiptsSnapshot raw) => false;

    protected override bool IsHome(ReceiptsSnapshot raw) =>
        raw.Nodes.Any(n => n.Id.EndsWith("id/img_header", StringComparison.Ordinal)) && raw.Nodes.All(n => n.Desc != "Back");
}
