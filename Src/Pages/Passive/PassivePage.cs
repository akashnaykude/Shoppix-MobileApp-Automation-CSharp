using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Passive;

/// <summary>Screens of the passive (inbox connection) flow.</summary>
public enum PvScreen
{
    Unknown,
    Home,
    Landing,
    Info,
    TwoStep,
    AppPassword,
    Form,
    Connecting,
    Scanning,
    ScanResult,
    Account,
    Outlook,
    WebPage,
    Browser,
    SystemAlert,
    ErrorAlert,
    Confirm,
}

/// <summary>A receipt mail of the scan list: subject, sender, date and whether it is selected (null: not shown).</summary>
public sealed record PvMail(string Subject, string Sender, string Date, bool? Selected, RcNode Node);

/// <summary>An inbox of "All accounts" on the landing page.</summary>
public sealed record PvInbox(string Email, string? State, RcNode Node);

/// <summary>One page source read of the passive flow.</summary>
public sealed class PvSnapshot
{
    public PvSnapshot(ReceiptsSnapshot raw, PvScreen screen)
    {
        Raw = raw;
        Screen = screen;
        Texts = raw.Nodes.Select(n => PassivePage.Norm(n.Label)).Where(t => t.Length > 0).ToList();
    }

    public ReceiptsSnapshot Raw { get; }

    public PvScreen Screen { get; }

    public List<RcNode> Nodes => Raw.Nodes;

    public string Source => Raw.Source;

    public List<string> Texts { get; }

    public bool Has(string text) => Texts.Contains(PassivePage.Norm(text));

    public bool HasStarting(string prefix) => Texts.Any(t => t.StartsWith(PassivePage.Norm(prefix), StringComparison.Ordinal));

    public string? Starting(string prefix) => Texts.FirstOrDefault(t => t.StartsWith(PassivePage.Norm(prefix), StringComparison.Ordinal));

    public string? Containing(string part) =>
        Texts.FirstOrDefault(t => t.Contains(PassivePage.Norm(part), StringComparison.OrdinalIgnoreCase));

    public RcNode? Node(string text)
    {
        var wanted = PassivePage.Norm(text);
        return Nodes.FirstOrDefault(n => PassivePage.Norm(n.Text) == wanted) ?? Nodes.FirstOrDefault(n => PassivePage.Norm(n.Desc) == wanted);
    }

    public override string ToString() => $"{Screen}: {string.Join(" | ", Texts.Distinct().Take(14))}";
}

/// <summary>
/// Passive (inbox connection): Home banner -> "Connect your inbox" (Gmail / Outlook / Yahoo, "All accounts"), the Gmail
/// 2-Step verification and app password screens (Google / Yahoo pages open inside the app), the connect form, the scan
/// list (select, Decline, Submit), the account screen (Scan now, Disconnect inbox) and Outlook (Microsoft sign-in).
/// Discovery: Docs/Passive/discovery.md. Every screen is read with one page source (the Receipts reader); taps go to the
/// coordinates of that read; only the form fields are typed through element lookups.
/// </summary>
public abstract class PassivePage : BasePage
{
    public const string Sender = "akash.naykude@wp.numerator.com";
    public const string LandingTitle = "Connect your inbox";
    public const string NoReceipts = "We haven't found any receipts to scan yet. Check back later.";

    public static readonly Regex ForwardAddress = new(@"[a-z]+-[a-z]+@staging\.shoppix\.me");
    public static readonly Regex FoundHeader = new(@"^(\d+) Receipts? found$");
    public static readonly Regex Email = new(@"^[^\s@(),]+@[^\s@(),]+\.[a-z]{2,}$", RegexOptions.IgnoreCase);

    protected PassivePage(AppiumDriver driver) : base(driver)
    {
        R = PageFactory.Receipts();
    }

    public ReceiptsPage R { get; }

    public static string Norm(string? text) => ReceiptsPage.Norm(text ?? "");

    // ---------- Platform parts ----------

    /// <summary>The passive banner of Home (null when Home does not show it).</summary>
    public abstract RcNode? Banner(PvSnapshot s);

    /// <summary>The row of a provider (Gmail, Outlook/Hotmail, Yahoo) and whether it can be tapped.</summary>
    public abstract (RcNode? Row, bool Enabled) Provider(string provider, PvSnapshot s);

    /// <summary>The inboxes listed under "All accounts" with their state line ("This account is disconnected", ...).</summary>
    public abstract List<PvInbox> Inboxes(PvSnapshot s);

    /// <summary>The receipt mails of the scan list in this read.</summary>
    public abstract List<PvMail> Mails(PvSnapshot s);

    /// <summary>Types into the email (index 0) or app password (index 1) field; false when the field could not be set.</summary>
    public abstract bool TypeField(int index, string text);

    /// <summary>The form shows the app password field (after a valid email).</summary>
    public abstract bool HasPasswordField(PvSnapshot s);

    /// <summary>The value shown in the email field.</summary>
    public abstract string EmailFieldValue(PvSnapshot s);

    /// <summary>"Connect inbox" can be tapped (Android disables it while a field is empty).</summary>
    public abstract bool ConnectEnabled(PvSnapshot s);

    /// <summary>Back arrow of the screen (the in-app web pages and the flow screens).</summary>
    public abstract void Back(PvSnapshot s);

    /// <summary>Closes the Microsoft sign-in (Chrome tab / iOS web authentication sheet).</summary>
    public abstract void CloseBrowser(PvSnapshot s);

    /// <summary>Accepts or cancels the iOS "Shoppix Wants to Use login.microsoftonline.com" prompt.</summary>
    public abstract void AnswerSystemAlert(bool accept);

    /// <summary>The title of an in-app web page (the screen's own title, not the web content).</summary>
    public abstract string? WebTitle(PvSnapshot s);

    /// <summary>What the Microsoft sign-in browser shows: its address (iOS) and its texts.</summary>
    public abstract string BrowserHint(PvSnapshot s);

    protected abstract bool IsWebPage(ReceiptsSnapshot raw);

    protected abstract bool IsBrowser(ReceiptsSnapshot raw);

    protected abstract bool IsSystemAlert(ReceiptsSnapshot raw);

    protected abstract bool IsHome(ReceiptsSnapshot raw);

    // ---------- Reads ----------

    public PvSnapshot Read()
    {
        var raw = R.Read();
        return new PvSnapshot(raw, Classify(raw));
    }

    public PvSnapshot? WaitFor(Func<PvSnapshot, bool> condition, double timeout)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            var s = Read();
            if (condition(s))
            {
                return s;
            }

            Thread.Sleep(PollMs);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return null;
    }

    public PvSnapshot? WaitForAny(double timeout, params PvScreen[] screens) => WaitFor(s => screens.Contains(s.Screen), timeout);

    private PvScreen Classify(ReceiptsSnapshot raw)
    {
        var texts = new HashSet<string>(raw.Nodes.Select(n => Norm(n.Label)).Where(t => t.Length > 0));
        bool Has(string t) => texts.Contains(Norm(t));
        bool Starts(string t) => texts.Any(x => x.StartsWith(Norm(t), StringComparison.Ordinal));
        bool Ends(string t) => texts.Any(x => x.EndsWith(Norm(t), StringComparison.Ordinal));

        if (IsSystemAlert(raw))
        {
            return PvScreen.SystemAlert;
        }

        if (Has("Are you sure?"))
        {
            return PvScreen.Confirm;
        }

        if (Has("Something went wrong") || Starts("We couldn't verify") || Starts("We couldn't connect"))
        {
            return PvScreen.ErrorAlert;
        }

        if (IsBrowser(raw))
        {
            return PvScreen.Browser;
        }

        if (IsWebPage(raw))
        {
            return PvScreen.WebPage;
        }

        if (Has("Link your email account") && Has("Unlock even more tokens!"))
        {
            return PvScreen.Info;
        }

        if (Starts("Connecting your inbox") || Has("Inbox connected!"))
        {
            return PvScreen.Connecting;
        }

        if (Starts("Scanning your inbox"))
        {
            return PvScreen.Scanning;
        }

        if (Ends(" account selected"))
        {
            return PvScreen.Account;
        }

        if (Has("Turn on Google 2-Step verification") && Has("Already enabled!"))
        {
            return PvScreen.TwoStep;
        }

        if (Has("I have my app password!"))
        {
            return PvScreen.AppPassword;
        }

        if (Has("Email address") && Has("Connect inbox"))
        {
            return PvScreen.Form;
        }

        if (Has("Continue with Outlook") || Has("Continue with Microsoft"))
        {
            return PvScreen.Outlook;
        }

        if (Has(LandingTitle) && Has("Connect your email to automatically find receipts you can submit for rewards."))
        {
            return PvScreen.Landing;
        }

        if (Has(NoReceipts) || texts.Any(t => FoundHeader.IsMatch(t)))
        {
            return PvScreen.ScanResult;
        }

        return IsHome(raw) ? PvScreen.Home : PvScreen.Unknown;
    }

    // ---------- Actions ----------

    public void Tap(RcNode node) => R.Tap(node);

    public bool TapText(string text, PvSnapshot s) => R.TapText(text, s.Raw);

    /// <summary>Taps the first element whose text starts with <paramref name="prefix"/>.</summary>
    public bool TapStarting(string prefix, PvSnapshot s)
    {
        var node = s.Nodes.FirstOrDefault(n => Norm(n.Label).StartsWith(Norm(prefix), StringComparison.Ordinal));
        if (node is null)
        {
            return false;
        }

        Tap(node);
        return true;
    }

    public void HideKeyboard() => R.HideKeyboard();

    public void SwipeUp() => R.SwipeUp();

    public void SwipeDown() => R.SwipeDown();

    /// <summary>Texts of a scrolling screen from the read down to its end (at most <paramref name="screens"/> swipes).</summary>
    public List<string> TextsToEnd(PvSnapshot first, int screens = 3)
    {
        var all = new List<string>(first.Texts);
        var last = first.Texts;
        for (var i = 0; i < screens; i++)
        {
            SwipeUp();
            var s = Read();
            if (s.Texts.SequenceEqual(last))
            {
                break;
            }

            all.AddRange(s.Texts.Where(t => !all.Contains(t)));
            last = s.Texts;
        }

        return all;
    }

    public string Evidence(string name) => SaveEvidence("pv_" + name);

    /// <summary>An element lookup for <paramref name="text"/> (iOS: for rows deeper than the source snapshot).</summary>
    public bool TextShown(string text) => Present(ByText(text)) || (text.Contains('\'') && Present(ByText(text.Replace('\'', '\u2019'))));
}
