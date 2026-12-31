using System.Globalization;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Online;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Online;

/// <summary>
/// Online tab / Nulink steps. Every screen is read once (<see cref="OlSnapshot"/>); checks are recorded
/// (<see cref="SoftChecks"/>) and reported after the scenario. Marks &amp; Spencer is connected and disconnected in the app
/// only; the stage DB is only read (Tools/Online/nulink_tool.py).
/// </summary>
[Binding]
[Scope(Tag = "online")]
public sealed partial class OnlineSteps
{
    private const string MandS = OnlineData.MandSStore;

    // Run state shared by the scenarios of one test process (the wrong-details connection answers after ~2 min).
    private static DateTime? s_failedStartedUtc;
    private static bool s_freshLogin;
    private static bool s_onlineVisited;
    private static bool? s_introShown;
    private static List<string> s_introTexts = new();
    private static List<NulinkTool.Store>? s_stores;

    private readonly SoftChecks _checks;
    private OnlineData _data = null!;
    private OlSnapshot? _current;
    private string? _address;
    private NulinkTool.Connection? _msBefore;
    private long? _balanceBefore;
    private int _bonusesBefore;
    private DateTime _connectStartedUtc;
    private readonly Dictionary<string, List<string>> _storeProblems = new();

    public OnlineSteps(SoftChecks checks) => _checks = checks;

    private static OnlinePage P => PageFactory.Online();

    private static bool Ios => TestHost.Platform == MobilePlatform.Ios;

    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    private void Check(bool passed, Func<string> failure) => _checks.Check(passed, failure);

    private static string Evidence(string name) => P.Evidence(System.Text.RegularExpressions.Regex.Replace(name, "[^A-Za-z0-9_]", ""));

    private OlSnapshot Current => _current ??= P.Read();

    private OlSnapshot Wait(string what, double timeout, params OlScreen[] screens)
    {
        var s = P.WaitForAny(timeout, screens);
        Require(s is not null, () => $"{what} was not shown (shown: {P.Read()}; evidence {Evidence(what.Replace(' ', '_'))})");
        _current = s;
        return s!;
    }

    private static List<NulinkTool.Store> StoresDb() => s_stores ??= NulinkTool.Stores();

    private NulinkTool.Connection? MsDb() => NulinkTool.State(_data.Account.Email).Of(MandS);

    private static string Joined(OlSnapshot s) => string.Join(" ", s.Texts);

    // ---------- Navigation ----------

    /// <summary>Home from any screen of the Online flow (sheet, dialog, pages, tabs).</summary>
    private static OlSnapshot GoHome()
    {
        var p = P;
        var unknown = 0;
        for (var i = 0; i < 8; i++)
        {
            var s = p.Read();
            switch (s.Screen)
            {
                case OlScreen.Home:
                    return s;
                case OlScreen.Sheet:
                    p.CloseSheet();
                    break;
                case OlScreen.DisconnectDialog:
                    p.TapText("Cancel", s);
                    break;
                case OlScreen.Online:
                case OlScreen.History:
                    p.TapTab("Home");
                    break;
                case OlScreen.OnlineIntro:
                    p.TapText("Get Tokens", s);
                    break;
                case OlScreen.Unknown:
                    // A screen outside the flow (e.g. the camera tips after a lost tap, run ol_ios4): its own Back first; the
                    // slow general recovery only when that does not help (it took 6.5 min there).
                    if (unknown++ == 0 || !AccountFlows.ReturnToHome())
                    {
                        p.Back(s);
                    }

                    break;
                default:
                    p.Back(s);
                    break;
            }

            p.WaitFor(x => x.Screen != s.Screen || x.Texts.Count != s.Texts.Count, 4);
        }

        AccountFlows.ReturnToHome();
        return p.Read();
    }

    private void Login()
    {
        _data = OnlineData.Load();
        if (string.Equals(AccountFlows.LoggedInEmail, _data.Account.Email, StringComparison.OrdinalIgnoreCase))
        {
            _current = GoHome();
            if (_current.Screen == OlScreen.Home)
            {
                return;
            }
        }

        var before = AccountFlows.LoggedInEmail;
        AccountFlows.EnsureLoggedInAs(_data.Account.Email, _data.Account.Password);
        if (!string.Equals(before, _data.Account.Email, StringComparison.OrdinalIgnoreCase))
        {
            // A login in this process: iOS shows the Online intro on the first Online visit after it.
            s_freshLogin = true;
            s_onlineVisited = false;
        }

        _current = P.WaitForAny(15, OlScreen.Home) ?? P.Read();
    }

    private long? HomeBalance()
    {
        var home = P.WaitFor(x => x.Screen == OlScreen.Home && P.R.HomeBalance(x.Raw) is not null, 8) ?? P.Read();
        var value = P.R.HomeBalance(home.Raw);
        return long.TryParse(value?.Replace(",", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private DateTime _balanceReadUtc;

    /// <summary>The balance before a step, read on Home, with the time of the read.</summary>
    private long? BalanceBefore()
    {
        _balanceReadUtc = DateTime.UtcNow;
        return HomeBalance();
    }

    /// <summary>
    /// Home balance now = the balance before + every token transaction of the account since then (stage DB: other things,
    /// e.g. a "Prize Draw Win" in run ol_ios10, can change it during a run). The "Account Linking Bonus" ones are returned.
    /// </summary>
    private List<NulinkTool.TokenTransaction> CheckBalance(long? before, string what)
    {
        _current = GoHome();
        var balance = HomeBalance();
        var tx = NulinkTool.Transactions(_data.Account.Email, _balanceReadUtc.AddSeconds(-5));
        var expected = before + tx.Sum(t => t.Value);
        Check(before is null || balance == expected,
            () => $"Token balance {balance} {what}, expected {before} + {tx.Sum(t => t.Value)} ({string.Join(", ", tx.Select(t => $"{t.Reason} {t.Value:+#;-#;0}"))})");
        foreach (var t in tx.Where(t => t.Reason != "Account Linking Bonus"))
        {
            Console.WriteLine($"Token change during the scenario, not from Online: {t.Reason} {t.Description} {t.Value:+#;-#;0} at {t.Date:HH:mm:ss}");
        }

        return tx.Where(t => t.Reason == "Account Linking Bonus").ToList();
    }

    /// <summary>Opens the Online tab from Home (iOS: through its intro on the first visit after a login).</summary>
    private OlSnapshot OpenOnline()
    {
        var p = P;
        if (Current.Screen != OlScreen.Home)
        {
            _current = GoHome();
        }

        p.TapTab("Online");
        var s = Wait("The Online tab", 15, OlScreen.Online, OlScreen.OnlineIntro);
        if (!s_onlineVisited)
        {
            s_introShown = s.Screen == OlScreen.OnlineIntro;
            s_onlineVisited = true;
        }

        if (s.Screen == OlScreen.OnlineIntro)
        {
            var texts = new List<string>(s.Texts);
            p.SwipeUp();
            var lower = p.Read();
            texts.AddRange(lower.Texts.Where(t => !texts.Contains(t)));
            s_introTexts = texts;
            ScenarioEvidence.AttachScreen("1. Before: \"Send your email receipts\" on the first Online visit");
            Require(p.TapText("Get Tokens", lower), () => $"\"Get Tokens\" is not on the Online intro ({lower})");
            s = Wait("The Online tab after \"Get Tokens\"", 10, OlScreen.Online);
        }

        // The forward address loads a moment after the page.
        _current = p.WaitFor(x => x.Screen == OlScreen.Online && x.Texts.Any(t => OnlinePage.ForwardAddress.IsMatch(t)), 8) ?? s;
        _address = _current.Texts.FirstOrDefault(t => OnlinePage.ForwardAddress.IsMatch(t)) ?? _address;
        return _current;
    }

    /// <summary>The "Link your account" part read after one swipe up, once the invited stores are listed.</summary>
    private OlSnapshot LinkPart(IReadOnlyCollection<string> invited)
    {
        var p = P;
        if (!Current.Has("Available to connect") && OnlinePage.Stores(Current, invited).Count < invited.Count)
        {
            p.SwipeUp();
        }

        _current = p.WaitFor(x => x.Screen == OlScreen.Online &&
                                  (invited.Count == 0 || OnlinePage.Stores(x, invited).Count(st => st.Button is not null) == invited.Count), 8) ?? p.Read();
        return _current;
    }

    /// <summary>The Online tab read again after another tab (Android keeps the old list after Back, known defect OL-02).</summary>
    private OlSnapshot RefreshOnline(IReadOnlyCollection<string> invited)
    {
        var p = P;
        p.TapTab("Home");
        p.WaitForAny(6, OlScreen.Home);
        _current = p.Read();
        OpenOnline();
        return LinkPart(invited);
    }

    private OlStore? MsRow(OlSnapshot s) => OnlinePage.Stores(s, new[] { MandS }).FirstOrDefault();

    /// <summary>The M&amp;S row once it shows what <paramref name="ok"/> wants (the list reloads a moment after the tab
    /// shows: iOS run ol_ios2 read the old "In progress" right after the tab switch); the last row read otherwise.</summary>
    private OlStore? WaitMsRow(Func<OlStore?, bool> ok, double timeout = 8)
    {
        if (ok(MsRow(Current)))
        {
            return MsRow(Current);
        }

        var s = P.WaitFor(x => x.Screen == OlScreen.Online && ok(MsRow(x)), timeout);
        _current = s ?? P.Read();
        return MsRow(_current);
    }

    /// <summary>Back from a store page to the Online tab, with the list read fresh.</summary>
    private OlSnapshot BackToOnlineList()
    {
        var p = P;
        for (var i = 0; i < 4 && Current.Screen is not (OlScreen.Online or OlScreen.Home); i++)
        {
            if (Current.Screen == OlScreen.Sheet)
            {
                p.CloseSheet();
            }
            else
            {
                p.Back(Current);
            }

            _current = p.WaitFor(x => x.Screen != Current.Screen, 6) ?? p.Read();
        }

        var invited = NulinkTool.State(_data.Account.Email).Invitations;
        return Ios && Current.Screen == OlScreen.Online ? LinkPart(invited) : RefreshOnline(invited);
    }

    // ---------- Marks & Spencer state ----------

    /// <summary>Waits until the M&amp;S connection is not in progress any more (Nulink answers within ~2 min).</summary>
    private NulinkTool.Connection? MsSettled(double seconds = 200)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        var c = MsDb();
        while (c?.Status == "ConnectionInProgress" && DateTime.UtcNow < end)
        {
            SleepAlive(TimeSpan.FromSeconds(10));
            c = MsDb();
        }

        return c;
    }

    /// <summary>Opens M&amp;S from the list: its page (Connect / View) or straight its sign-in sheet (Reconnect).</summary>
    private OlSnapshot OpenMs()
    {
        var p = P;
        var row = MsRow(Current);
        if (row is null && Current.Screen == OlScreen.Online)
        {
            _current = LinkPart(new[] { MandS });
            row = MsRow(Current);
        }

        Require(row?.ButtonNode is not null, () => $"Marks & Spencer has no button on the Online tab ({Current}; evidence {Evidence("ms_row")})");
        p.TapStoreButton(row!);
        return Wait("The Marks & Spencer page or sheet", 12, OlScreen.StorePage, OlScreen.Sheet);
    }

    /// <summary>The sign-in sheet of M&amp;S from the Online tab (through "Accept &amp; Connect" when its page shows first).</summary>
    private OlSnapshot OpenMsSheet()
    {
        var s = OpenMs();
        if (s.Screen == OlScreen.StorePage)
        {
            Require(P.TapText("Accept & Connect", s), () => $"The Marks & Spencer page has no \"Accept & Connect\" ({s}; evidence {Evidence("no_accept")})");
            s = Wait("The Marks & Spencer sign-in sheet", 10, OlScreen.Sheet);
        }

        return s;
    }

    /// <summary>Types the details and taps Connect; the store page with its in-progress message.</summary>
    private OlSnapshot SubmitSheet(string email, string password)
    {
        var p = P;
        Require(p.TypeField(0, email) && p.TypeField(1, password), () => $"The sign-in fields could not be typed (evidence {Evidence("type_fields")})");
        var s = p.WaitFor(x => x.Screen == OlScreen.Sheet && p.ConnectEnabled(x), 4) ?? p.Read();
        Require(p.ConnectEnabled(s), () => $"\"Connect\" stays disabled with both fields filled ({s}; evidence {Evidence("connect_disabled")})");
        _connectStartedUtc = DateTime.UtcNow;
        Require(p.TapText("Connect", s), () => "\"Connect\" was not found on the sheet");
        _current = p.WaitFor(x => x.Screen == OlScreen.StorePage && OnlinePage.StateOf(x) == StoreState.InProgress, 20) ?? p.Read();
        return _current;
    }

    /// <summary>Disconnects M&amp;S from the Online tab (setup of a scenario that needs it not connected).</summary>
    private void DisconnectMsInApp()
    {
        var s = OpenMs();
        Require(OnlinePage.StateOf(s) == StoreState.Connected, () => $"Marks & Spencer's page is not the connected one ({s})");
        Require(P.TapText("Disconnect account", s), () => "\"Disconnect account\" was not found");
        var dialog = Wait("The disconnect confirm", 8, OlScreen.DisconnectDialog);
        P.TapText("Disconnect", P.Settled(dialog, "Disconnect"));
        _current = P.WaitFor(x => x.Screen == OlScreen.StorePage && OnlinePage.StateOf(x) == StoreState.Disconnected, 12) ?? P.Read();
        Console.WriteLine($"Setup: Marks & Spencer disconnected in the app ({Current.Screen})");
        BackToOnlineList();
    }

    /// <summary>Connects M&amp;S with the M&amp;S login and waits for the DB (setup of a scenario that needs it connected).</summary>
    private void ConnectMsInApp()
    {
        OpenMsSheet();
        SubmitSheet(_data.MandS.Email, _data.MandS.Password);
        var c = WaitMsStatus("Connected", _connectStartedUtc, 200);
        Require(c?.Status == "Connected", () => $"Setup: Marks & Spencer did not connect within 200 s (DB {c?.Status})");
        BackToOnlineList();
    }

    private NulinkTool.Connection? WaitMsStatus(string status, DateTime sinceUtc, double seconds)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        NulinkTool.Connection? c;
        while (true)
        {
            c = MsDb();
            if ((c?.Status == status && c.StatusAt >= sinceUtc.AddSeconds(-5)) || DateTime.UtcNow > end)
            {
                return c;
            }

            Thread.Sleep(c?.Status == "ConnectionInProgress" ? 8000 : 2000);
            KeepAlive();
        }
    }

    /// <summary>A cheap Appium command: BrowserStack ends a session after ~90 s without one (run ol_ios5 during a DB wait).</summary>
    private static void KeepAlive()
    {
        try
        {
            _ = TestHost.Driver.Manage().Window.Size;
        }
        catch (Exception)
        {
            // the next real command reports a dead session
        }
    }

    /// <summary>Sleeps <paramref name="wait"/> with a keep-alive command every 30 s.</summary>
    private static void SleepAlive(TimeSpan wait)
    {
        var end = DateTime.UtcNow + wait;
        while (DateTime.UtcNow < end)
        {
            var chunk = end - DateTime.UtcNow;
            Thread.Sleep(chunk > TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : chunk);
            KeepAlive();
        }
    }

    // ---------- Given ----------

    [Given("^user is logged in with the online account and on Home$")]
    public void GivenOnHome() => Login();

    /// <summary>Home from any screen of the Online flow.</summary>
    internal static void BackToHome() => GoHome();

    /// <summary>Sanity: the Online tab scrolled back to its top and read (after the store list was checked).</summary>
    internal void ReadTop()
    {
        if (Current.Screen != OlScreen.Online)
        {
            BackToOnlineList();
        }

        // LinkPart scrolled the tab with one swipe up: one swipe down brings its top back.
        P.SwipeDown();
        _current = P.WaitFor(x => x.Screen == OlScreen.Online && x.Has("Get even more tokens"), 4) ?? P.Read();
    }

    [Given("^user is logged in with the online account and on the Online tab$")]
    public void GivenOnOnline()
    {
        Login();
        OpenOnline();
        LinkPart(NulinkTool.State(_data.Account.Email).Invitations);
    }

    [Given("^user is logged in with the online account and on the Online tab with Marks & Spencer not connected$")]
    public void GivenMsNotConnected()
    {
        Login();
        _balanceBefore = BalanceBefore();
        var c = MsSettled();
        OpenOnline();
        LinkPart(new[] { MandS });
        if (c?.Status == "Connected")
        {
            DisconnectMsInApp();
        }

        _msBefore = MsDb();
        _bonusesBefore = NulinkTool.Bonuses(_data.Account.Email).Count(b => b.Store == MandS);
        Require(_msBefore?.Status != "Connected", () => "Marks & Spencer is still connected");
    }

    [Given("^user is logged in with the online account and on the Online tab with Marks & Spencer connected$")]
    public void GivenMsConnected()
    {
        Login();
        var c = MsSettled();
        OpenOnline();
        LinkPart(new[] { MandS });
        if (c?.Status != "Connected")
        {
            ConnectMsInApp();
        }
    }

    // ---------- Online 1: tab ----------

    [When("^user opens the Online tab$")]
    public void WhenOpenOnline() => OpenOnline();

    [Then("^the first visit after a login on iOS should show \"Send your email receipts\" and \"Get Tokens\" should open the Online tab$")]
    public void ThenIntro()
    {
        if (!Ios)
        {
            Check(s_introShown != true, () => "Android showed the iOS Online intro");
            Console.WriteLine("Android: the Online tab opens without an intro (as discovered)");
            return;
        }

        if (!s_freshLogin)
        {
            Console.WriteLine("iOS: not the first Online visit after a login in this run: the intro is not expected");
            return;
        }

        Check(s_introShown == true, () => $"iOS showed no \"Send your email receipts\" on the first Online visit after the login (evidence {Evidence("no_intro")})");
        if (s_introShown != true)
        {
            return;
        }

        var all = string.Join(" ", s_introTexts);
        foreach (var t in new[] { "Send your email receipts", "Unlock even more tokens!", "Step 1", "Step 2", "Step 3", "See your token balance go up!",
                     "Want more tokens? 🎉", "Get the time bonus by sending the receipt the same day you purchased!" })
        {
            Check(s_introTexts.Contains(OnlinePage.Norm(t)) || all.Contains(OnlinePage.Norm(t), StringComparison.Ordinal),
                () => $"The Online intro has no \"{t}\" ({all})");
        }

        Check(_address is not null && all.Contains(_address, StringComparison.Ordinal), () => $"The Online intro does not show the forward address {_address}");
        Check(Current.Screen == OlScreen.Online, () => $"\"Get Tokens\" opened {Current.Screen}, not the Online tab");
    }

    [Then("^the Online tab should show its title, \"Get even more tokens\", its text and the account's forward address$")]
    public void ThenOnlineTop()
    {
        var s = Current;
        Check(s.Nodes.Any(n => OnlinePage.Norm(n.Label) == P.OnlineTitle && n.Y2 < Driver().Manage().Window.Size.Height / 5),
            () => $"The Online tab has no title \"{P.OnlineTitle}\" ({s})");
        Check(s.Has("Get even more tokens"), () => $"No \"Get even more tokens\" ({s})");
        Check(s.Has("Forward your email receipts to Shoppix and earn tokens, just like with paper receipts."), () => $"The forward text is missing ({s})");
        Check(s.Has("Tip: Copy address & forward your e-receipts to it."), () => $"The copy tip is missing ({s})");
        Check(_address is not null, () => $"No forward address <word>-<word>@staging.shoppix.me ({s}; evidence {Evidence("no_address")})");
        Console.WriteLine($"Forward address: {_address}");
    }

    private static OpenQA.Selenium.Appium.AppiumDriver Driver() => TestHost.Driver;

    [Then("^the Online tab should show \"\\+25\" \"Tokens per receipt\" and \"\\+5\" \"Same-day bonus\"$")]
    public void ThenBonuses()
    {
        var s = Current;
        foreach (var t in new[] { "+25", "Tokens per receipt", "+5", "Same-day bonus" })
        {
            Check(s.Has(t), () => $"The Online tab has no \"{t}\" ({s})");
        }
    }

    [When("^user taps Copy next to the forward address$")]
    public void WhenCopy()
    {
        var s = Current;
        var copy = s.Nodes.FirstOrDefault(n => OnlinePage.Norm(n.Label) == "Copy");
        Require(copy is not null, () => $"No Copy button next to the forward address ({s})");
        P.Tap(copy!);
        if (Ios)
        {
            // iOS ignores taps for a few seconds after Copy (probe lm4/lm5 21/12/2026: "Learn more!" did nothing right after
            // Copy and opened Details 5 s later); nothing in the page source shows when it ends.
            Thread.Sleep(4500);
        }

        if (!Ios)
        {
            var after = P.WaitFor(x => x.Nodes.Any(n => n.Desc == "Copied"), 3);
            Check(after is not null, () => "Android: the Copy icon did not change to \"Copied\"");
        }
    }

    [Then("^the clipboard should hold the forward address$")]
    public void ThenClipboard()
    {
        Thread.Sleep(300);
        var clip = P.Clipboard();
        if (ReceiptFiles.IsCloud && clip.Length == 0)
        {
            Console.WriteLine("NOT VERIFIABLE on BrowserStack: the device clipboard reads empty while the app is in front");
            return;
        }

        Check(clip == _address, () => $"The clipboard holds \"{clip}\", expected \"{_address}\"");
    }

    [When("^user taps \"Learn more!\" of the email part$")]
    public void WhenLearnMoreEmail()
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var s = P.Read();
            var link = s.Nodes.Where(n => OnlinePage.Norm(n.Label) == "Learn more!").OrderBy(n => n.Y1).ThenBy(n => n.Class == "Button" ? 0 : 1).FirstOrDefault();
            Require(link is not null, () => $"No \"Learn more!\" in the email part ({s})");
            if (attempt > 0 && Ios)
            {
                // iOS run ol_ios8 ignored two coordinate taps on the link: an element click.
                Driver().FindElements(OpenQA.Selenium.By.XPath("//XCUIElementTypeButton[@name='Learn more!']")).FirstOrDefault()?.Click();
            }
            else
            {
                P.Tap(link!);
            }

            var details = P.WaitForAny(attempt == 0 ? 5 : 10, OlScreen.Details);
            if (details is not null)
            {
                _current = details;
                return;
            }

            // A tap while the page still loads its stores is lost (iOS run ol_ios7): once more.
            Console.WriteLine("\"Learn more!\" did not open Details: tapping again");
        }

        Require(false, () => $"Details of the email part was not shown ({P.Read()}; evidence {Evidence("learn_more_email")})");
    }

    [Then("^\"Details\" should explain e-receipt forwarding with the forward address, 25 tokens and the 5 tokens bonus$")]
    public void ThenEmailDetails()
    {
        // The body loads a moment after the headings; the Galaxy S23 renders it in a WebView that is not in the page source
        // (run ol_abs2: only the headings; the screenshot shows the address, 25 tokens and the 5 tokens bonus).
        _current = P.WaitFor(x => Joined(x).Contains("25 tokens", StringComparison.Ordinal), 5) ?? P.Read();
        var all = Joined(Current);
        if (!Ios && ReceiptFiles.IsCloud && !all.Contains("25 tokens", StringComparison.Ordinal))
        {
            Check(all.Contains("How e-receipt forwarding works", StringComparison.Ordinal) && all.Contains("How it works", StringComparison.Ordinal) &&
                  all.Contains("What you'll earn", StringComparison.Ordinal), () => $"Details has not its headings ({all})");
            ScenarioEvidence.AttachScreen("2. Result: Details (its body is not in the page source on this device)");
            Console.WriteLine("NOT VERIFIABLE on this device: the Details body is not in the page source (screenshot attached)");
            return;
        }

        Check(all.Contains("How e-receipt forwarding works", StringComparison.Ordinal), () => $"Details has no \"How e-receipt forwarding works\" ({all})");
        Check(_address is not null && all.Contains(_address, StringComparison.Ordinal), () => $"Details does not show the forward address {_address} (evidence {Evidence("email_details")})");
        Check(all.Contains("25 tokens", StringComparison.Ordinal) && all.Contains("5 tokens bonus", StringComparison.Ordinal),
            () => $"Details does not tell 25 tokens and the 5 tokens bonus ({all})");
        Check(all.Contains("You can forward receipts from any email account", StringComparison.Ordinal), () => "Details does not tell any email account can forward");
    }

    [When("^user goes back on the Online flow$")]
    public void WhenBack()
    {
        P.Back(Current);
        Wait("The Online tab", 8, OlScreen.Online);
    }

    [When("^user taps Info on the Online tab$")]
    public void WhenInfo()
    {
        var s = Current.Screen == OlScreen.Online ? Current : P.Read();
        var info = s.Nodes.Where(n => OnlinePage.Norm(n.Label) == "Info" && n.Y2 < Driver().Manage().Window.Size.Height / 5).OrderBy(n => n.Class == "Button" ? 0 : 1).FirstOrDefault();
        if (info is null && !Ios)
        {
            P.SwipeDown();
            s = P.Read();
            info = s.Nodes.FirstOrDefault(n => n.Desc == "Info");
        }

        Require(info is not null, () => $"No Info button on the Online tab ({s})");
        P.Tap(info!);
        Wait("Info of the Online tab", 10, OlScreen.Info);
    }

    [Then("^the \"Email receipts\" tab should show \"Send your email receipts\", \"Unlock even more tokens!\" and 3 steps with the forward address$")]
    public void ThenInfoEmail()
    {
        // The first read has every text (iOS keeps off-screen ones; on the Redmi the last line is at the screen edge). The
        // tab must end at its top again: Android opens "Link account" with the scroll position of this tab (OL-05).
        var texts = Current.Texts;
        if (!texts.Contains("See your token balance go up!"))
        {
            // Galaxy S23 (run ol_abs1): the last step is below the fold.
            P.SwipeUp();
            texts = texts.Concat(P.Read().Texts).Distinct().ToList();
            P.ScrollContentToTop();
        }

        var all = string.Join(" ", texts);
        foreach (var t in new[] { "Send your email receipts", "Unlock even more tokens!", "Step 1", "Find the email containing your online receipt.",
                     "Step 2", "Step 3", "See your token balance go up!" })
        {
            Check(texts.Contains(OnlinePage.Norm(t)), () => $"The \"Email receipts\" tab has no \"{t}\" ({all})");
        }

        Check(_address is not null && all.Contains("Forward the email with the digital receipt to", StringComparison.Ordinal) &&
              all.Contains(_address, StringComparison.Ordinal), () => $"Step 2 does not show the forward address {_address} ({all})");
    }

    [Then("^the \"Link account\" tab should show \"Link your store account\" and its 5 steps:$")]
    public void ThenInfoLink(Table table)
    {
        var tab = OpenLinkTab();
        var texts = TextsToEnd(tab);
        var all = string.Join(" ", texts);
        Check(texts.Contains("Link your store account"), () => $"The \"Link account\" tab has no \"Link your store account\" ({all})");
        Check(texts.Contains("Unlock even more tokens!"), () => "The \"Link account\" tab has no \"Unlock even more tokens!\"");
        for (var i = 0; i < table.Rows.Count; i++)
        {
            var step = OnlinePage.Norm(table.Rows[i]["Step"]);
            Check(texts.Contains($"Step {i + 1}") && texts.Contains(step), () => $"The \"Link account\" tab has no \"Step {i + 1}\" \"{step}\" ({all})");
        }

        if (texts.Contains("Send us email receipts for your online purchases: online stores, groceries, deliveries - anything goes!"))
        {
            Console.WriteLine("Known defect OL-03: the \"Link account\" tab shows the email receipts text under \"Link your store account\"");
        }
    }

    private OlSnapshot OpenLinkTab()
    {
        var s = P.Read();
        if (s.Screen != OlScreen.Info)
        {
            s = Wait("Info of the Online tab", 6, OlScreen.Info);
        }

        if (!s.Has("Link your store account"))
        {
            // The tabs are at the top: the page may be scrolled down (e.g. after reading the "Email receipts" tab).
            if (s.Node("Link account") is not { } tabNode || tabNode.Y1 < 0)
            {
                P.SwipeDown();
                s = P.Read();
            }

            Require(P.TapText("Link account", s), () => $"No \"Link account\" tab ({s})");
            s = P.WaitFor(x => x.Has("Link your store account"), 3) ?? P.Read();
            // The new tab keeps the scroll position of the old one (OL-05; the tabs stay pinned): back to its top.
            for (var i = 0; i < 3 && !s.Has("Link your store account"); i++)
            {
                P.ScrollContentToTop();
                s = P.Read();
            }
        }

        _current = s;
        return s;
    }

    /// <summary>Texts of a scrolling page from the read down to its end (at most 2 swipes).</summary>
    private static List<string> TextsToEnd(OlSnapshot first)
    {
        var all = new List<string>(first.Texts);
        var last = first.Texts;
        for (var i = 0; i < 2; i++)
        {
            P.SwipeUp();
            var s = P.Read();
            if (s.Texts.SequenceEqual(last))
            {
                break;
            }

            all.AddRange(s.Texts.Where(t => !all.Contains(t)));
            last = s.Texts;
        }

        return all;
    }

    /// <summary>Section and button a store should show for its connection (discovery 21/12/2026).</summary>
    private static (string[] Sections, string[] Buttons) Expected(NulinkTool.Connection? c) => c?.Status switch
    {
        "Connected" => (new[] { "Active" }, new[] { "View" }),
        "ConnectionInProgress" => (new[] { "In progress" }, new[] { "View" }),
        "Disconnected" => (new[] { "Disconnected" }, new[] { "Reconnect" }),
        // A failed connection shows as disconnected (after a Nulink id or a bonus: Walmart run ol_and7, M&S iOS) or as available
        // (failed at once, e.g. "abc" on Android).
        "ConnectionFailed" => (new[] { "Disconnected", "Available to connect" }, new[] { "Reconnect", "Connect" }),
        _ => (new[] { "Available to connect" }, new[] { "Connect" }),
    };

    [Then("^\"Link your account\" should show its text and every store invited to the account \\(stage DB\\) in the section of its connection$")]
    public void ThenStoresBySection()
    {
        var state = NulinkTool.State(_data.Account.Email);
        var s = LinkPart(state.Invitations);
        bool Matches(OlSnapshot x) => OnlinePage.Stores(x, state.Invitations) is var list && state.Invitations.All(st =>
            list.FirstOrDefault(r => r.Name == st) is { } r && Expected(state.Of(st)).Sections.Contains(r.Section));
        if (!Matches(s))
        {
            // The list reloads a moment after the tab shows.
            s = P.WaitFor(x => x.Screen == OlScreen.Online && Matches(x), 8) ?? P.Read();
            _current = s;
        }

        Check(s.Has("Link your account"), () => $"No \"Link your account\" ({s})");
        Check(s.Has("Connect your shopping accounts and earn tokens automatically from your purchases."), () => $"The \"Link your account\" text is missing ({s})");
        var rows = OnlinePage.Stores(s, state.Invitations);
        foreach (var store in state.Invitations)
        {
            var row = rows.FirstOrDefault(r => r.Name == store);
            var c = state.Of(store);
            var (sections, buttons) = Expected(c);
            Check(row is not null, () => $"Invited store {store} is not listed ({s}; evidence {Evidence("store_missing")})");
            if (row is not null)
            {
                Check(sections.Contains(row.Section) && buttons.Contains(row.Button),
                    () => $"{store} (DB {c?.Status ?? "no connection"}) shows under \"{row.Section}\" with \"{row.Button}\", expected {string.Join("/", sections)} with {string.Join("/", buttons)}");
            }
        }

        foreach (var other in StoresDb().Select(x => x.Name).Where(n => !state.Invitations.Contains(n)))
        {
            Check(!s.Has(other), () => $"{other} is listed but not invited to the account");
        }

        Console.WriteLine("Stores: " + string.Join(", ", rows.Select(r => $"{r.Name} [{r.Section} / {r.Button}]")));
    }

    [When("^user taps \"Learn more!\" of \"Link your account\"$")]
    public void WhenLearnMoreLink()
    {
        // The link ends the page, right above the tab bar (iOS run ol_ios4 tapped the Receipt tab): the page is scrolled
        // to its end first, so the link sits clear of the bar.
        var height = Driver().Manage().Window.Size.Height;
        var s = P.Read();
        var linkPart = s.Has("Link your account");
        Pages.Receipts.RcNode? link = null;
        for (var i = 0; i < 3; i++)
        {
            link = s.Nodes.Where(n => OnlinePage.Norm(n.Label) == "Learn more!").OrderByDescending(n => n.Y1).FirstOrDefault();
            if (link is not null && link.CenterY < height - height / 7)
            {
                break;
            }

            P.SwipeUp();
            s = P.Read();
        }

        Require(link is not null && linkPart, () => $"No \"Learn more!\" under \"Link your account\" ({s})");
        P.Tap(link!);
        Wait("Details of \"Link your account\"", 10, OlScreen.Details);
    }

    [Then("^\"Details\" should open \"About M&S Sparks Linking\" and back should return to the Online tab$")]
    public void ThenLinkDetails()
    {
        var s = Current;
        Check(s.Has("About M&S Sparks Linking") && s.Has("What data will we collect?"), () => $"Details is not \"About M&S Sparks Linking\" ({s})");
        P.Back(s);
        var back = P.WaitForAny(8, OlScreen.Online);
        Check(back is not null, () => $"Back from Details showed {P.Read().Screen}, not the Online tab");
        _current = back ?? P.Read();
    }
}
