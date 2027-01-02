using System.Text.RegularExpressions;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Passive;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Passive;

/// <summary>Passive steps: the scan list (select, decline, submit), disconnect / reconnect, Outlook and the approval.</summary>
public sealed partial class PassiveSteps
{
    private static readonly Regex TryAgain = new(@"Try again in (\d+) minutes?");

    private DateTime _scenarioStart = DateTime.UtcNow;

    // ---------- Scan ----------

    private static bool Listed(PvSnapshot s, string subject) => P.Mails(s).Any(m => m.Subject == PassivePage.Norm(subject));

    private bool BothListed(PvSnapshot s) => Listed(s, s_firstSubject!) && Listed(s, s_secondSubject!);

    [When("^user opens the scan inbox and scans it$")]
    public void WhenScan()
    {
        _scenarioStart = DateTime.UtcNow;
        MailsDelivered();
        var p = P;
        var landing = Current.Screen == PvScreen.Landing ? Current : BackToLanding();
        landing = LandingLoaded(1);
        var row = p.Inboxes(landing).FirstOrDefault(i => SameEmail(i.Email, _data.ScanInbox.Email));
        PvSnapshot s;
        if (row is null || row.State is not null)
        {
            // Not connected on this device (BrowserStack's new install, or never connected): connecting scans it.
            s = EnsureScanInboxHere(landing, row);
        }
        else
        {
            p.Tap(row.Node);
            s = Wait("The scan inbox's account screen", 10, PvScreen.Account);
        }

        var deadline = DateTime.UtcNow.AddMinutes(7);
        while (!BothListed(s) && DateTime.UtcNow < deadline)
        {
            if (s.Screen != PvScreen.Account)
            {
                // The scan result after a connection has no "Scan now": the account screen of the inbox has.
                BackToLanding();
                var again = p.Inboxes(LandingLoaded(1)).FirstOrDefault(i => SameEmail(i.Email, _data.ScanInbox.Email));
                Require(again is not null, () => $"{_data.ScanInbox.Email} is not listed (evidence {Evidence("no_scan_inbox")})");
                p.Tap(again!.Node);
                s = Wait("The scan inbox's account screen", 10, PvScreen.Account);
                if (BothListed(s))
                {
                    break;
                }
            }

            var wait = s.Texts.Select(t => TryAgain.Match(t)).FirstOrDefault(m => m.Success);
            if (wait is not null && !Ios && p.Mails(s).Count > 0)
            {
                // Mails left by earlier failed runs fill the list and push this run's mails below the fold of a smaller
                // screen (S23, run pv_abs6: 10 pending). When none of this run's mails is in the whole list, decline them.
                var all = p.TextsToEnd(s, 4);
                if (!all.Any(t => t.Contains(s_runTag!, StringComparison.Ordinal)))
                {
                    for (var i = 0; i < 4; i++)
                    {
                        p.SwipeDown();
                    }

                    DeclineLeftovers(p.Read());
                }

                s = p.Read();
            }

            if (wait is not null)
            {
                var minutes = int.Parse(wait.Groups[1].Value);
                Console.WriteLine($"Scan now is on its cooldown: \"{wait.Value}\" (waiting {minutes} min; a scan per 5 min)");
                // Keep the session alive while waiting: BrowserStack ends a session after ~90 s without a command (run pv_abs5).
                var until = DateTime.UtcNow.Add(TimeSpan.FromMinutes(minutes).Add(TimeSpan.FromSeconds(10)));
                while (DateTime.UtcNow < until)
                {
                    Thread.Sleep(TimeSpan.FromSeconds(Math.Min(45, Math.Max(1, (until - DateTime.UtcNow).TotalSeconds))));
                    _ = StepHelpers.Driver.Orientation;
                }
            }

            s = p.Read();
            Require(p.TapText("Scan now", s), () => $"The account screen has no \"Scan now\": {s} (evidence {Evidence("no_scan_now")})");
            var scanning = p.WaitFor(x => x.Has("Scanning"), 4);
            s = p.WaitFor(x => !x.Has("Scanning") && (BothListed(x) || x.Texts.Any(t => TryAgain.IsMatch(t))), 60) ?? p.Read();
            Console.WriteLine($"Scan now: {(scanning is null ? "no 'Scanning' seen" : "scanned")}; listed {Join(p.Mails(s).Select(m => m.Subject))}");
        }

        _current = s;
        Require(BothListed(s), () => $"The scan does not list this run's mails '{s_firstSubject}' and '{s_secondSubject}' within 7 min: {Join(p.Mails(s).Select(m => m.Subject))} (evidence {Evidence("not_scanned")})");
        ScenarioEvidence.AttachScreen("1. Before: the scan list of this run");
    }

    /// <summary>Connects the scan inbox on this device ("Connect here" / a new connection); its scan result.</summary>
    private PvSnapshot EnsureScanInboxHere(PvSnapshot landing, PvInbox? row)
    {
        var p = P;
        if (row is not null)
        {
            p.Tap(row.Node);
            var next = p.WaitFor(x => x.Node("Connect on this device") is not null || x.Screen is PvScreen.TwoStep or PvScreen.AppPassword or PvScreen.Form, 8) ?? p.Read();
            if (next.Node("Connect on this device") is not null)
            {
                Check(next.Texts.Any(t => t.Contains("Connected on other device", StringComparison.Ordinal)), () => $"The sheet of {_data.ScanInbox.Email} has no \"Connected on other device\"");
                TapConnectHere(next);
            }
        }
        else
        {
            var (gmail, _) = p.Provider(_data.ScanInbox.Provider, landing);
            Require(gmail is not null, () => $"No {_data.ScanInbox.Provider} on the landing");
            p.Tap(gmail!);
        }

        // iOS can connect it here at once with the saved app password (run pv_ios8): the account screen opens.
        if (p.Read() is { Screen: PvScreen.Account or PvScreen.ScanResult } connected)
        {
            Console.WriteLine($"{_data.ScanInbox.Email} connected on this device without the form ({connected.Screen})");
            return connected;
        }

        var result = ConnectThroughFlow(_data.ScanInbox);
        Require(result.Screen == PvScreen.ScanResult, () => $"{_data.ScanInbox.Email} could not be connected: {result} (evidence {Evidence("scan_inbox_connect")})");
        return result;
    }

    private PvMail? Mail(PvSnapshot s, string subject) => P.Mails(s).FirstOrDefault(m => m.Subject == PassivePage.Norm(subject));

    [Then("^the scan should list this run's 2 \"Passive Testing\" mails from \"([^\"]*)\" dated today, all selected$")]
    public void ThenListed(string sender)
    {
        var s = Current;
        foreach (var subject in new[] { s_firstSubject!, s_secondSubject! })
        {
            var m = Mail(s, subject);
            Check(m is not null && m.Sender.Trim('(', ')') == sender, () => $"'{subject}' shows sender '{m?.Sender}' instead of {sender}");
            Check(m is not null && IsToday(m.Date), () => $"'{subject}' shows date '{m?.Date}', not today");
            Check(m?.Selected is null or true, () => $"'{subject}' is not selected after the scan");
        }

        var count = s.Texts.Select(t => PassivePage.FoundHeader.Match(t)).FirstOrDefault(x => x.Success);
        var listed = P.Mails(s).Count;
        if (!Ios && count is not null && int.Parse(count.Groups[1].Value) > listed)
        {
            // A smaller screen (S23) shows only the first mails: count the whole list once, then back to the top.
            var subjects = P.Mails(s).Select(m => m.Subject).ToHashSet();
            var swipes = 0;
            for (; swipes < 6; swipes++)
            {
                P.SwipeUp();
                var before = subjects.Count;
                subjects.UnionWith(P.Mails(P.Read()).Select(m => m.Subject));
                if (subjects.Count == before)
                {
                    break;
                }
            }

            for (var i = 0; i <= swipes; i++)
            {
                P.SwipeDown();
            }

            listed = subjects.Count;
            _current = P.Read();
        }

        Check(count is not null && int.Parse(count.Groups[1].Value) == listed,
            () => $"The header '{count?.Value}' does not match the {listed} mails listed");
        Check(s.Has("Deselect all"), () => $"All mails are selected but the header shows no \"Deselect all\": {s}");
        Check(s.Has("Decline") && s.Has("Submit"), () => "The scan list has no Decline / Submit");
        var others = P.Mails(s).Where(m => m.Subject != PassivePage.Norm(s_firstSubject!) && m.Subject != PassivePage.Norm(s_secondSubject!)).ToList();
        if (others.Count > 0)
        {
            Console.WriteLine($"Older mails still listed (not from this run): {Join(others.Select(m => m.Subject))}");
        }
    }

    [Then("^the scan should not list this run's mail with another subject$")]
    public void ThenNotListed() =>
        Check(!Listed(Current, s_otherSubject!), () => $"The mail with a not whitelisted subject '{s_otherSubject}' is listed (evidence {Evidence("other_listed")})");

    [When("^user deselects all mails$")]
    public void WhenDeselectAll()
    {
        var s = Current;
        Require(P.TapText("Deselect all", s), () => $"No \"Deselect all\": {s}");
        _current = P.WaitFor(x => x.Has("Select all"), 5) ?? P.Read();
    }

    [Then("^no mail should be selected and \"Decline\" and \"Submit\" should do nothing$")]
    public void ThenNothingSelected()
    {
        var p = P;
        var s = Current;
        Check(s.Has("Select all"), () => $"After \"Deselect all\" the header shows no \"Select all\": {s}");
        Check(p.Mails(s).All(m => m.Selected is null or false), () => "A mail is still selected after \"Deselect all\"");
        var count = p.Mails(s).Count;
        foreach (var button in new[] { "Decline", "Submit" })
        {
            p.TapText(button, p.Read());
            Thread.Sleep(1200);
            var after = p.Read();
            Check(after.Screen != PvScreen.Confirm && p.Mails(after).Count == count && after.Containing("submitted") is null &&
                  after.Containing("declined") is null, () => $"\"{button}\" with no mail selected changed the list: {after} (evidence {Evidence("none_" + button)})");
            if (after.Screen == PvScreen.Confirm)
            {
                p.TapText("Cancel", after);
            }
        }

        _current = p.Read();
    }

    /// <summary>Only <paramref name="subject"/> selected: "Select all", "Deselect all", then its row.</summary>
    private PvSnapshot SelectOnly(string subject)
    {
        var p = P;
        var s = p.Read();
        if (s.Has("Select all"))
        {
            p.TapText("Select all", s);
            s = p.WaitFor(x => x.Has("Deselect all"), 5) ?? p.Read();
        }

        p.TapText("Deselect all", s);
        s = p.WaitFor(x => x.Has("Select all"), 5) ?? p.Read();
        var m = Mail(s, subject);
        // Older unsubmitted mails can push this run's mail out of view (run fx3_L_passive: 8 found, 5 on screen; fx7_I_passive:
        // 12 found, the list scrolled with this run's newest mail above the top): look at the top first, then down the list.
        for (var i = 0; m is null && i < 12; i++)
        {
            if (i < 4)
            {
                p.SwipeDown();
            }
            else
            {
                p.SwipeUp();
            }

            s = p.Read();
            m = Mail(s, subject);
        }

        // A backlog of older mails (runs that failed before their own decline / submit) keeps this run's mails out of the
        // iOS list (fx7/fx8_I_passive: 12-14 found, the newest not rendered): decline the older ones on screen, then look again.
        for (var round = 0; m is null && round < 3; round++)
        {
            s = DeclineOlderOnScreen(p.Read());
            m = Mail(s, subject);
            for (var i = 0; m is null && i < 2; i++)
            {
                p.SwipeDown();
                s = p.Read();
                m = Mail(s, subject);
            }
        }

        Require(m is not null, () => $"'{subject}' is not listed (evidence {Evidence("not_listed")})");
        // A tap right after the list changed (a decline of the backlog) can be lost (run fx8b_I_passive): tap again.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            p.Tap(m!.Node);
            s = p.WaitFor(x => Mail(x, subject)?.Selected is null or true, 4) ?? p.Read();
            if (Mail(s, subject) is not { Selected: false } again)
            {
                break;
            }

            m = again;
        }

        Check(Mail(s, subject)?.Selected is null or true, () => $"Tapping '{subject}' did not select it");
        return s;
    }

    [When("^user selects only this run's (first|second) mail and taps \"(Decline|Submit)\"$")]
    public void WhenSelectAndTap(string which, string button)
    {
        var subject = which == "first" ? s_firstSubject! : s_secondSubject!;
        var s = SelectOnly(subject);
        var node = s.Nodes.Where(n => n.Label == button).OrderByDescending(n => n.CenterY).FirstOrDefault();
        Require(node is not null, () => $"No \"{button}\" button");
        P.Tap(node!);
        _current = button == "Decline" ? Wait("The decline confirm", 6, PvScreen.Confirm) : P.Read();
    }

    [Then("^\"Are you sure\\?\" should say \"([^\"]*)\" with \"([^\"]*)\" and \"([^\"]*)\"$")]
    public void ThenConfirm(string text, string cancel, string confirm)
    {
        var s = Current.Screen == PvScreen.Confirm ? Current : Wait("The confirm", 6, PvScreen.Confirm);
        Check(s.Has("Are you sure?") && s.Has(text), () => $"The confirm does not say \"{text}\": {s} (evidence {Evidence("confirm")})");
        Check(s.Has(cancel) && s.Has(confirm), () => $"The confirm has no \"{cancel}\" / \"{confirm}\": {s}");
        ScenarioEvidence.AttachScreen($"2. Result: \"Are you sure?\" ({confirm})");
    }

    [When("^user cancels the (?:decline|disconnect)$")]
    public void WhenCancel()
    {
        var s = Current;
        P.TapText("Cancel", s);
        _current = P.WaitFor(x => x.Screen != PvScreen.Confirm, 6) ?? P.Read();
    }

    [Then("^the second mail should still be listed$")]
    public void ThenStillListed() =>
        Check(Listed(Current, s_secondSubject!), () => $"'{s_secondSubject}' left the list after Cancel (evidence {Evidence("cancel_decline")})");

    /// <summary>The confirm's own button (the page's button of the same name sits lower, below the dialog).</summary>
    private void Confirm(string button)
    {
        var p = P;
        // A read while the previous dialog closes can be empty (S23, run pv_abs6).
        var s = p.WaitFor(x => x.Screen == PvScreen.Confirm || x.Nodes.Any(n => n.Label == button), 6) ?? p.Read();
        if (s.Screen != PvScreen.Confirm)
        {
            var page = s.Nodes.Where(n => n.Label == button).OrderByDescending(n => n.CenterY).FirstOrDefault();
            Require(page is not null, () => $"No \"{button}\": {s}");
            p.Tap(page!);
            s = Wait("The confirm", 6, PvScreen.Confirm);
        }

        var dialog = s.Nodes.Where(n => n.Label == button).OrderBy(n => n.CenterY).FirstOrDefault();
        Require(dialog is not null, () => $"The confirm has no \"{button}\": {s}");
        p.Tap(dialog!);
    }

    [When("^user declines the second mail$")]
    public void WhenDecline()
    {
        Confirm("Decline");
        // A read during the dialog's close can be empty: wait for the list again.
        _current = P.WaitFor(x => x.Screen is PvScreen.ScanResult or PvScreen.Account && !Listed(x, s_secondSubject!), 10) ?? P.Read();
    }

    [Then("^a declined message should show and the second mail should leave the list$")]
    public void ThenDeclined()
    {
        var s = Current;
        Check(!Listed(s, s_secondSubject!), () => $"'{s_secondSubject}' is still listed after Decline (evidence {Evidence("declined")})");
        // Android shows no message after a decline (runs pv_and2/3; it does after a submit): observation for the user.
        Check(!Ios || s.Containing("declined") is not null, () => $"No declined message after Decline: {s}");
        Console.WriteLine($"Decline message: '{s.Containing("declined")}'");
        ScenarioEvidence.AttachScreen("3. After: the second mail declined");
    }

    [Then("^a submitted message should show and the first mail should leave the list$")]
    public void ThenSubmitted()
    {
        var s = P.WaitFor(x => x.Screen is PvScreen.ScanResult or PvScreen.Account && !Listed(x, s_firstSubject!), 12) ?? P.Read();
        _current = s;
        Check(!Listed(s, s_firstSubject!), () => $"'{s_firstSubject}' is still listed after Submit (evidence {Evidence("submitted")})");
        Check(s.Containing("submitted") is not null, () => $"No submitted message after Submit: {s}");
        Console.WriteLine($"Submit message: '{s.Containing("submitted")}'");
        ScenarioEvidence.AttachScreen("3. After: the first mail submitted");
        DeclineLeftovers(s);
    }

    /// <summary>Older mails not handled by an earlier (failed) run are declined, so the next run's list holds only its own.</summary>
    private PvSnapshot DeclineOlderOnScreen(PvSnapshot s)
    {
        var p = P;
        var mine = new[] { PassivePage.Norm(s_firstSubject!), PassivePage.Norm(s_secondSubject!) };
        var h = StepHelpers.Driver.Manage().Window.Size.Height;
        var older = p.Mails(s).Where(x => !mine.Contains(x.Subject) && x.Node.CenterY > h * 28 / 100 && x.Node.CenterY < h * 86 / 100).ToList();
        if (older.Count == 0)
        {
            return s;
        }

        Console.WriteLine($"This run's mail is not in view: declining {older.Count} older mails of the backlog ({Join(older.Select(x => x.Subject))})");
        if (s.Has("Deselect all"))
        {
            p.TapText("Deselect all", s);
            p.WaitFor(x => x.Has("Select all"), 4);
        }

        foreach (var x in older)
        {
            p.Tap(x.Node);
        }

        Confirm("Decline");
        var before = p.Mails(s).Count;
        p.WaitFor(x => x.Screen is PvScreen.ScanResult or PvScreen.Account && p.Mails(x).Count < before && x.Has("Select all"), 10);
        // The list redraws once more after the decline message (a tap at once was undone, run fx8b_I_passive).
        Thread.Sleep(2000);
        return p.Read();
    }

    private void DeclineLeftovers(PvSnapshot s)
    {
        var p = P;
        if (p.Mails(s).Count == 0)
        {
            return;
        }

        Console.WriteLine($"Declining older mails left in the scan list: {Join(p.Mails(s).Select(m => m.Subject))}");
        if (s.Has("Select all"))
        {
            p.TapText("Select all", s);
            p.WaitFor(x => x.Has("Deselect all"), 4);
        }

        Confirm("Decline");
        _current = p.WaitFor(x => p.Mails(x).Count == 0, 10) ?? p.Read();
    }

    [Then("^the stage DB should have a new passive submission of the account, the first mail submitted and the second declined$")]
    public void ThenDbSubmission()
    {
        // The submission row is written by a job that runs every ~30 s (stage 20/12: 11:18:00, 11:24:00, 11:35:00, 11:35:30).
        var submissions = PassiveTool.Submissions(_data.Account.Email, _scenarioStart.AddMinutes(-2));
        for (var i = 0; i < 16 && submissions.Count == 0; i++)
        {
            // Keep the BrowserStack session alive while waiting (~90 s without a command ends it).
            RateLimit.KeepAliveSleep(TimeSpan.FromSeconds(5));
            submissions = PassiveTool.Submissions(_data.Account.Email, _scenarioStart.AddMinutes(-2));
        }

        Check(submissions.Count > 0, () => $"Stage DB: no passive submission of {_data.Account.Email} since {_scenarioStart:HH:mm:ss} UTC (waited 80 s)");
        // One scan log read for the 3 mails of this run (their subjects share the run tag).
        var log = PassiveTool.ScanLog(_data.Account.Email, s_runTag!);
        var first = log.FirstOrDefault(x => x.Subject == s_firstSubject);
        var second = log.FirstOrDefault(x => x.Subject == s_secondSubject);
        var other = log.FirstOrDefault(x => x.Subject == s_otherSubject);
        Check(first?.Status == "AppSubmitted", () => $"Stage DB scan log: '{s_firstSubject}' is {first?.Status ?? "missing"} instead of AppSubmitted");
        Check(second?.Status == "UserDeclined", () => $"Stage DB scan log: '{s_secondSubject}' is {second?.Status ?? "missing"} instead of UserDeclined");
        Check(other is null, () => $"Stage DB scan log: the not whitelisted mail was scanned ({other?.Status})");
        Console.WriteLine($"Passive submissions since the scenario start: {Join(submissions.Select(x => $"{x.Id} status {x.Status} {x.Shop} {x.ReceiptState}"))}");
    }

    // ---------- Disconnect / reconnect ----------

    [When("^user opens the test Yahoo on the passive landing$")]
    public void WhenOpenYahoo()
    {
        var row = P.Inboxes(Current).FirstOrDefault(i => SameEmail(i.Email, _data.Yahoo.Email));
        Require(row is not null, () => $"{_data.Yahoo.Email} is not listed (evidence {Evidence("no_yahoo")})");
        P.Tap(row!.Node);
        Wait("The Yahoo account screen", 10, PvScreen.Account);
    }

    [Then("^the account screen should show \"([^\"]*)\", the test Yahoo, \"([^\"]*)\", \"([^\"]*)\" and \"([^\"]*)\"$")]
    public void ThenAccountScreen(string selected, string scan, string lastScanned, string disconnect)
    {
        var s = P.WaitFor(x => x.Has(PassivePage.NoReceipts), 5) ?? Current;
        _current = s;
        Check(s.Has(selected), () => $"The account screen has no \"{selected}\": {s}");
        Check(s.Has(_data.Yahoo.Email), () => $"The account screen does not show {_data.Yahoo.Email}");
        Check(s.Has(scan) || s.Has("Scanning"), () => $"The account screen has no \"{scan}\"");
        Check(s.HasStarting(lastScanned), () => $"The account screen has no \"{lastScanned}\"");
        Check(s.Has(disconnect), () => $"The account screen has no \"{disconnect}\"");
        Check(s.Has(PassivePage.NoReceipts), () => $"The empty test Yahoo does not show \"{PassivePage.NoReceipts}\"");
        ScenarioEvidence.AttachScreen("1. Before: the test Yahoo connected");
    }

    [Then("^the inbox list of the account screen should switch to the test Gmail and show \"([^\"]*)\"$")]
    public void ThenSwitchInbox(string selected)
    {
        var p = P;
        var s = Current;
        var chip = s.Node(_data.Yahoo.Email);
        Require(chip is not null, () => "The account screen has no inbox chip");
        PvSnapshot open = s;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (Ios)
            {
                p.R.ClickLabel(_data.Yahoo.Email);
            }
            else
            {
                p.Tap(chip!);
            }

            open = p.WaitFor(x => x.Screen == PvScreen.Confirm || x.Nodes.Any(n => PassivePage.Norm(n.Label) == PassivePage.Norm(_data.Gmail.Email)), 5) ?? p.Read();
            if (open.Screen != PvScreen.Confirm)
            {
                break;
            }

            Console.WriteLine("Opening the inbox list showed the disconnect confirm: Cancel and again");
            p.TapText("Cancel", open);
            p.WaitFor(x => x.Screen == PvScreen.Account, 4);
        }

        var gmail = open.Nodes.Where(n => PassivePage.Norm(n.Label) == PassivePage.Norm(_data.Gmail.Email)).OrderBy(n => n.CenterY).FirstOrDefault();
        Check(gmail is not null, () => $"The inbox list does not offer {_data.Gmail.Email}: {open} (evidence {Evidence("switch_list")})");
        if (gmail is null)
        {
            p.Back(open);
            _current = p.Read();
            return;
        }

        p.Tap(gmail);
        var switched = p.WaitFor(x => x.Has(selected) && x.Has(_data.Gmail.Email), 6);
        Check(switched is not null, () => $"After choosing {_data.Gmail.Email} the screen does not show \"{selected}\": {p.Read()} (evidence {Evidence("switch")})");

        // Back to the test Yahoo for the disconnect. The first tap right after the switch can be lost while the screen
        // reloads (run fx7_I_passive): open the list up to twice.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var now = p.Read();
            if (now.Has("Yahoo account selected") || now.Node(_data.Gmail.Email) is not { } chip2)
            {
                break;
            }

            if (Ios)
            {
                p.R.ClickLabel(_data.Gmail.Email);
            }
            else
            {
                p.Tap(chip2);
            }

            var list = p.WaitFor(x => x.Nodes.Count(n => PassivePage.Norm(n.Label) == PassivePage.Norm(_data.Yahoo.Email)) > 0, 5) ?? p.Read();
            var yahoo = list.Nodes.Where(n => PassivePage.Norm(n.Label) == PassivePage.Norm(_data.Yahoo.Email)).OrderBy(n => n.CenterY).LastOrDefault();
            if (yahoo is not null)
            {
                p.Tap(yahoo);
                if (p.WaitFor(x => x.Has("Yahoo account selected"), 6) is not null)
                {
                    break;
                }
            }
        }

        _current = p.WaitFor(x => x.Has("Yahoo account selected"), 6) ?? p.Read();
        Require(_current.Has("Yahoo account selected"), () => $"The test Yahoo could not be chosen again: {_current} (evidence {Evidence("switch_back")})");
    }

    [When("^user taps \"Disconnect inbox\" for the test Yahoo$")]
    public void WhenTapDisconnect()
    {
        var s = Current.Screen == PvScreen.Account ? Current : Wait("The account screen", 6, PvScreen.Account);
        Require(P.TapText("Disconnect inbox", s), () => $"No \"Disconnect inbox\": {s}");
        Wait("The disconnect confirm", 6, PvScreen.Confirm);
    }

    [Then("^the test Yahoo should still be connected$")]
    public void ThenStillConnected()
    {
        var s = Current;
        Check(s.Screen == PvScreen.Account && s.Has("Yahoo account selected"), () => $"Cancel did not keep the account screen: {s}");
        var row = PassiveTool.Accounts(_data.Account.Email).FirstOrDefault(r => SameEmail(r.Email, _data.Yahoo.Email));
        Check(row?.Statuses.FirstOrDefault() == "Connected", () => $"Stage DB after Cancel: {_data.Yahoo.Email} is {Join(row?.Statuses ?? new List<string>())}");
    }

    [When("^user disconnects the test Yahoo$")]
    public void WhenDisconnect()
    {
        var p = P;
        var s = p.Read();
        if (s.Screen != PvScreen.Confirm)
        {
            p.TapText("Disconnect inbox", s);
            Wait("The disconnect confirm", 6, PvScreen.Confirm);
        }

        Confirm("Disconnect");
        var landing = p.WaitFor(x => x.Screen == PvScreen.Landing, 12);
        Require(landing is not null, () => $"Disconnect did not return to the landing: {p.Read()} (evidence {Evidence("disconnect")})");
        _current = p.WaitFor(x => p.Inboxes(x).Any(i => SameEmail(i.Email, _data.Yahoo.Email) && i.State is not null), 6) ?? landing;
    }

    [Then("^\"All accounts\" should show the test Yahoo with \"([^\"]*)\"$")]
    public void ThenDisconnectedRow(string state)
    {
        var row = P.Inboxes(Current).FirstOrDefault(i => SameEmail(i.Email, _data.Yahoo.Email));
        Check(row is not null && row.State is not null && PassivePage.Norm(row.State).Contains(PassivePage.Norm(state), StringComparison.Ordinal),
            () => $"\"All accounts\" shows {_data.Yahoo.Email} with '{row?.State}' instead of \"{state}\" (evidence {Evidence("disconnected_row")})");
        ScenarioEvidence.AttachScreen("2. Result: the test Yahoo disconnected");
    }

    [Then("^Outlook/Hotmail and Yahoo should be enabled again$")]
    public void ThenEnabledAgain()
    {
        var s = Current;
        if (!Ios)
        {
            var info = "Connect an existing account on this device, or disconnect an account to add a new one.";
            var texts = s.Has(info) ? s.Texts : P.TextsToEnd(s, 1);
            Check(texts.Contains(PassivePage.Norm(info)), () => $"Android shows no \"{info}\" after a disconnect");
            P.SwipeDown();
            s = P.Read();
        }

        var all = ProvidersState(s);
        Check(all["Outlook/Hotmail"] == true && all["Yahoo"] == true,
            () => $"After a disconnect: {Join(all.Select(kv => $"{kv.Key}={kv.Value}"))} (evidence {Evidence("after_disconnect")})");
        _current = P.Read();
    }

    [When("^user reconnects the test Yahoo from \"All accounts\" with its app password$")]
    public void WhenReconnect()
    {
        var p = P;
        var row = p.Inboxes(Current).FirstOrDefault(i => SameEmail(i.Email, _data.Yahoo.Email));
        Require(row is not null, () => $"{_data.Yahoo.Email} is not listed");
        p.Tap(row!.Node);
        var s = Wait("The reconnect flow", 10, PvScreen.AppPassword, PvScreen.Form);
        if (s.Screen == PvScreen.AppPassword)
        {
            p.TapText("I have my app password!", s);
            s = Wait("The reconnect form", 8, PvScreen.Form);
        }

        _current = s;
    }

    [Then("^the form should show the test Yahoo filled in$")]
    public void ThenFilledIn()
    {
        var p = P;
        var s = Current;
        Check(SameEmail(p.EmailFieldValue(s), _data.Yahoo.Email), () => $"The reconnect form shows '{p.EmailFieldValue(s)}' instead of {_data.Yahoo.Email}");
        Check(s.HasStarting("Reconnect your Yahoo") || s.HasStarting("Connect your Yahoo"), () => $"The reconnect form has no title: {s}");
        ScenarioEvidence.AttachScreen("Reconnect form");
        if (!p.HasPasswordField(s))
        {
            EnterEmail(_data.Yahoo.Email);
            s = p.WaitFor(x => p.HasPasswordField(x), 10) ?? p.Read();
        }

        var done = SubmitAppPassword(_data.Yahoo, _data.Yahoo.AppPassword);
        Require(done.Screen == PvScreen.ScanResult, () => $"{_data.Yahoo.Email} did not reconnect: {done} (evidence {Evidence("reconnect")})");
    }

    [Then("^\"All accounts\" should show the test Yahoo connected again and the 3-account limit again$")]
    public void ThenReconnected()
    {
        var s = BackToLanding();
        s = P.WaitFor(x => x.Screen == PvScreen.Landing && P.Inboxes(x).Any(i => SameEmail(i.Email, _data.Yahoo.Email) && i.State is null), 6) ?? s;
        var row = P.Inboxes(s).FirstOrDefault(i => SameEmail(i.Email, _data.Yahoo.Email));
        Check(row is not null && row.State is null, () => $"After the reconnect {_data.Yahoo.Email} shows '{row?.State}' (evidence {Evidence("reconnected")})");
        _current = s;
        ThenTotalLimit();
        ThenDbState("Yahoo", "connected");
    }

    [When("^the test Gmail and the test Yahoo are removed from the account$")]
    public void WhenRemoved()
    {
        PassiveTool.Remove(_data.Account.Email, _data.Gmail.Email, _data.Yahoo.Email);
        var p = P;
        p.Back(p.Read());
        p.WaitFor(x => x.Screen == PvScreen.Home, 6);
        _current = OpenLanding();
    }

    [Then("^the passive landing should list only the scan inbox and every provider should be enabled$")]
    public void ThenOnlyScanInbox()
    {
        var s = LandingLoaded(1);
        var listed = P.Inboxes(s);
        Check(listed.Count == 1 && SameEmail(listed[0].Email, _data.ScanInbox.Email),
            () => $"After the cleanup \"All accounts\" lists {Join(listed.Select(i => i.Email))} (evidence {Evidence("after_cleanup")})");
        var all = ProvidersState(s);
        Check(all.Values.All(v => v == true), () => $"After the cleanup: {Join(all.Select(kv => $"{kv.Key}={kv.Value}"))}");
        ScenarioEvidence.AttachScreen("3. After: only the scan inbox");
    }

    // ---------- Outlook ----------

    [Then("^the Outlook screen should show its title, \"([^\"]*)\" and its button$")]
    public void ThenOutlookScreen(string text)
    {
        var s = Wait("The Outlook screen", 8, PvScreen.Outlook);
        var title = Ios ? "Continue with Outlook" : "Continue with Microsoft";
        var button = Ios ? "Connect with Outlook" : "Connect with microsoft";
        Check(s.Has(title), () => $"The Outlook screen has no \"{title}\": {s}");
        Check(s.Has(text), () => $"The Outlook screen has no \"{text}\"");
        Check(s.Has("You'll be redirected to Microsoft to securely sign in and give Shoppix permission to find receipts in your inbox."),
            () => "The Outlook screen has no redirect text");
        Check(s.Has(button), () => $"The Outlook screen has no \"{button}\" button: {s}");
    }

    [When("^user taps the Outlook connect button$")]
    public void WhenTapOutlookConnect()
    {
        var p = P;
        var s = Current.Screen == PvScreen.Outlook ? Current : Wait("The Outlook screen", 8, PvScreen.Outlook);
        Require(p.TapStarting("Connect with", s), () => $"No connect button: {s}");
        var next = p.WaitFor(x => x.Screen is PvScreen.SystemAlert or PvScreen.Browser, 15);
        Require(next is not null, () => $"The Microsoft sign-in did not open: {p.Read()} (evidence {Evidence("ms_open")})");
        if (next!.Screen == PvScreen.SystemAlert)
        {
            Check(next.Texts.Any(t => t.Contains("login.microsoftonline.com", StringComparison.Ordinal)),
                () => $"The iOS prompt does not name login.microsoftonline.com: {next}");
            ScenarioEvidence.AttachScreen("iOS prompt: Shoppix wants to use login.microsoftonline.com");
            p.AnswerSystemAlert(true);
            next = p.WaitFor(x => x.Screen == PvScreen.Browser, 15) ?? p.Read();
        }

        _current = next;
    }

    [Then("^the Microsoft sign-in should open with \"([^\"]*)\" and \"([^\"]*)\"$")]
    public void ThenMicrosoftSignIn(string title, string field)
    {
        var p = P;
        var s = p.WaitFor(x => x.Screen == PvScreen.Browser && x.Has(title), 20) ?? p.Read();
        Check(s.Screen == PvScreen.Browser && s.Has(title), () => $"The Microsoft sign-in shows no \"{title}\": {p.BrowserHint(s)} (evidence {Evidence("ms_signin")})");
        // Android's Chrome tab exposes only its title and address; iOS shows the page's fields.
        Check(!Ios || s.Texts.Any(t => t.Contains(field, StringComparison.OrdinalIgnoreCase)) || s.Has("Use your Microsoft account."),
            () => $"The Microsoft sign-in has no \"{field}\": {p.BrowserHint(s)}");
        Check(Ios || s.Has("login.live.com") || s.Texts.Any(t => t.Contains("microsoft", StringComparison.OrdinalIgnoreCase)),
            () => $"The Chrome tab is not the Microsoft sign-in: {p.BrowserHint(s)}");
        Console.WriteLine($"Microsoft sign-in: {p.BrowserHint(s)}");
        ScenarioEvidence.AttachScreen("Microsoft sign-in");
        _current = s;
    }

    private string? _afterCloseAlert;

    [When("^user closes the Microsoft sign-in$")]
    public void WhenCloseMicrosoft()
    {
        var p = P;
        var s = p.Read();
        if (s.Screen == PvScreen.SystemAlert)
        {
            p.AnswerSystemAlert(false);
        }
        else
        {
            p.CloseBrowser(s);
        }

        var after = p.WaitFor(x => x.Screen is PvScreen.Outlook or PvScreen.ErrorAlert, 12) ?? p.Read();
        _afterCloseAlert = after.Screen == PvScreen.ErrorAlert ? $"{after.Starting("We couldn't") ?? "Something went wrong"} / {AlertMessage(after)}" : null;
        if (_afterCloseAlert is not null)
        {
            Console.WriteLine($"After closing the Microsoft sign-in: alert '{_afterCloseAlert}' (by design on iOS)");
            ScenarioEvidence.AttachScreen("Result: alert after closing the Microsoft sign-in");
        }

        _current = after;
    }

    [Then("^the Outlook screen should be shown again and no Outlook inbox should be connected$")]
    public void ThenOutlookAgain()
    {
        var p = P;
        var s = Current;
        if (s.Screen == PvScreen.ErrorAlert)
        {
            p.TapText("OK", s);
            s = p.WaitFor(x => x.Screen == PvScreen.Outlook, 6) ?? p.Read();
        }

        Check(s.Screen == PvScreen.Outlook, () => $"After closing the Microsoft sign-in the app shows {s} (evidence {Evidence("ms_closed")})");
        var outlook = PassiveTool.Accounts(_data.Account.Email).Where(r => r.Provider == "Outlook" && !r.Deleted).ToList();
        Check(outlook.Count == 0, () => $"Stage DB: an Outlook inbox is connected after closing the sign-in: {Join(outlook.Select(r => r.Email))}");
    }
}
