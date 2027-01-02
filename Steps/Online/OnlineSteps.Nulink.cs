using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Online;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Online;

public sealed partial class OnlineSteps
{
    private const string AbcEmail = "abc";

    /// <summary>An address that is no M&amp;S login (the wrong-details test never tries a wrong password on the real login).</summary>
    private static string NoSuchEmail => $"shoppix.nulink.nouser.{DateTime.UtcNow:MMddHHmmss}@example.com";

    private const string NoSuchPassword = "NoSuchPass-21";

    // ---------- Online 2: connect form ----------

    [When("^user opens Marks & Spencer's sign-in sheet$")]
    public void WhenOpenSheet()
    {
        var s = OpenMs();
        if (s.Screen == OlScreen.StorePage)
        {
            Check(s.Has("Connect your Marks & Spencer account") || s.Has("Account disconnected"),
                () => $"The Marks & Spencer page is neither the connect nor the disconnected page ({s})");
            Check(OnlinePage.StoreError(s) is null || _msBefore?.Status == "ConnectionFailed",
                () => $"The Marks & Spencer page shows \"{OnlinePage.StoreError(s)}\" though no connection failed (DB {_msBefore?.Status})");
            Require(P.TapText("Accept & Connect", s), () => $"No \"Accept & Connect\" ({s})");
            Wait("The Marks & Spencer sign-in sheet", 10, OlScreen.Sheet);
        }

        // The sheet slides in: its fields and button show a moment after its title (run ol_and7).
        _current = P.WaitFor(x => x.Screen == OlScreen.Sheet && x.Has("Password") && x.Has("Connect"), 5) ?? P.Read();
        ScenarioEvidence.AttachScreen("1. Before: the Marks & Spencer sign-in sheet");
    }

    [Then("^the sheet should show \"Marks & Spencer\", \"Use the same details you use to log in to Marks & Spencer\", \"Email\", \"Password\" and \"Connect\"$")]
    public void ThenSheetTexts()
    {
        var s = Current;
        foreach (var t in new[] { "Marks & Spencer", "Use the same details you use to log in to Marks & Spencer", "Email", "Password", "Connect" })
        {
            Check(s.Has(t), () => $"The sign-in sheet has no \"{t}\" ({s})");
        }

        var (email, password) = P.FieldValues(s);
        Check(email.Length == 0 && password.Length == 0, () => $"The sign-in sheet opens with \"{email}\" / \"{password}\" filled in");
    }

    [Then("^\"Connect\" should be disabled with both fields empty and with only the email$")]
    public void ThenConnectDisabledEmpty()
    {
        Check(!P.ConnectEnabled(Current), () => "\"Connect\" is enabled with both fields empty");
        P.TypeField(0, NoSuchEmail);
        var s = P.Read();
        Check(!P.ConnectEnabled(s), () => "\"Connect\" is enabled with only the email");
        _current = s;
    }

    private NulinkTool.Connection? _storeBefore;

    [Then("^the eye should show the typed password and hide it again$")]
    public void ThenEye()
    {
        P.TypeField(1, NoSuchPassword);
        P.R.HideKeyboard();
        var s = P.Read();
        Check(P.ConnectEnabled(s), () => "\"Connect\" stays disabled with an email and a password");
        Check(P.FieldValues(s).Password != NoSuchPassword, () => "The password shows in clear text before the eye is tapped");
        var eye = P.PasswordEye(s);
        Require(eye is not null, () => $"No eye button on the password field ({s})");
        P.Tap(eye!);
        var shown = P.WaitFor(x => P.FieldValues(x).Password == NoSuchPassword, 3);
        Check(shown is not null, () => $"The eye did not show the password (field: \"{P.FieldValues(P.Read()).Password}\")");
        if (shown is not null && P.PasswordEye(shown) is { } eye2)
        {
            P.Tap(eye2);
            var hidden = P.WaitFor(x => P.FieldValues(x).Password is { Length: > 0 } v && v != NoSuchPassword, 3);
            Check(hidden is not null, () => "The eye did not hide the password again");
        }

        _current = P.Read();
    }

    [Then("^\"Connect\" should stay disabled for the email \"abc\" on iOS \\(Android known defect OL-01\\)$")]
    public void ThenAbcMain()
    {
        var enabled = AbcEnabled();
        if (Ios)
        {
            Check(!enabled, () => $"iOS enables \"Connect\" for the email \"abc\" (evidence {Evidence("abc_enabled")})");
        }
        else
        {
            Console.WriteLine($"Android \"Connect\" with the email \"abc\": {(enabled ? "enabled (known defect OL-01)" : "disabled (OL-01 fixed?)")}");
        }

        ClearSheet();
    }

    [Then("^\"Connect\" should stay disabled for the email \"abc\" \\(known defect\\)$")]
    public void ThenAbcDefect()
    {
        var enabled = AbcEnabled();
        ScenarioEvidence.AttachScreen("2. Result: the sheet with the email \"abc\"");
        ClearSheet();
        P.CloseSheet();
        Check(!enabled, () => "\"Connect\" is enabled for the email \"abc\" (tapping it fails with \"Could not create store connection for user\")");
    }

    private bool AbcEnabled()
    {
        P.TypeField(1, NoSuchPassword);
        P.TypeField(0, AbcEmail);
        P.R.HideKeyboard();
        var s = P.Read();
        _current = s;
        return P.ConnectEnabled(s);
    }

    /// <summary>Empties both fields (nothing can be connected by mistake).</summary>
    private void ClearSheet()
    {
        P.TypeField(0, "");
        P.TypeField(1, "");
        _current = P.Read();
    }

    [When("^user closes the sheet$")]
    public void WhenCloseSheet()
    {
        P.R.HideKeyboard();
        if (P.Read().Screen == OlScreen.Sheet)
        {
            P.CloseSheet();
        }

        Wait("The Marks & Spencer page after closing the sheet", 8, OlScreen.StorePage);
    }

    [Then("^the (Marks & Spencer|Walmart) page should still offer \"Accept & Connect\" and the stage DB connection should not change$")]
    public void ThenStillOffers(string store)
    {
        var s = Current;
        Check(s.Has("Accept & Connect") && (s.Has($"Connect your {store} account") || s.Has("Account disconnected")),
            () => $"After closing the sheet the {store} page has no \"Accept & Connect\" ({s})");
        var before = store == MandS ? _msBefore : _storeBefore;
        var now = NulinkTool.State(_data.Account.Email).Of(store);
        Check(now?.Status == before?.Status && now?.StatusAt == before?.StatusAt,
            () => $"Closing the sheet changed the stage DB connection of {store}: {before?.Status} {before?.StatusAt:o} -> {now?.Status} {now?.StatusAt:o}");
    }

    [When("^user connects Marks & Spencer with an email and password that do not exist$")]
    public void WhenConnectWrong()
    {
        var s = Current.Screen == OlScreen.Sheet ? Current : P.Read();
        if (s.Screen != OlScreen.Sheet)
        {
            Require(P.TapText("Accept & Connect", s), () => $"No \"Accept & Connect\" ({s})");
            Wait("The Marks & Spencer sign-in sheet", 10, OlScreen.Sheet);
        }

        SubmitSheet(NoSuchEmail, NoSuchPassword);
        s_failedStartedUtc = _connectStartedUtc;
        Console.WriteLine($"Wrong-details connection started {_connectStartedUtc:HH:mm:ss} UTC");
    }

    [When("^user connects Marks & Spencer with the M&S login$")]
    public void WhenConnectReal()
    {
        OpenMsSheet();
        SubmitSheet(_data.MandS.Email, _data.MandS.Password);
        Console.WriteLine($"M&S login connection started {_connectStartedUtc:HH:mm:ss} UTC");
    }

    [Then("^the Marks & Spencer page should say the connection is in progress and may take up to 24 hours$")]
    public void ThenInProgressPage()
    {
        var s = Current;
        Check(OnlinePage.StateOf(s) == StoreState.InProgress && s.Has(OnlinePage.InProgressText),
            () => $"After Connect the page does not say \"{OnlinePage.InProgressText}\" ({s}; evidence {Evidence("not_in_progress")})");
        Check(!s.Has("Accept & Connect"), () => "The page still offers \"Accept & Connect\" while the connection is in progress");
        ScenarioEvidence.AttachScreen("2. Result: the connection is in progress");
    }

    [Then("^the stage DB should show the Marks & Spencer connection in progress$")]
    public void ThenDbInProgress()
    {
        var c = WaitMsStatus("ConnectionInProgress", _connectStartedUtc, 15);
        Check(c?.Status == "ConnectionInProgress" && c.VendorId is { Length: > 0 },
            () => $"Stage DB: the Marks & Spencer connection is {c?.Status} (vendor id {c?.VendorId}), expected ConnectionInProgress with a Nulink id");
    }

    [Then("^the Online tab should list Marks & Spencer under \"In progress\"$")]
    public void ThenListInProgress()
    {
        var s = BackToOnlineList();
        var db = MsDb();
        if (db?.Status != "ConnectionInProgress")
        {
            Console.WriteLine($"The connection is already {db?.Status}: the \"In progress\" section cannot be checked now");
            return;
        }

        var row = WaitMsRow(r => r?.Section == "In progress");
        Check(row?.Section == "In progress", () => $"Marks & Spencer shows under \"{row?.Section}\" with \"{row?.Button}\" while the connection is in progress ({Current})");
    }

    // ---------- Online 3: store pages ----------

    [Then("^every invited store other than Marks & Spencer should open \"Connect your <store> account\" in the state of its connection with its bonuses from the stage DB$")]
    public void ThenOtherStores()
    {
        var state = NulinkTool.State(_data.Account.Email);
        var others = state.Invitations.Where(n => n != MandS).ToList();
        Require(others.Count > 0, () => "The account has no invited store other than Marks & Spencer");
        // Stores whose row must not be tapped ("Reconnect") go first: the loop then ends on an opened store page, which the
        // Terms / Privacy step uses (run rv_and1: Walmart under "Disconnected" was last).
        var listed = OnlinePage.Stores(Current.Screen == OlScreen.Online ? Current : LinkPart(state.Invitations), others);
        others = others.OrderBy(n => listed.FirstOrDefault(r => r.Name == n)?.Button is "Connect" or "View" ? 1 : 0).ToList();
        for (var i = 0; i < others.Count; i++)
        {
            var store = others[i];
            var problems = _storeProblems[store] = new List<string>();
            var row = OnlinePage.Stores(Current.Screen == OlScreen.Online ? Current : LinkPart(state.Invitations), new[] { store }).FirstOrDefault();
            if (row?.ButtonNode is null)
            {
                Check(false, () => $"{store} has no button on the Online tab ({Current})");
                continue;
            }

            if (row.Button is not ("Connect" or "View"))
            {
                // "Reconnect" of a non-M&S store may start a stage connection and its web sign-in at once (rule: never
                // accept Amazon / Walmart): the row is only read.
                Console.WriteLine($"{store}: \"{row.Button}\" under \"{row.Section}\" is not tapped (only Connect / View are safe)");
                continue;
            }

            P.TapStoreButton(row);
            var page = Wait($"The {store} page", 10, OlScreen.StorePage);
            var db = StoresDb().FirstOrDefault(x => x.Name == store);
            var c = state.Of(store);
            Check(page.Has($"Connect your {store} account"), () => $"{store}: no \"Connect your {store} account\" ({page})");
            Check(page.Has("Please click on the link below for more information about our privacy policy, including how we will collect and use your data by linking your account.") ||
                  page.HasStarting("Please click on the link below for more information about our privacy policy"), () => $"{store}: the consent text is missing ({page})");
            if (c?.Status == "ConnectionInProgress")
            {
                // A connection started earlier (e.g. Walmart's web sign-in left open, run ol_and5): the page shows it.
                Console.WriteLine($"{store}: connection in progress since {c.StatusAt:dd/MM HH:mm} UTC (Nulink id {c.VendorId})");
                Check(OnlinePage.StateOf(page) == StoreState.InProgress && !page.Has("Accept & Connect"),
                    () => $"{store}: stage DB ConnectionInProgress but the page is {OnlinePage.StateOf(page)} ({page})");
            }
            else
            {
                Check(page.Has("Accept & Connect") && page.Has("What you'll earn"), () => $"{store}: no \"Accept & Connect\" / \"What you'll earn\" ({page})");
            }

            var signup = OnlinePage.BonusRightOf(page, "Signup bonus:");
            var scan = OnlinePage.BonusRightOf(page, "Every scan earns you:");
            Check(db is not null && signup == db.SignupBonus && scan == db.ReceiptBonus,
                () => $"{store}: the page shows signup +{signup} and per scan +{scan}, stage DB {db?.SignupBonus} / {db?.ReceiptBonus}");

            // Information about account connection (the FAQ of the store's DB row).
            P.TapLink("Information about account connection", page);
            var details = P.WaitForAny(8, OlScreen.Details);
            if (details is null)
            {
                problems.Add($"\"Information about account connection\" opened {P.Read().Screen} (evidence {Evidence("info_" + store)})");
            }
            else
            {
                var about = details.Texts.FirstOrDefault(t => Regex.IsMatch(t, @"^About .+ Linking$"));
                Console.WriteLine($"{store}: Information shows \"{about}\"");
                if (about is null || !details.Has("What data will we collect?") || !details.Has("How will we use your data?"))
                {
                    problems.Add($"\"Information about account connection\" shows no \"About ... Linking\" with its sections ({details})");
                }

                P.Back(details);
                if (P.WaitForAny(8, OlScreen.StorePage) is null)
                {
                    problems.Add($"Back from Information showed {P.Read().Screen}, not the store page");
                }
            }

            _current = P.Read();
            if (i < others.Count - 1)
            {
                BackToOnlineList();
            }
        }
    }

    [Then("^\"Information about account connection\" of each store page should open \"Details\" with \"About <\\.\\.\\.> Linking\" and back should return$")]
    public void ThenStoreInformation()
    {
        foreach (var (store, problems) in _storeProblems)
        {
            foreach (var p in problems)
            {
                Check(false, () => $"{store}: {p}");
            }
        }
    }

    [Then("^\"Terms\" should open \"Terms and Conditions\" and \"Privacy\" should open \"Privacy Policy\" and back should return to the store page$")]
    public void ThenTermsPrivacy()
    {
        foreach (var (link, title) in new[] { ("Terms", "Terms and Conditions"), ("Privacy", "Privacy Policy") })
        {
            OlSnapshot? web = null;
            // The page can still settle after Back (scroll reset): a fresh read, and one more try when the tap was lost.
            for (var attempt = 0; attempt < 2 && web is null; attempt++)
            {
                var page = P.WaitFor(x => x.Screen == OlScreen.StorePage && x.Node(link) is not null, 6) ?? P.Read();
                if (!P.TapText(link, page))
                {
                    break;
                }

                web = P.WaitFor(x => x.Screen == OlScreen.WebPage && x.Has(title), 8);
                if (web is null && attempt == 0)
                {
                    Console.WriteLine($"\"{link}\" tap did not open \"{title}\": tapping again");
                }
            }

            Check(web is not null, () => $"\"{link}\" did not open \"{title}\" ({P.Read()}; evidence {Evidence(link)})");
            if (web is null)
            {
                continue;
            }

            P.Back(web);
            var back = P.WaitForAny(8, OlScreen.StorePage);
            Check(back is not null, () => $"Back from \"{title}\" showed {P.Read().Screen}, not the store page");
            _current = back ?? P.Read();
        }
    }

    // ---------- Online 4: failed connection ----------

    [Given("^user is logged in with the online account and a Marks & Spencer connection with details that do not exist was started$")]
    public void GivenFailedStarted()
    {
        if (s_failedStartedUtc is null)
        {
            Console.WriteLine("No wrong-details connection in this run yet: starting one");
            GivenMsNotConnected();
            WhenOpenSheet();
            WhenConnectWrong();
        }
        else
        {
            Login();
        }

        _balanceBefore ??= BalanceBefore();
    }

    [When("^the stage DB shows the connection failed$")]
    public void WhenDbFailed()
    {
        var started = s_failedStartedUtc!.Value;
        var c = WaitMsStatus("ConnectionFailed", started, Math.Max(30, 240 - (DateTime.UtcNow - started).TotalSeconds));
        Require(c?.Status == "ConnectionFailed" && c.StatusAt >= started.AddSeconds(-5),
            () => $"Stage DB: the wrong-details connection is {c?.Status} at {c?.StatusAt:HH:mm:ss}, not failed within 4 min of {started:HH:mm:ss}");
        Console.WriteLine($"Nulink refused the wrong details after {(c!.StatusAt!.Value - started).TotalSeconds:F0} s");
    }

    [Then("^the newest notification should be \"([^\"]*)\" with \"([^\"]*)\"$")]
    public void ThenNewestNotification(string heading, string message)
    {
        if (P.Read().Screen != OlScreen.Home)
        {
            _current = GoHome();
        }

        var n = PageFactory.Notifications();
        Pages.Notifications.NotificationsSnapshot? opened = null;
        for (var attempt = 0; attempt < 2 && opened is null; attempt++)
        {
            try
            {
                P.WaitForAny(6, OlScreen.Home);
                opened = n.Open();
            }
            catch (OpenQA.Selenium.WebDriverException ex) when (attempt == 0)
            {
                // iOS run ol_ios11: the bell was not found after a long DB wait (something over Home): Home again, once more.
                Console.WriteLine($"The bell could not be tapped ({ex.Message.Split('\n')[0]}; evidence {Evidence("bell")}): trying again");
                _current = GoHome();
            }
        }

        Require(opened is not null, () => $"The Notifications list did not open (evidence {Evidence("notifications")})");
        static bool Fresh(Pages.Notifications.NotificationItem i) => i.Time is "Just now" || Regex.IsMatch(i.Time, @"^[1-5] mins? ago$");
        // Nulink purchases can add "Snap receipts within 7 days" notifications right after a connection: the first 4. The
        // notification can come a few seconds after the stage DB status: the list is pulled down to reload meanwhile.
        var wanted = ReceiptsPage.Norm(heading);
        var item = opened!.Items.Take(4).FirstOrDefault(i => i.Heading == wanted && Fresh(i));
        for (var i = 0; i < 12 && item is null; i++)
        {
            Thread.Sleep(3000);
            n.PullToRefresh();
            var again = n.WaitFor(x => x.IsList && x.Items.Count > 0, 6) ?? n.Read();
            item = again.Items.Take(4).FirstOrDefault(x => x.Heading == wanted && Fresh(x));
            opened = again;
        }

        item ??= opened.Items.Take(6).FirstOrDefault(i => i.Heading == wanted);
        Require(item is not null, () => $"No notification \"{heading}\" among the newest ({string.Join(" | ", opened.Items.Take(5).Select(i => $"{i.Heading} [{i.Time}]"))})");
        Check(item!.Message == ReceiptsPage.Norm(message), () => $"\"{heading}\" says \"{item.Message}\", expected \"{message}\"");
        var minutes = Regex.Match(item.Time, @"^(\d+) mins? ago$") is { Success: true } m ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : (int?)null;
        if (!Fresh(item) && minutes is < 15)
        {
            // Run ol_and8: a reconnect 7 min after the previous one got no new notification (ol_and2/5, 20 min apart, did).
            Console.WriteLine($"NOT VERIFIABLE now: no new \"{heading}\"; the last one is {item.Time} old (the server seems not to repeat it within a few minutes)");
        }
        else
        {
            Check(Fresh(item), () => $"\"{heading}\" is {item.Time} old, expected the one of this run (none newer within ~60 s)");
        }
        _notification = (heading, item.Body);
        ScenarioEvidence.AttachScreen($"2. Result: notification \"{heading}\"");
    }

    private (string Heading, Pages.Rewards.UiNode Body)? _notification;

    [When("^user taps that notification$")]
    public void WhenTapNotification()
    {
        Require(_notification is not null, () => "No notification was found before");
        var n = PageFactory.Notifications();
        n.Tap(_notification!.Value.Body);
        // "connection not established" opens the store page with its sign-in sheet on top (Android 21/12/2026).
        if (P.WaitForAny(6, OlScreen.StorePage, OlScreen.Sheet) is null && n.Read().IsList)
        {
            // A tap while the list still moves is lost (Galaxy S23, run ol_abs1): once more.
            Console.WriteLine("The notification tap did not open a page: tapping again");
            var again = n.Read().Item(_notification.Value.Heading);
            n.Tap(again?.Body ?? _notification.Value.Body);
        }

        Wait($"The page \"{_notification.Value.Heading}\" opens", 10, OlScreen.StorePage, OlScreen.Sheet);
    }

    [Then("^the Marks & Spencer page should open and offer to connect again without a token change$")]
    public void ThenFailedPage()
    {
        var s = Current;
        if (s.Screen == OlScreen.Sheet)
        {
            Console.WriteLine("The notification opened the Marks & Spencer sign-in sheet");
            s = P.WaitFor(x => x.Screen == OlScreen.Sheet && x.Has("Connect"), 4) ?? P.Read();
            Check(s.Has("Use the same details you use to log in to Marks & Spencer") && s.Has("Connect"), () => $"The sign-in sheet is not the M&S one ({s})");
            var (email, password) = P.FieldValues(s);
            Check(email.Length == 0 && password.Length == 0, () => $"The sign-in sheet keeps the failed details (\"{email}\")");
            P.CloseSheet();
            s = Wait("The Marks & Spencer page under the sheet", 8, OlScreen.StorePage);
        }

        Check(s.Has("Connect your Marks & Spencer account") || s.Has("Account disconnected"), () => $"The notification opened another page ({s})");
        Check(s.Has("Accept & Connect"), () => $"The Marks & Spencer page does not offer \"Accept & Connect\" after the failure ({s})");
        Check(OnlinePage.StoreError(s) == "Something went wrong, We couldn't connect your Marks & Spencer account. Please try again later.",
            () => $"After the failure the page shows the error \"{OnlinePage.StoreError(s)}\", expected \"Something went wrong, We couldn't connect your Marks & Spencer account. Please try again later.\"");
        Console.WriteLine($"Failed connection page: {OnlinePage.StateOf(s)}, error \"{OnlinePage.StoreError(s)}\"");
        var linking = CheckBalance(_balanceBefore, "after a failed connection");
        Check(linking.Count == 0, () => $"A failed connection gave {string.Join(", ", linking.Select(l => $"{l.Reason} {l.Description} +{l.Value}"))}");
    }

    [Then("^the Online tab should list Marks & Spencer with \"Reconnect\" or \"Connect\" and not as active$")]
    public void ThenListAfterFail()
    {
        OpenOnline();
        LinkPart(new[] { MandS });
        var row = WaitMsRow(r => r is not null && r.Section is "Disconnected" or "Available to connect");
        Check(row is not null && row.Section is "Disconnected" or "Available to connect" && row.Button is "Reconnect" or "Connect",
            () => $"After the failed connection Marks & Spencer shows under \"{row?.Section}\" with \"{row?.Button}\" ({Current})");
    }

    // ---------- Online 5: connect ----------

    [Then("^the stage DB should show Marks & Spencer connected within 3 minutes and purchases received after the connection$")]
    public void ThenDbConnected()
    {
        var c = WaitMsStatus("Connected", _connectStartedUtc, 200);
        Require(c?.Status == "Connected", () => $"Stage DB: Marks & Spencer is {c?.Status} {200} s after Connect (vendor id {c?.VendorId})");
        Console.WriteLine($"Connected after {(c!.StatusAt!.Value - _connectStartedUtc).TotalSeconds:F0} s (Nulink id {c.VendorId})");
        _connectedUtc = c.StatusAt!.Value;
        // Nulink sends the purchases in batches (~every 2 min, run ol_ios7 had none in the first 45 s): checked at the end of
        // the scenario (History step), so the wait overlaps the other checks.
    }

    private DateTime _connectedUtc;

    /// <summary>Waits (up to 150 s after the connection) until Nulink delivered a purchase after the connection.</summary>
    private void CheckPurchasesAfterConnect()
    {
        var c = MsDb();
        while ((c?.LastPurchase is null || c.LastPurchase < _connectStartedUtc) && DateTime.UtcNow < _connectedUtc.AddSeconds(150))
        {
            SleepAlive(TimeSpan.FromSeconds(10));
            c = MsDb();
        }

        Check(c?.LastPurchase >= _connectStartedUtc,
            () => $"Stage DB: no purchase received within 150 s after the connection at {_connectedUtc:HH:mm:ss} UTC (last {c?.LastPurchase:HH:mm:ss})");
        if (c?.LastPurchase >= _connectStartedUtc)
        {
            Console.WriteLine($"First purchase after the connection: {(c.LastPurchase!.Value - _connectedUtc).TotalSeconds:F0} s after it");
        }
    }

    [Then("^the Marks & Spencer page should say \"Your Marks & Spencer account is connected\\.\" with \"Disconnect account\", \\+50 signup bonus and \\+25 per scan$")]
    public void ThenConnectedPage()
    {
        var s = Current;
        Check(OnlinePage.StateOf(s) == StoreState.Connected && s.Has("Disconnect account"), () => $"The page is not the connected one ({s})");
        Check(s.HasStarting("We'll automatically track and reward eligible purchases going forward - no need to upload or forward receipts."),
            () => $"The connected page's text is missing ({s})");
        var db = StoresDb().First(x => x.Name == MandS);
        Check(OnlinePage.BonusRightOf(s, "Signup bonus:") == db.SignupBonus && OnlinePage.BonusRightOf(s, "Every scan earns you:") == db.ReceiptBonus,
            () => $"The connected page shows other bonuses than the stage DB ({db.SignupBonus} / {db.ReceiptBonus})");
    }

    [Then("^the Online tab should list Marks & Spencer under \"Active\" with \"View\"$")]
    public void ThenListActive()
    {
        BackToOnlineList();
        var row = WaitMsRow(r => r?.Section == "Active");
        if (row?.Section != "Active")
        {
            // The list follows the connection with a delay (user, 01/01/2027: by design; Home and back to Online shows it;
            // iOS sanity S18 fx1 / fx3 / fx4): read it again after another tab, then wait once more.
            Console.WriteLine($"M&S shows under \"{row?.Section}\" right after the connection: Home and back to Online");
            RefreshOnline(NulinkTool.State(_data.Account.Email).Invitations);
            row = WaitMsRow(r => r?.Section == "Active", 15);
        }

        Check(row?.Section == "Active" && row.Button == "View", () => $"Connected Marks & Spencer shows under \"{row?.Section}\" with \"{row?.Button}\" ({Current})");
    }

    [Then("^the account should have one Marks & Spencer \"Account Linking Bonus\" of 50 \\(stage DB\\) and the same token balance as before the connection$")]
    public void ThenOneBonus()
    {
        var bonuses = NulinkTool.Bonuses(_data.Account.Email).Where(b => b.Store == MandS).ToList();
        var db = StoresDb().First(x => x.Name == MandS);
        Check(bonuses.Count == 1 && bonuses[0].Value == db.SignupBonus,
            () => $"Stage DB has {bonuses.Count} Marks & Spencer \"Account Linking Bonus\" ({string.Join(", ", bonuses.Select(b => $"+{b.Value} {b.Date:o}"))}), expected one of +{db.SignupBonus}");
        var gained = (bonuses.Count - _bonusesBefore) * db.SignupBonus;
        var linking = CheckBalance(_balanceBefore, "after the connection");
        Check(linking.Sum(l => l.Value) == gained, () => $"This connection gave {linking.Sum(l => l.Value)} linking bonus tokens, expected {gained}");
        Console.WriteLine($"Signup bonus: {(gained > 0 ? $"+{gained} for the first connection" : "already received, none again")}");
    }

    [Then("^History should show the newest Nulink receipt of Marks & Spencer with its purchase date, total and status from the stage DB$")]
    public void ThenHistoryNulink()
    {
        CheckPurchasesAfterConnect();
        CheckNewestNulinkReceipt(strict: Ios);
    }

    /// <summary>
    /// Known defect AN-17 (user, 01/01/2027; runs rg_L, rg_B, fx1_L/B): Android shows the Nulink M&amp;S receipt as
    /// "Not approved | Invalid receipt" with purchase date and total "--" (the stage DB has them; iOS shows "From more than
    /// 7 days ago" with both). No new connection is needed: the account keeps its Nulink receipts in History.
    /// </summary>
    [Then("^History should show the newest Nulink receipt of Marks & Spencer rejected \"From more than 7 days ago\" with its purchase date and total$")]
    public void ThenHistoryNulinkStrict() => CheckNewestNulinkReceipt(strict: true);

    /// <summary>The newest Nulink receipt in History against the stage DB. Not strict (Android normal scenario): the known
    /// defect AN-17 is logged and its checks left to the known-defect scenario; the other checks stay.</summary>
    private void CheckNewestNulinkReceipt(bool strict)
    {
        // The purchases Nulink sent (with the receipt each made); old purchases come in rejected.
        var purchases = NulinkTool.Purchases(_data.Account.Email, DateTime.UtcNow.AddDays(-30)).Where(p => p.ReceiptId is not null).ToList();
        Require(purchases.Count > 0, () => "Stage DB: the account has no Nulink receipt");
        var r = P.R;
        if (P.Read().Screen != OlScreen.Home)
        {
            _current = GoHome();
        }

        r.TapTab("History");
        var h = r.WaitForAny(12, ReceiptScreen.History, ReceiptScreen.SendingReceipts);
        if (h?.Screen == ReceiptScreen.SendingReceipts)
        {
            r.Back(h);
            h = r.WaitForAny(8, ReceiptScreen.History);
        }

        Require(h is not null, () => $"History did not open (evidence {Evidence("history")})");
        h = r.WaitFor(x => x.Screen == ReceiptScreen.History && x.Rows.Count > 0, 10) ?? h;
        var rows = r.CollectRows(2, h);
        var nulink = rows.Where(x => P.NulinkIcon is null ? x.Status == ReceiptStatus.Rejected : x.Icon == P.NulinkIcon).ToList();
        Require(nulink.Count > 0, () => $"History shows no Nulink receipt in its first screens ({string.Join(" / ", rows.Select(x => $"{x.Key} {x.Icon}"))}; evidence {Evidence("no_nulink_row")})");
        var row = nulink[0];
        var an17 = !strict && row.Reason == "Invalid receipt";
        if (an17)
        {
            Console.WriteLine($"KNOWN DEFECT AN-17: the Nulink row is \"{row.Key}\" (expected \"From more than 7 days ago\"); date, total and reason are checked in the known-defect scenario");
        }

        Check(row.Status == ReceiptStatus.Rejected && (an17 || row.Reason == "From more than 7 days ago"),
            () => $"The Nulink row is \"{row.Key}\", expected \"Not approved\" \"From more than 7 days ago\" (the M&S login's purchases are old)");
        // Tap the row where it is now: after CollectRows the list may be scrolled, and newer receipts (e.g. passive ones
        // of the same account) can push it off the top screen (run fx3_J_online: a stale row opened an Amazon receipt).
        bool Same(ReceiptRow x) => x.Key == row.Key && (P.NulinkIcon is null || x.Icon == P.NulinkIcon);
        var cur = r.Read();
        var again = cur.Rows.FirstOrDefault(Same);
        if (again is null)
        {
            r.ScrollToTop();
            cur = r.Read();
            again = cur.Rows.FirstOrDefault(Same);
        }

        if (again is null)
        {
            r.CollectRows(2, cur);
            again = r.Read().Rows.FirstOrDefault(Same);
        }

        Require(again is not null, () => $"The Nulink row \"{row.Key}\" could not be found again to open it (evidence {Evidence("nulink_row_lost")})");
        r.Tap(again!.Node);
        var d = r.WaitForAny(10, ReceiptScreen.Details);
        Require(d is not null, () => $"The Nulink receipt did not open (evidence {Evidence("nulink_details")})");
        // iOS shows "Loading receipt details" first (run fx1_I_online: read while loading): wait until it is gone.
        d = r.WaitFor(x => x.Screen == ReceiptScreen.Details && !x.Has("Loading receipt details"), 12) ?? d;
        ScenarioEvidence.AttachScreen("3. After: the Nulink receipt in History");
        var dates = d!.Texts.Where(t => ReceiptsPage.Date.IsMatch(t)).ToList();
        var purchase = d.ValueBelow("Purchase date:") ?? d.ValueRightOf("Purchase date:") ?? dates.FirstOrDefault();
        var total = d.Texts.FirstOrDefault(t => ReceiptsPage.Money.IsMatch(t));
        if (!strict && !an17 && d.Has("--/--/----"))
        {
            // AN-17 can show only in the details: the row says "From more than 7 days ago" (run fx7_L_online).
            an17 = true;
            Console.WriteLine("KNOWN DEFECT AN-17: the Nulink receipt details show date / total \"--\" and no reason; checked in the known-defect scenario");
        }

        Check(d.Has("Not approved") && d.Has("Your receipt has been rejected.") && (an17 || (d.Has(MandS) && d.Has("From more than 7 days ago"))),
            () => $"The Nulink receipt details are not M&S rejected \"From more than 7 days ago\" ({string.Join(" | ", d.Texts.Take(20))})");
        Check(d.Has("Receipt rejected") && d.Has("Total tokens earned") && d.Texts.Count(t => t == "0 tokens") >= 2,
            () => $"The Nulink receipt's token summary is not 0 tokens ({string.Join(" | ", d.Texts.Take(24))})");
        var match = purchases.FirstOrDefault(p => p.PurchaseDate is { } pd &&
                                                  (pd.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) == purchase ||
                                                   pd.AddHours(1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) == purchase) &&
                                                  p.Total is { } t && $"£{t:0.00}" == total);
        Check(an17 || (match is not null && match.ReceiptState == "REJECTED"),
            () => $"No Nulink purchase in the stage DB with date {purchase} and total {total} ({string.Join(", ", purchases.Take(8).Select(p => $"{p.PurchaseDate:dd/MM/yyyy} £{p.Total:0.00} {p.ReceiptState}"))})");
        Console.WriteLine($"Nulink receipt in History: {purchase} {total} = invoice {match?.Invoice} ({match?.ReceiptState})");
        r.Back(d);
    }

    // ---------- Online 6: disconnect ----------

    [When("^user opens Marks & Spencer with \"View\" and taps \"Disconnect account\"$")]
    public void WhenOpenDisconnect()
    {
        var s = OpenMs();
        Require(OnlinePage.StateOf(s) == StoreState.Connected, () => $"\"View\" did not open the connected page ({s})");
        P.TapText("Disconnect account", s);
        Wait("The disconnect confirm", 8, OlScreen.DisconnectDialog);
    }

    [Then("^\"Are you sure you want to disconnect\\?\" should list what disconnecting means with \"Cancel\" and \"Disconnect\"$")]
    public void ThenDisconnectDialog()
    {
        var s = Current;
        var lines = new[] { "Are you sure you want to disconnect?", "Disconnecting your Marks & Spencer account means:", "No automatic reward tracking.",
            "You'll need to upload receipts again to earn tokens.", "You can reconnect at any time.", "Cancel", "Disconnect" };
        if (Ios && !lines.All(s.Has))
        {
            // The iOS profile reads the tree to depth 30: the dialog's lines are children of a text view one level deeper
            // (discovery oi/i22 at the default depth shows them; runs rg/rr/fx1/fx4 at 30 did not). Read once deeper.
            _current = s = ReadDeeper();
        }

        foreach (var t in lines)
        {
            // iOS also keeps every line in the value of the dialog's parent text view (discovery oi/i22), where the line
            // nodes themselves can be left out of the tree.
            var shown = s.Has(t) || (Ios && s.Raw.Nodes.Any(n => OnlinePage.Norm(n.Value).Contains(OnlinePage.Norm(t), StringComparison.Ordinal)));
            Check(shown, () => $"The disconnect confirm has no \"{t}\" ({s})");
        }

        ScenarioEvidence.AttachScreen("1. Before: the disconnect confirm");
    }

    private OlSnapshot ReadDeeper()
    {
        var settings = StepHelpers.Driver as OpenQA.Selenium.Appium.iOS.Interfaces.IHasSettings;
        try
        {
            settings?.SetSetting("snapshotMaxDepth", 60);
            return P.Read();
        }
        finally
        {
            settings?.SetSetting("snapshotMaxDepth", 30);
        }
    }

    [When("^user cancels the disconnect$")]
    public void WhenCancelDisconnect()
    {
        P.TapText("Cancel", Current);
        Wait("The Marks & Spencer page after Cancel", 8, OlScreen.StorePage);
    }

    [Then("^the Marks & Spencer page should still say \"Your Marks & Spencer account is connected\\.\" and the stage DB should show it connected$")]
    public void ThenStillConnected()
    {
        Check(OnlinePage.StateOf(Current) == StoreState.Connected, () => $"After Cancel the page is {OnlinePage.StateOf(Current)} ({Current})");
        var c = MsDb();
        Check(c?.Status == "Connected", () => $"Stage DB after Cancel: {c?.Status}");
    }

    private DateTime _disconnectedUtc;

    [When("^user taps \"Disconnect account\" and confirms with \"Disconnect\"$")]
    public void WhenDisconnect()
    {
        var s = Current.Screen == OlScreen.DisconnectDialog ? Current : null;
        if (s is null)
        {
            P.TapText("Disconnect account", Current);
            s = Wait("The disconnect confirm", 8, OlScreen.DisconnectDialog);
        }

        _disconnectedUtc = DateTime.UtcNow;
        P.TapText("Disconnect", P.Settled(s, "Disconnect"));
        _current = P.WaitFor(x => x.Screen == OlScreen.StorePage && OnlinePage.StateOf(x) == StoreState.Disconnected, 12) ?? P.Read();
    }

    [Then("^the Marks & Spencer page should show \"Account disconnected\", \"We'll miss you!\", its text and \"Accept & Connect\"$")]
    public void ThenDisconnectedPage()
    {
        var s = Current;
        Check(OnlinePage.StateOf(s) == StoreState.Disconnected, () => $"After Disconnect the page is {OnlinePage.StateOf(s)} ({s}; evidence {Evidence("not_disconnected")})");
        var all = Joined(s);
        foreach (var t in new[] { "Account disconnected", "We'll miss you!", "You've disconnected your Marks & Spencer account.",
                     "Automatic purchase tracking has been turned off for this retailer.", "You're free to reconnect whenever you want.",
                     "Accept & Connect", "Your tokens are on hold.", "All earned rewards remain in your account — nothing is lost." })
        {
            Check(all.Contains(OnlinePage.Norm(t), StringComparison.Ordinal), () => $"The disconnected page has no \"{t}\" ({s})");
        }

        ScenarioEvidence.AttachScreen("2. Result: Account disconnected");
    }

    [Then("^the stage DB should show the Marks & Spencer connection disconnected$")]
    public void ThenDbDisconnected()
    {
        var c = WaitMsStatus("Disconnected", _disconnectedUtc, 15);
        Check(c?.Status == "Disconnected", () => $"Stage DB after Disconnect: {c?.Status}");
    }

    [Then("^the Online tab should list Marks & Spencer under \"Disconnected\" with \"Reconnect\"$")]
    public void ThenListDisconnected()
    {
        P.Back(Current);
        var back = P.WaitForAny(8, OlScreen.Online) ?? P.Read();
        if (!Ios)
        {
            var stale = MsRow(LinkPart(new[] { MandS }));
            Console.WriteLine($"Android list right after Back: \"{stale?.Section}\" / \"{stale?.Button}\" (by design: the list updates after another tab, user 02/01/2027)");
        }

        _current = back;
        _current = Ios ? LinkPart(new[] { MandS }) : RefreshOnline(new[] { MandS });
        var row = WaitMsRow(r => r?.Section == "Disconnected");
        Check(row?.Section == "Disconnected" && row.Button == "Reconnect", () => $"Disconnected Marks & Spencer shows under \"{row?.Section}\" with \"{row?.Button}\" ({Current})");
    }

    // ---------- Known defects ----------

    [When("^user scrolls the \"Email receipts\" tab to its end$")]
    public void WhenScrollEmailTab() => TextsToEnd(Current);

    [Then("^the \"Link account\" tab should show \"Link your store account\" at its top \\(known defect\\)$")]
    public void ThenLinkTabTop()
    {
        var s = P.Read();
        Require(P.TapText("Link account", s), () => $"No \"Link account\" tab ({s})");
        var tab = P.WaitFor(x => x.Has("Link your store account"), 3) ?? P.Read();
        ScenarioEvidence.AttachScreen("2. Result: \"Link account\" after the \"Email receipts\" tab was scrolled");
        Check(tab.Has("Link your store account") && tab.Has("Unlock even more tokens!"),
            () => $"\"Link account\" opens scrolled down (the scroll position of \"Email receipts\"): no \"Link your store account\" / \"Unlock even more tokens!\" until the user scrolls up ({tab})");
    }

    private static DateTime? s_disconnectedAt;

    [Given("^Marks & Spencer of the online account is disconnected$")]
    public void GivenMsDisconnected()
    {
        _data = OnlineData.Load();
        var c = MsDb();
        if (c?.Status != "Disconnected")
        {
            GivenMsConnected();
            WhenOpenDisconnect();
            WhenDisconnect();
            c = WaitMsStatus("Disconnected", _disconnectedUtc, 15);
        }

        Require(c?.Status == "Disconnected" && c.StatusAt is not null, () => $"Marks & Spencer is {c?.Status}");
        s_disconnectedAt = c!.StatusAt;
    }

    [When("^3 minutes pass after the disconnection$")]
    public void WhenThreeMinutes()
    {
        var wait = s_disconnectedAt!.Value.AddMinutes(3) - DateTime.UtcNow;
        if (wait > TimeSpan.Zero)
        {
            Console.WriteLine($"Waiting {wait.TotalSeconds:F0} s for purchases after the disconnection");
            SleepAlive(wait);
        }
    }

    [Then("^the stage DB should have no Nulink purchase of the account received after the disconnection$")]
    public void ThenNoPurchaseAfterDisconnect()
    {
        var after = NulinkTool.Purchases(_data.Account.Email, s_disconnectedAt!.Value.AddSeconds(5));
        Check(after.Count == 0, () => $"{after.Count} Nulink purchases arrived after the disconnection at {s_disconnectedAt:HH:mm:ss} UTC: " +
                                      string.Join(", ", after.Take(6).Select(p => $"invoice {p.Invoice} at {p.Created:HH:mm:ss} ({p.ReceiptState ?? "no receipt"})")));
    }

    // ---------- Hooks ----------

    [BeforeScenario(Order = 100)]
    public void Prepare(ScenarioContext scenario)
    {
        var tags = scenario.ScenarioInfo.CombinedTags;
        if (tags.Contains("android") != tags.Contains("ios") && tags.Contains("ios") != Ios)
        {
            Assert.Ignore($"{(Ios ? "Android" : "iOS")} only");
        }

        P.R.StartSession();
    }

    [AfterScenario(Order = 9500)]
    public void ReportChecks(ScenarioContext scenario)
    {
        if (scenario.TestError is null)
        {
            _checks.AssertAll();
        }
    }

    [AfterScenario(Order = 9000)]
    public void Cleanup(ScenarioContext scenario)
    {
        // Online 6 disconnects M&S; when it fails (or Online 5 fails after Connect) M&S must not stay connected: Nulink would
        // keep sending the M&S login's purchases (~2 a minute).
        var title = scenario.ScenarioInfo.Title;
        if (title.StartsWith("Online 6", StringComparison.Ordinal))
        {
            s_disconnectRan = true;
        }

        if (title.StartsWith("Online 6", StringComparison.Ordinal) ||
            (title.StartsWith("Online 5", StringComparison.Ordinal) && scenario.TestError is not null))
        {
            DisconnectMsIfConnected(title);
        }

        try
        {
            GoHome();
        }
        catch (Exception)
        {
            // the next scenario finds its way from wherever the app is
        }
    }

    private static bool s_connectRan;
    private static bool s_disconnectRan;

    [AfterScenario("online_connect", Order = 8900)]
    public void NoteConnectRan() => s_connectRan = true;

    /// <summary>Disconnects M&amp;S in the app when the stage DB shows it connected (cleanup; never fails the scenario).</summary>
    private void DisconnectMsIfConnected(string why)
    {
        try
        {
            _data ??= OnlineData.Load();
            var c = MsSettled(120);
            if (c?.Status != "Connected")
            {
                return;
            }

            Console.WriteLine($"Cleanup after \"{why}\": Marks & Spencer is Connected, disconnecting it in the app");
            _current = OpenOnline();
            DisconnectMsInApp();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"WARNING: Marks & Spencer could not be disconnected by the cleanup: {ex.Message}");
        }
    }

    [AfterFeature]
    public static void EndSession()
    {
        // A run with Online 5 but not Online 6 (e.g. the @smoke filter) still leaves M&S disconnected.
        if (s_connectRan && !s_disconnectRan && TestHost.Driver is not null)
        {
            new OnlineSteps(new SoftChecks()).DisconnectMsIfConnected("Online tests without Online 6");
        }

        try
        {
            // While M&S is connected Nulink keeps sending purchases to the account (~2 a minute): report it.
            var data = OnlineData.Load();
            var c = NulinkTool.State(data.Account.Email).Of(OnlineData.MandSStore);
            if (c?.Status is "Connected" or "ConnectionInProgress")
            {
                Console.WriteLine($"WARNING: Marks & Spencer of {data.Account.Email} is still {c.Status} after the Online tests");
            }

            if (TestHost.Driver is not null)
            {
                P.R.EndSession();
            }
        }
        catch (Exception)
        {
            // no session
        }
    }
}
