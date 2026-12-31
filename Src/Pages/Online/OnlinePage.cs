using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Online;

/// <summary>Screens of the Online tab flow.</summary>
public enum OlScreen
{
    Unknown,
    Home,
    OnlineIntro,
    Online,
    Info,
    Details,
    StorePage,
    Sheet,
    DisconnectDialog,
    WebPage,
    History,
    ReceiptDetails,
}

/// <summary>What a store page offers: connect (consent), in progress, connected or disconnected.</summary>
public enum StoreState
{
    Unknown,
    Consent,
    InProgress,
    Connected,
    Disconnected,
}

/// <summary>A store row of "Link your account": its section (Active, In progress, Disconnected, Available to connect) and button.</summary>
public sealed record OlStore(string Name, string? Section, string? Button, RcNode Text, RcNode? ButtonNode);

/// <summary>One page source read of the Online flow.</summary>
public sealed class OlSnapshot
{
    public OlSnapshot(ReceiptsSnapshot raw, OlScreen screen)
    {
        Raw = raw;
        Screen = screen;
        Texts = raw.Nodes.Select(n => OnlinePage.Norm(n.Label)).Where(t => t.Length > 0).ToList();
    }

    public ReceiptsSnapshot Raw { get; }

    public OlScreen Screen { get; }

    public List<RcNode> Nodes => Raw.Nodes;

    public List<string> Texts { get; }

    public bool Has(string text) => Texts.Contains(OnlinePage.Norm(text));

    public bool HasStarting(string prefix) => Texts.Any(t => t.StartsWith(OnlinePage.Norm(prefix), StringComparison.Ordinal));

    public string? Starting(string prefix) => Texts.FirstOrDefault(t => t.StartsWith(OnlinePage.Norm(prefix), StringComparison.Ordinal));

    public string? Containing(string part) => Texts.FirstOrDefault(t => t.Contains(OnlinePage.Norm(part), StringComparison.OrdinalIgnoreCase));

    public RcNode? Node(string text)
    {
        var wanted = OnlinePage.Norm(text);
        return Nodes.Where(n => OnlinePage.Norm(n.Label) == wanted).OrderBy(n => n.Class == "Button" || n.Clickable ? 0 : 1).FirstOrDefault();
    }

    public override string ToString() => $"{Screen}: {string.Join(" | ", Texts.Distinct().Take(16))}";
}

/// <summary>
/// Online tab: the email forward part (forward address + Copy, +25 / +5, Learn more, Info with the "Email receipts" and
/// "Link account" tabs) and "Link your account" (Nulink: the stores invited to the account by section, each store page
/// with its consent, bonuses, Information / Terms / Privacy, the sign-in sheet, Disconnect). Discovery
/// Docs/Online/discovery.md (21/12/2026). Each screen is read with one page source (the Receipts reader); taps go to the
/// coordinates of that read; only the sheet fields are typed through element lookups.
/// </summary>
public abstract class OnlinePage : BasePage
{
    public static readonly string[] Sections = { "Active", "In progress", "Disconnected", "Available to connect" };
    public static readonly string[] RowButtons = { "Connect", "View", "Reconnect" };
    public static readonly Regex ForwardAddress = new(@"^[a-z]+-[a-z]+@staging\.shoppix\.me$");

    public const string InProgressText =
        "Your account connection is in progress. This may take up to 24 hours — we'll notify you once it's complete. You can close this tab.";

    protected OnlinePage(AppiumDriver driver) : base(driver)
    {
        R = PageFactory.Receipts();
    }

    public ReceiptsPage R { get; }

    public static string Norm(string? text) => ReceiptsPage.Norm((text ?? "").Replace('\u2011', '-'));

    // ---------- Platform parts ----------

    /// <summary>Types into the sheet's email (0) or password (1) field; false when it could not be set.</summary>
    public abstract bool TypeField(int index, string text);

    /// <summary>The values the sheet shows in its email and password fields ("" when empty).</summary>
    public abstract (string Email, string Password) FieldValues(OlSnapshot s);

    /// <summary>The sheet's "Connect" can be tapped.</summary>
    public abstract bool ConnectEnabled(OlSnapshot s);

    /// <summary>The eye button of the password field (shows / hides the password).</summary>
    public abstract RcNode? PasswordEye(OlSnapshot s);

    /// <summary>Top-left back of the screen (system back when there is none).</summary>
    public abstract void Back(OlSnapshot s);

    /// <summary>The Online tab's own title ("Online" / iOS "Shoppix online").</summary>
    public abstract string OnlineTitle { get; }

    /// <summary>The History row type icon of a Nulink receipt (iOS: nulink_receipt_icon; Android shows no label: null).</summary>
    public abstract string? NulinkIcon { get; }

    protected abstract bool IsHome(ReceiptsSnapshot raw);

    // ---------- Reads ----------

    public OlSnapshot Read()
    {
        var raw = R.Read();
        return new OlSnapshot(raw, Classify(raw));
    }

    public OlSnapshot? WaitFor(Func<OlSnapshot, bool> condition, double timeout)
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

    public OlSnapshot? WaitForAny(double timeout, params OlScreen[] screens) => WaitFor(s => screens.Contains(s.Screen), timeout);

    private OlScreen Classify(ReceiptsSnapshot raw)
    {
        var texts = new HashSet<string>(raw.Nodes.Select(n => Norm(n.Label)).Where(t => t.Length > 0));
        bool Has(string t) => texts.Contains(Norm(t));
        bool Starts(string t) => texts.Any(x => x.StartsWith(Norm(t), StringComparison.Ordinal));
        bool Contains(string t) => texts.Any(x => x.Contains(Norm(t), StringComparison.Ordinal));

        if (Has("Are you sure you want to disconnect?"))
        {
            return OlScreen.DisconnectDialog;
        }

        if (Starts("Use the same details you use to log in to"))
        {
            return OlScreen.Sheet;
        }

        if (Has("Email receipts") && Has("Link account"))
        {
            return OlScreen.Info;
        }

        if (Has("Send your email receipts") && Has("Get Tokens"))
        {
            return OlScreen.OnlineIntro;
        }

        if (Has("Signup bonus:") && Has("Every scan earns you:"))
        {
            return OlScreen.StorePage;
        }

        if (Has("Details") && (Starts("About ") || Contains("receipt forwarding works")))
        {
            return OlScreen.Details;
        }

        if (raw.Nodes.Any(n => Norm(n.Label) is "Terms and Conditions" or "Privacy Policy" && n.Y2 < 300))
        {
            return OlScreen.WebPage;
        }

        if (Has("Get even more tokens") || Has("Link your account"))
        {
            return OlScreen.Online;
        }

        if (raw.Screen == ReceiptScreen.History)
        {
            return OlScreen.History;
        }

        if (raw.Screen == ReceiptScreen.Details)
        {
            return OlScreen.ReceiptDetails;
        }

        return IsHome(raw) ? OlScreen.Home : OlScreen.Unknown;
    }

    // ---------- Online tab ----------

    /// <summary>The store rows of "Link your account" in this read, with the section header above each.</summary>
    public static List<OlStore> Stores(OlSnapshot s, IEnumerable<string> names)
    {
        var headers = s.Nodes.Where(n => Sections.Contains(Norm(n.Label)) && n.Class != "Button").ToList();
        var list = new List<OlStore>();
        foreach (var name in names)
        {
            var text = s.Nodes.FirstOrDefault(n => Norm(n.Label) == Norm(name) && n.Class != "Button" && !n.Clickable) ??
                       s.Nodes.FirstOrDefault(n => Norm(n.Label) == Norm(name));
            if (text is null)
            {
                continue;
            }

            var button = s.Nodes.Where(n => RowButtons.Contains(Norm(n.Label)) && Math.Abs(n.CenterY - text.CenterY) < Math.Max(30, text.Height) &&
                                            n.X1 > text.X1)
                .OrderBy(n => n.Class == "Button" ? 0 : 1).FirstOrDefault();
            var header = headers.Where(h => h.Y2 <= text.Y1 + 4).OrderByDescending(h => h.Y1).FirstOrDefault();
            list.Add(new OlStore(name, header is null ? null : Norm(header.Label), button is null ? null : Norm(button.Label), text, button));
        }

        return list;
    }

    /// <summary>The store page's state.</summary>
    public static StoreState StateOf(OlSnapshot s)
    {
        if (s.Texts.Any(t => t.StartsWith("Your ", StringComparison.Ordinal) && t.EndsWith(" account is connected.", StringComparison.Ordinal)))
        {
            return StoreState.Connected;
        }

        if (s.Has("Account disconnected"))
        {
            return StoreState.Disconnected;
        }

        if (s.HasStarting("Your account connection is in progress"))
        {
            return StoreState.InProgress;
        }

        return s.Has("Accept & Connect") ? StoreState.Consent : StoreState.Unknown;
    }

    /// <summary>The error a store page shows after a failed connection (null when none). iOS keeps the screens below in
    /// the source (e.g. the notification "Something went wrong connecting your account..."): the page's own texts first.</summary>
    public static string? StoreError(OlSnapshot s) =>
        s.Texts.FirstOrDefault(t => t.StartsWith("Something went wrong", StringComparison.Ordinal) && t.Contains("couldn't connect your", StringComparison.Ordinal)) ??
        s.Containing("Could not create store connection") ?? s.Starting("Something went wrong");

    /// <summary>The bonus number right of a label of the store page ("Signup bonus:" -> 50).</summary>
    public static int? BonusRightOf(OlSnapshot s, string label)
    {
        var value = s.Raw.ValueRightOf(label);
        return value is not null && Regex.Match(value, @"^\+(\d+)$") is { Success: true } m ? int.Parse(m.Groups[1].Value) : null;
    }

    // ---------- Actions ----------

    public void Tap(RcNode node) => R.Tap(node);

    /// <summary>Taps the element with exactly <paramref name="text"/> (moved into view first); false when there is none.</summary>
    public bool TapText(string text, OlSnapshot s)
    {
        var node = s.Node(text);
        if (node is null)
        {
            return false;
        }

        Tap(InView(node));
        return true;
    }

    /// <summary>
    /// A dialog still sliding in: read until <paramref name="text"/> is at the same place twice (Realme 7342ffa0, run
    /// sanity_v14_1229: "Disconnect" read at y 1110 mid-animation, settled at y 1617, so the tap missed).
    /// </summary>
    public OlSnapshot Settled(OlSnapshot s, string text, double timeout = 2)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            var next = Read();
            var (a, b) = (s.Node(text), next.Node(text));
            if (a is not null && b is not null && a.Y1 == b.Y1 && a.X1 == b.X1)
            {
                return next;
            }

            s = next;
        }

        return s;
    }

    /// <summary>Taps a link: its own element (Android) or the last line of the text block that ends with it (iOS).</summary>
    public bool TapLink(string link, OlSnapshot s)
    {
        var exact = s.Node(link);
        if (exact is not null)
        {
            Tap(InView(exact));
            return true;
        }

        var block = s.Nodes.FirstOrDefault(n => Norm(n.Label).EndsWith(Norm(link), StringComparison.Ordinal) && n.Class != "Button");
        if (block is null)
        {
            return false;
        }

        block = InView(block);
        TapXy(block.X1 + Math.Min(block.Width / 2, 120), block.Y2 - 10);
        return true;
    }

    /// <summary>Taps the button (Connect, View, Reconnect) of a store row; false when the row has none.</summary>
    public bool TapStoreButton(OlStore store)
    {
        if (store.ButtonNode is null)
        {
            return false;
        }

        Tap(InView(store.ButtonNode));
        return true;
    }

    /// <summary>The node moved into the screen (iOS keeps off-screen nodes in the source; Android reads only the screen).</summary>
    private RcNode InView(RcNode node)
    {
        var height = Driver.Manage().Window.Size.Height;
        for (var i = 0; i < 3 && (node.CenterY > height - 120 || node.CenterY < 110); i++)
        {
            if (node.CenterY > height - 120)
            {
                SwipeUp();
            }
            else
            {
                SwipeDown();
            }

            var again = Read();
            var label = Norm(node.Label);
            var moved = again.Nodes.Where(n => Norm(n.Label) == label && n.Class == node.Class).OrderBy(n => Math.Abs(n.X1 - node.X1)).FirstOrDefault();
            if (moved is null)
            {
                break;
            }

            node = moved;
        }

        return node;
    }

    /// <summary>Closes the sign-in sheet: a tap above it (Android "Close sheet"; iOS dismiss region when the sheet is half high).</summary>
    public virtual void CloseSheet()
    {
        var size = Driver.Manage().Window.Size;
        TapXy(size.Width / 2, size.Height / 6);
    }

    public void SwipeUp() => R.SwipeUp();

    public void SwipeDown() => R.SwipeDown();

    /// <summary>Scrolls a page with pinned tabs (Online Info) back to its top: the drag starts in the content, below the
    /// tab card (a drag that starts on the tabs does not scroll, Redmi probe p2 / S23 probe q4).</summary>
    public void ScrollContentToTop()
    {
        var size = Driver.Manage().Window.Size;
        R.Drag(size.Width / 2, size.Height * 30 / 100, size.Width / 2, size.Height * 85 / 100, 300, 100);
    }

    public void TapTab(string tab) => R.TapTab(tab);

    public string Clipboard() => R.Clipboard();

    public string Evidence(string name) => SaveEvidence("ol_" + name);
}
