using System.Globalization;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Passive;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Passive;

/// <summary>
/// Passive (inbox connection) steps. Every screen is read once (<see cref="PvSnapshot"/>); checks are recorded
/// (<see cref="SoftChecks"/>) and reported after the scenario. The scan inbox stays connected; the test Gmail and Yahoo
/// are connected by the scenarios and removed from the account with the stage DB (the user's cleanup query).
/// </summary>
[Binding]
[Scope(Tag = "passive")]
public sealed partial class PassiveSteps
{
    // The mails of this run (sent once per test process, while the first scenario walks the app).
    private static string? s_runTag;
    private static string? s_firstSubject;
    private static string? s_secondSubject;
    private static string? s_otherSubject;
    private static Task? s_mailTask;
    private static bool s_bannerNeededRelaunch;

    [Then("^the passive banner should have shown without an app relaunch$")]
    public void ThenBannerWithoutRelaunch() =>
        Check(!s_bannerNeededRelaunch, () => "Home showed the passive banner only after the app was opened again after the login (known defect PV-02)");

    private readonly SoftChecks _checks;
    private PassiveData _data = null!;
    private PvSnapshot? _current;

    public PassiveSteps(SoftChecks checks) => _checks = checks;

    private static PassivePage P => PageFactory.Passive();

    private static bool Ios => TestHost.Platform == MobilePlatform.Ios;

    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    private void Check(bool passed, Func<string> failure) => _checks.Check(passed, failure);

    private static string Evidence(string name) => P.Evidence(name);

    private PvSnapshot Current => _current ??= P.Read();

    private PvSnapshot Wait(string what, double timeout, params PvScreen[] screens)
    {
        var s = P.WaitForAny(timeout, screens);
        Require(s is not null, () => $"{what} was not shown (shown: {P.Read()}; evidence {Evidence(what.Replace(' ', '_'))})");
        _current = s;
        return s!;
    }

    private static DateTime IndiaNow => TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"));

    // ---------- Test mails ----------

    /// <summary>Sends this run's mails to the scan inbox in the background (2 whitelisted Amazon PDFs, 1 with another subject).</summary>
    private void EnsureMailsSent()
    {
        if (s_mailTask is not null)
        {
            return;
        }

        var inbox = _data.ScanInbox.Email;
        s_runTag = $"{IndiaNow:dd MMM yyyy HHmmss} {(Ios ? "ios" : "and")}";
        s_firstSubject = $"Passive Testing amazon {s_runTag} A1";
        s_secondSubject = $"Passive Testing amazon {s_runTag} A2";
        s_otherSubject = $"Amazon order receipt {s_runTag} not whitelisted";
        var (first, second, other) = (s_firstSubject, s_secondSubject, s_otherSubject);
        s_mailTask = Task.Run(() =>
        {
            var files = new[] { PassiveTool.MakeReceipt("amazon"), PassiveTool.MakeReceipt("amazon"), PassiveTool.MakeReceipt("amazon") };
            PassiveTool.SendMail(inbox, files[0], first);
            PassiveTool.SendMail(inbox, files[1], second);
            PassiveTool.SendMail(inbox, files[2], other);
            Console.WriteLine($"Passive mails sent to {inbox}: '{first}', '{second}', '{other}'");
        });
    }

    /// <summary>Waits for the mails of this run to be in the scan inbox (IMAP).</summary>
    private void MailsDelivered()
    {
        EnsureMailsSent();
        try
        {
            // Pings Appium while waiting: BrowserStack ends a session after ~90 s without a command.
            var sent = Task.WhenAny(s_mailTask!, Task.Delay(TimeSpan.FromMinutes(6)));
            Require(RateLimit.KeepAliveWhile(sent) == s_mailTask, () => "The passive test mails were not sent within 6 min");
            s_mailTask!.GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is not NUnit.Framework.AssertionException)
        {
            Assert.Fail($"The passive test mails could not be sent: {(ex as AggregateException)?.InnerException?.Message ?? ex.Message}");
        }

        foreach (var subject in new[] { s_firstSubject!, s_secondSubject!, s_otherSubject! })
        {
            Require(RateLimit.KeepAliveWhile(Task.Run(() => PassiveTool.WaitForMail(_data.ScanInbox.Email, subject, 120))) > 0,
                () => $"'{subject}' did not arrive in {_data.ScanInbox.Email} within 2 min");
        }
    }

    [Given("^the passive test mails of this run are sent to the scan inbox$")]
    public void GivenMailsSent()
    {
        _data = PassiveData.Load();
        EnsureMailsSent();
    }

    // ---------- Navigation ----------

    /// <summary>Home from any screen of the passive flow (alerts, web pages, the Microsoft sign-in).</summary>
    private static PvSnapshot GoHome()
    {
        var p = P;
        for (var i = 0; i < 10; i++)
        {
            var s = p.Read();
            switch (s.Screen)
            {
                case PvScreen.Home:
                    return s;
                case PvScreen.SystemAlert:
                    p.AnswerSystemAlert(false);
                    break;
                case PvScreen.ErrorAlert:
                    p.TapText("OK", s);
                    break;
                case PvScreen.Confirm:
                    p.TapText("Cancel", s);
                    break;
                case PvScreen.Browser:
                    p.CloseBrowser(s);
                    break;
                case PvScreen.Unknown:
                    if (!AccountFlows.ReturnToHome())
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

    private void LoginPassiveAccount()
    {
        _data = PassiveData.Load();
        EnsureMailsSent();
        var s = GoHome();
        if (!string.Equals(AccountFlows.LoggedInEmail, _data.Account.Email, StringComparison.OrdinalIgnoreCase) || s.Screen != PvScreen.Home)
        {
            AccountFlows.EnsureLoggedInAs(_data.Account.Email, _data.Account.Password);
        }

        _current = P.WaitForAny(15, PvScreen.Home) ?? P.Read();
    }

    [Given("^user is logged in with the passive account and on Home$")]
    public void GivenOnHome() => LoginPassiveAccount();

    // ---------- Sanity (Features/Sanity/Sanity.feature) ----------

    /// <summary>The passive account on Home, without the test mails of the regression (the sanity does not scan).</summary>
    internal void LoginWithoutMails()
    {
        _data = PassiveData.Load();
        var s = GoHome();
        if (!string.Equals(AccountFlows.LoggedInEmail, _data.Account.Email, StringComparison.OrdinalIgnoreCase) || s.Screen != PvScreen.Home)
        {
            AccountFlows.EnsureLoggedInAs(_data.Account.Email, _data.Account.Password);
        }

        _current = P.WaitForAny(15, PvScreen.Home) ?? P.Read();
    }

    /// <summary>The landing lists the account's scan inbox (connected here, or on another device on BrowserStack).</summary>
    internal void CheckScanInboxListed()
    {
        var inboxes = P.Inboxes(LandingLoaded(1));
        Check(inboxes.Any(i => SameEmail(i.Email, _data.ScanInbox.Email)),
            () => $"The landing does not list the scan inbox {_data.ScanInbox.Email} (listed: {Join(inboxes.Select(i => $"{i.Email} {i.State}"))}; evidence {Evidence("no_scan_inbox")})");
    }

    /// <summary>Home from any screen of the passive flow.</summary>
    internal static void BackToHome() => GoHome();

    /// <summary>The landing page from Home (the banner loads a moment after Home).</summary>
    private PvSnapshot OpenLanding()
    {
        var p = P;
        var home = p.WaitFor(x => x.Screen == PvScreen.Home && p.Banner(x) is not null, 8);
        if (home is null)
        {
            p.SwipeUp();
            home = p.WaitFor(x => x.Screen == PvScreen.Home && p.Banner(x) is not null, 4);
        }

        if (home is null && !Ios)
        {
            // User (02/01/2027): a missing banner after the first login is checked with a Home pull-to-refresh (1-2 times)
            // and the account's Statsig gate before it counts as PV-02.
            ScenarioEvidence.AttachScreen("1. Before: Home without the passive banner after the first login");
            var c = C;
            for (var i = 1; i <= 2 && home is null; i++)
            {
                p.SwipeDown();
                c.PullDown();
                home = p.WaitFor(x => x.Screen == PvScreen.Home && p.Banner(x) is not null, 6);
                Console.WriteLine($"Passive banner after Home pull-to-refresh {i}: {(home is null ? "missing" : "shown")}");
            }

            if (home is not null)
            {
                ScenarioEvidence.AttachScreen("2. After: the passive banner shows after a Home pull-to-refresh");
            }
        }

        if (home is null && !Ios)
        {
            s_bannerNeededRelaunch = true;
            Console.WriteLine($"Statsig for {_data.Account.Email}: {StatsigTool.Check(_data.Account.Email).Replace(Environment.NewLine, " ")}");
            // Android shows no banner after the first login on a new install (every BrowserStack session) until the
            // app is opened again, also after a pull-to-refresh (known defect PV-02 when the gate is TRUE).
            var evidence = Evidence("no_banner_first_login");
            StepHelpers.SoftRelaunchApp();
            home = p.WaitFor(x => x.Screen == PvScreen.Home && p.Banner(x) is not null, 15);
            Console.WriteLine($"Passive banner missing after the first login ({evidence}); after an app relaunch: {(home is null ? "still missing" : "shown")}");
            if (home is not null)
            {
                ScenarioEvidence.AttachScreen("2. After: the passive banner shows after the app is opened again");
            }
        }

        Require(home is not null, () =>
            $"Home shows no passive banner for {_data.Account.Email} (also not after an app relaunch; evidence {Evidence("no_banner")})");
        // Home still moves for a moment after a relaunch: a tap at the first read's place opened Tokens history
        // (run fx7_L_passive). Tap once the banner stays in place between two reads.
        home = StableBanner(home!);
        p.Tap(p.Banner(home)!);
        if (p.WaitForAny(6, PvScreen.Landing) is null)
        {
            var now = p.Read();
            if (now.Screen != PvScreen.Home)
            {
                Console.WriteLine($"The banner tap opened another screen ({now.Screen}): back to Home and again");
                GoHome();
            }

            // Home can still be reloading when the banner is tapped (run pv_ios5): tap it again.
            var again = p.WaitFor(x => x.Screen == PvScreen.Home && p.Banner(x) is not null, 6);
            if (again is not null)
            {
                p.Tap(p.Banner(StableBanner(again))!);
            }
        }

        return LandingLoaded();
    }

    private PvSnapshot StableBanner(PvSnapshot home)
    {
        var p = P;
        for (var i = 0; i < 4; i++)
        {
            var next = p.Read();
            if (next.Screen != PvScreen.Home || p.Banner(next) is not { } b)
            {
                return home;
            }

            var same = p.Banner(home) is { } a && a.CenterY == b.CenterY;
            home = next;
            if (same)
            {
                break;
            }
        }

        return home;
    }

    /// <summary>The landing page once its list of inboxes has loaded (it shows a moment after the title).</summary>
    private PvSnapshot LandingLoaded(int expectedInboxes = 0)
    {
        var p = P;
        var s = Wait("The passive landing", 15, PvScreen.Landing);
        // A read while the scan result closes can list an inbox twice (S23, run pv_abs3): wait for a list without duplicates.
        var stable = p.WaitFor(x => x.Screen == PvScreen.Landing && p.Inboxes(x) is { } list && list.Count >= Math.Max(expectedInboxes, 1) &&
            list.Select(i => i.Email.ToLowerInvariant()).Distinct().Count() == list.Count, expectedInboxes > 0 ? 8 : 3);
        _current = stable ?? s;

        // The landing keeps its scroll position after a provider below the fold was tapped (S23, run pv_abs2): back to the top.
        if (!Ios && !_current.Has("All accounts") && p.Inboxes(_current).Count > 0)
        {
            p.SwipeDown();
            _current = p.WaitFor(x => x.Screen == PvScreen.Landing && x.Has("All accounts"), 3) ?? p.Read();
        }

        // The provider rows render after the inbox list (iOS runs pv_ios3/4 read the landing without them).
        if (Ios && P.Provider("Gmail", _current).Row is null && P.Provider("Yahoo", _current).Row is null)
        {
            _current = p.WaitFor(x => x.Screen == PvScreen.Landing && (p.Provider("Gmail", x).Row is not null || p.Provider("Yahoo", x).Row is not null), 10) ?? _current;
        }

        return _current;
    }

    [When("^user taps the passive banner$")]
    public void WhenTapBanner() => OpenLanding();

    [Given("^user is logged in with the passive account and on the passive landing$")]
    public void GivenOnLanding()
    {
        LoginPassiveAccount();
        OpenLanding();
    }

    /// <summary>Back until the landing page shows (from the flow screens, web pages, alerts).</summary>
    private PvSnapshot BackToLanding()
    {
        var p = P;
        for (var i = 0; i < 8; i++)
        {
            var s = p.Read();
            if (s.Screen == PvScreen.Landing)
            {
                return LandingLoaded();
            }

            switch (s.Screen)
            {
                case PvScreen.SystemAlert:
                    p.AnswerSystemAlert(false);
                    break;
                case PvScreen.ErrorAlert:
                    p.TapText("OK", s);
                    break;
                case PvScreen.Confirm:
                    p.TapText("Cancel", s);
                    break;
                case PvScreen.Browser:
                    p.CloseBrowser(s);
                    break;
                case PvScreen.Home:
                    return OpenLanding();
                default:
                    p.Back(s);
                    break;
            }

            p.WaitFor(x => x.Screen != s.Screen, 5);
        }

        return Wait("The passive landing", 5, PvScreen.Landing);
    }

    [When("^user goes back on the passive flow$")]
    public void WhenBack()
    {
        var before = Current;
        P.Back(before);
        _current = P.WaitFor(x => x.Screen != before.Screen, 8) ?? P.Read();
    }

    [When("^user goes back to the passive landing$")]
    public void WhenBackToLanding() => _current = BackToLanding();

    [Then("^the passive landing should be shown$")]
    public void ThenLandingShown() => Wait("The passive landing", 10, PvScreen.Landing);

    // ---------- Landing ----------

    [Then("^the passive landing should show \"([^\"]*)\", its text, Gmail, Outlook/Hotmail and Yahoo$")]
    public void ThenLandingParts(string title)
    {
        var s = Current;
        Check(s.Has(title), () => $"The landing has no \"{title}\" (evidence {Evidence("landing")})");
        Check(s.Has("Connect your email to automatically find receipts you can submit for rewards."),
            () => $"The landing has no text under its title: {s}");
        var providers = ProvidersState(s);
        // Inboxes connected on another device (every BrowserStack session) count for the limits too (run pv_abs2).
        var inboxes = P.Inboxes(s).Count(i => i.State is null || i.State.Contains("other device", StringComparison.OrdinalIgnoreCase));
        foreach (var provider in new[] { "Gmail", "Outlook/Hotmail", "Yahoo" })
        {
            Check(providers[provider] is not null, () => $"The landing has no {provider} (evidence {Evidence("landing_" + provider.Replace('/', '_'))})");
            Check(providers[provider] != false || inboxes >= 2, () => $"{provider} is disabled with {inboxes} connected inbox(es)");
        }

        Check(P.Read().Node("Info") is not null, () => "The landing has no Info button");
        ScenarioEvidence.AttachScreen("1. Passive landing");
        _current = P.Read();
    }

    [Then("^the passive landing should end with \"([^\"]*)\" and the account's forward address$")]
    public void ThenForwardLink(string prefix)
    {
        var p = P;
        var s = Current;
        var texts = s.HasStarting(prefix) ? s.Texts : p.TextsToEnd(s, 2);
        var link = texts.FirstOrDefault(t => t.StartsWith(PassivePage.Norm(prefix), StringComparison.Ordinal));
        Check(link is not null, () => $"The landing has no \"{prefix}\" link (evidence {Evidence("forward_link")})");
        var address = link is null ? null : PassivePage.ForwardAddress.Match(link) is { Success: true } m ? m.Value
            : texts.FirstOrDefault(t => PassivePage.ForwardAddress.IsMatch(t));
        Check(address is not null, () => $"\"{link}\" shows no forward address (word-word@staging.shoppix.me)");
        Console.WriteLine($"Forward link: {link} ({address})");
        if (!Ios)
        {
            p.SwipeDown();
        }

        _current = p.Read();
    }

    [When("^user taps Info on the passive landing$")]
    public void WhenTapInfo()
    {
        var s = Current;
        var info = s.Node("Info");
        Require(info is not null, () => $"The landing has no Info button (evidence {Evidence("no_info")})");
        P.Tap(info!);
        Wait("The passive tutorial", 10, PvScreen.Info);
    }

    [Then("^the tutorial should show \"([^\"]*)\", \"([^\"]*)\" and its steps:$")]
    public void ThenTutorial(string title, string headline, Table table)
    {
        var s = Current;
        var texts = Ios ? s.Texts : P.TextsToEnd(s, 3);
        Check(texts.Contains(PassivePage.Norm(title)), () => $"The tutorial has no \"{title}\"");
        Check(texts.Contains(PassivePage.Norm(headline)), () => $"The tutorial has no \"{headline}\"");
        Check(texts.Any(t => t.StartsWith("Connect your inbox and let Shoppix automatically find", StringComparison.Ordinal)),
            () => "The tutorial has no intro text");
        foreach (var step in table.Rows.Select(r => PassivePage.Norm(r["Step"])))
        {
            Check(texts.Contains(step), () => $"The tutorial has no \"{step}\" (texts: {string.Join(" | ", texts)}; evidence {Evidence("tutorial")})");
        }

        ScenarioEvidence.AttachScreen("2. Link your email account");
        if (!Ios)
        {
            P.SwipeDown();
        }

        _current = P.Read();
    }

    // ---------- Inbox state ----------

    /// <summary>Removes the test inboxes not wanted now from the account (stage DB) and opens the landing page.</summary>
    private PvSnapshot PrepareInboxes(bool gmail, bool yahoo)
    {
        LoginPassiveAccount();
        var rows = PassiveTool.Accounts(_data.Account.Email);
        bool Has(PassiveInbox inbox) => rows.Any(r => r.Email.Equals(inbox.Email, StringComparison.OrdinalIgnoreCase));
        var remove = new List<string>();
        if (!yahoo && Has(_data.Yahoo))
        {
            remove.Add(_data.Yahoo.Email);
        }

        if (!gmail && Has(_data.Gmail))
        {
            remove.Add(_data.Gmail.Email);
        }

        if (remove.Count > 0)
        {
            PassiveTool.Remove(_data.Account.Email, remove.ToArray());
        }

        var s = OpenLanding();
        if (gmail)
        {
            s = EnsureConnectedHere(_data.Gmail, s);
        }

        if (yahoo)
        {
            s = EnsureConnectedHere(_data.Yahoo, s);
        }

        return s;
    }

    /// <summary>Taps "Connect on this device" on the sheet once it stopped sliding up, until the connect flow opens (a tap
    /// during the slide-up does nothing and a read in between can miss the sheet: BrowserStack S23, run pv_abs3).</summary>
    private static void TapConnectHere(PvSnapshot s)
    {
        const string text = "Connect on this device";
        var p = P;
        for (var i = 0; i < 4; i++)
        {
            var node = s.Node(text);
            if (node is null)
            {
                return;
            }

            var settled = p.Read();
            var now = settled.Node(text);
            if (now is null || now.Y1 != node.Y1)
            {
                s = settled;
                continue;
            }

            if (!Ios)
            {
                // A coordinate tap on the sheet's button did nothing in the runs pv_abs2-4 (S23); the element click works.
                try
                {
                    StepHelpers.Driver.FindElement(OpenQA.Selenium.By.XPath(
                        "//*[@clickable='true'][.//android.widget.TextView[@text='Connect on this device']]")).Click();
                }
                catch (OpenQA.Selenium.WebDriverException)
                {
                    p.Tap(now);
                }
            }
            else
            {
                p.Tap(now);
            }

            Console.WriteLine($"\"{text}\" tapped (try {i + 1})");
            if (p.WaitFor(x => x.Screen is PvScreen.TwoStep or PvScreen.AppPassword or PvScreen.Form or PvScreen.Account or PvScreen.ScanResult, 6) is not null)
            {
                return;
            }

            s = p.Read();
        }
    }

    /// <summary>The inbox is connected on this device: connected through the form (or "Connect here") when it is not.</summary>
    private PvSnapshot EnsureConnectedHere(PassiveInbox inbox, PvSnapshot landing)
    {
        var row = P.Inboxes(landing).FirstOrDefault(i => i.Email.Equals(inbox.Email, StringComparison.OrdinalIgnoreCase));
        if (row is not null && row.State is null)
        {
            return landing;
        }

        if (row is not null)
        {
            // Disconnected or connected on another device: the row starts the flow with the address filled in.
            P.Tap(row.Node);
            var next = P.WaitFor(x => x.Node("Connect on this device") is not null || x.Screen is PvScreen.TwoStep or PvScreen.AppPassword or PvScreen.Form, 8) ?? P.Read();
            TapConnectHere(next);
        }
        else
        {
            var (provider, enabled) = P.Provider(inbox.Provider, landing);
            for (var i = 0; provider is null && i < 2 && !Ios; i++)
            {
                P.SwipeUp();
                (provider, enabled) = P.Provider(inbox.Provider, P.Read());
            }

            Require(provider is not null && enabled, () => $"{inbox.Provider} cannot be tapped to connect {inbox.Email} (evidence {Evidence("provider_off")})");
            P.Tap(provider!);
        }

        ConnectThroughFlow(inbox);
        return BackToLanding();
    }

    /// <summary>From the provider's first screen to a connected inbox (the scan result after "Connecting" / "Scanning").</summary>
    private PvSnapshot ConnectThroughFlow(PassiveInbox inbox)
    {
        var p = P;
        var s = Wait("The connect flow", 10, PvScreen.TwoStep, PvScreen.AppPassword, PvScreen.Form);
        if (s.Screen == PvScreen.TwoStep)
        {
            p.TapText("Already enabled!", s);
            s = Wait("The app password screen", 8, PvScreen.AppPassword);
        }

        if (s.Screen == PvScreen.AppPassword)
        {
            p.TapText("I have my app password!", s);
            s = Wait("The connect form", 8, PvScreen.Form);
        }

        if (!p.HasPasswordField(s))
        {
            EnterEmail(inbox.Email);
            s = p.WaitFor(x => p.HasPasswordField(x) || x.Screen == PvScreen.ErrorAlert, 15) ?? p.Read();
            Require(p.HasPasswordField(s), () => $"{inbox.Email} did not get to the app password field: {s} (evidence {Evidence("no_password_field")})");
        }

        return SubmitAppPassword(inbox, inbox.AppPassword);
    }

    private void EnterEmail(string email)
    {
        var p = P;
        Require(p.TypeField(0, email), () => $"The email field could not be set to {email} (evidence {Evidence("email_field")})");
        p.HideKeyboard();
        var s = p.Read();
        if (s.Node("Connect inbox") is { } connect)
        {
            p.Tap(connect);
        }
    }

    private PvSnapshot SubmitAppPassword(PassiveInbox inbox, string password)
    {
        var p = P;
        Require(p.TypeField(1, password), () => $"The app password field could not be set (evidence {Evidence("password_field")})");
        p.HideKeyboard();
        var s = p.Read();
        p.TapText("Connect inbox", s);
        var done = p.WaitFor(x => x.Screen is PvScreen.ScanResult or PvScreen.ErrorAlert || (x.Screen == PvScreen.Form && x.Containing("app password") is { } m &&
                                                                                               m.StartsWith("Please", StringComparison.Ordinal)), 90);
        Require(done is not null, () => $"Connecting {inbox.Email} did not finish within 90 s: {p.Read()} (evidence {Evidence("connect_slow")})");
        _current = done;
        return done!;
    }

    [Given("^user is logged in with the passive account and on the passive landing with only the scan inbox$")]
    public void GivenOnlyScanInbox() => _current = PrepareInboxes(gmail: false, yahoo: false);

    [Given("^user is logged in with the passive account and on the passive landing with the scan inbox and the test Gmail$")]
    public void GivenScanAndGmail() => _current = PrepareInboxes(gmail: true, yahoo: false);

    [Given("^user is logged in with the passive account and on the passive landing with the scan inbox, the test Gmail and the test Yahoo$")]
    public void GivenAllThree() => _current = PrepareInboxes(gmail: true, yahoo: true);

    // ---------- Shared taps ----------

    [When("^user taps \"([^\"]*)\" on the passive landing$")]
    public void WhenTapProvider(string provider)
    {
        var s = Current.Screen == PvScreen.Landing ? Current : LandingLoaded();
        var (row, _) = P.Provider(provider, s);
        // A smaller screen (BrowserStack S23) with several inboxes shows the last providers below the fold.
        for (var i = 0; row is null && i < 2 && !Ios; i++)
        {
            P.SwipeUp();
            s = P.Read();
            (row, _) = P.Provider(provider, s);
        }

        Require(row is not null, () => $"The landing has no {provider} (evidence {Evidence("no_provider")})");
        P.Tap(row!);
        var next = P.WaitFor(x => x.Screen != PvScreen.Landing, 5);
        if (next is null && !Ios && P.Provider(provider, P.Read()) is ({ } again, true))
        {
            // The landing was still scrolling (after a swipe or a back) when it was tapped (S23, run pv_abs3).
            P.Tap(again);
            next = P.WaitFor(x => x.Screen != PvScreen.Landing, 8);
        }

        _current = next ?? P.Read();
    }

    [When("^user taps \"(Already enabled!|I have my app password!)\"$")]
    public void WhenTapFlowButton(string button)
    {
        var before = Current;
        Require(P.TapText(button, before), () => $"\"{button}\" is not shown: {before} (evidence {Evidence("no_button")})");
        var next = P.WaitFor(x => x.Screen != before.Screen, 5);
        if (next is null && P.Read() is { } again && again.Screen == before.Screen && P.TapText(button, again))
        {
            // The screen was still settling after a web page closed (BrowserStack S23, run pv_abs2).
            next = P.WaitFor(x => x.Screen != before.Screen, 8);
        }

        _current = next ?? P.Read();
    }

    /// <summary>Taps <paramref name="button"/>; the in-app page it opens must show <paramref name="expect"/> (title or
    /// content); back returns to the screen it was opened from.</summary>
    private void CheckPageLink(string button, string what, params string[] expect)
    {
        var p = P;
        var origin = Current;
        if (!p.TapText(button, origin))
        {
            _checks.Fail($"\"{button}\" is not shown on {origin.Screen} (evidence {Evidence("no_link")})");
            return;
        }

        var page = p.WaitFor(x => x.Screen is PvScreen.WebPage or PvScreen.Browser, 6);
        if (page is null && p.Read() is { } again && again.Screen == origin.Screen && p.TapText(button, again))
        {
            // The screen was still settling after the previous page closed (BrowserStack S23, run pv_abs2).
            page = p.WaitFor(x => x.Screen is PvScreen.WebPage or PvScreen.Browser, 10);
        }

        if (page is null)
        {
            _checks.Fail($"\"{button}\" opened no page: {p.Read()} (evidence {Evidence("link_" + what)})");
            return;
        }

        // The web content loads a moment later (iOS can read it, Android only shows the screen title).
        var content = p.WaitFor(x => expect.Any(e => x.Texts.Any(t => t.Contains(e, StringComparison.OrdinalIgnoreCase))), 12) ?? p.Read();
        var title = p.WebTitle(content) ?? "";
        Check(expect.Any(e => content.Texts.Any(t => t.Contains(e, StringComparison.OrdinalIgnoreCase))),
            () => $"\"{button}\" opened \"{title}\" without {string.Join(" / ", expect)} (evidence {Evidence("link_" + what)})");
        Check(page.Screen == PvScreen.WebPage, () => $"\"{button}\" left the app ({page.Screen})");
        Console.WriteLine($"\"{button}\" -> {page.Screen} \"{title}\"");
        ScenarioEvidence.AttachScreen($"{button} -> {title}");
        p.Back(content);
        // A read while the page closes can show the origin's button under the page title (S23, run pv_abs3).
        var back = p.WaitFor(x => x.Screen == origin.Screen && x.Has(button) && p.WebTitle(x) != title, 8);
        Check(back is not null, () => $"Back from \"{button}\" did not return to {origin.Screen}: {p.Read()} (evidence {Evidence("link_back")})");
        _current = back ?? p.Read();
    }

    [Then("^\"View Google step-by-step guide\" should open Google's 2-Step Verification help inside the app and back should return$")]
    public void ThenTwoStepGuide() =>
        CheckPageLink("View Google step-by-step guide", "2sv_guide", "2-Step Verification", "View step-by-step guide");

    [Then("^\"Set up 2-step verification\" should open the Google sign in inside the app and back should return$")]
    public void ThenSetUpTwoStep() =>
        CheckPageLink("Set up 2-step verification", "2sv_setup", "Sign in", "Turn on 2-Step verification");

    [Then("^\"View Google step-by-step guide\" should open Google's app passwords help inside the app and back should return$")]
    public void ThenAppPasswordGuide() =>
        CheckPageLink("View Google step-by-step guide", "ap_guide", "app password", "View step-by-step guide");

    [Then("^\"Generate Gmail app password\" should open the Google sign in inside the app and back should return$")]
    public void ThenGenerateGmail() => CheckPageLink("Generate Gmail app password", "ap_generate", "Sign in", "Create an app password");

    [Then("^\"View Yahoo step-by-step guide\" should open Yahoo's help inside the app and back should return$")]
    public void ThenYahooGuide() => CheckPageLink("View Yahoo step-by-step guide", "y_guide", "Yahoo", "View step-by-step guide");

    [Then("^\"Generate Yahoo app password\" should open the Yahoo sign in inside the app and back should return$")]
    // BrowserStack Android shows the page title "Create an app password" (run pv_abs4); the local device "Sign in to Yahoo".
    public void ThenGenerateYahoo() => CheckPageLink("Generate Yahoo app password", "y_generate", "Sign in", "Yahoo", "Create an app password");

    // ---------- Helpers ----------

    private static string Join(IEnumerable<string> items) => string.Join(", ", items);

    private static bool SameEmail(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    private static bool IsToday(string date)
    {
        var today = IndiaNow.Date;
        var utc = DateTime.UtcNow.Date;
        foreach (var format in new[] { "dd/MM/yy", "d/M/yy", "MM/dd/yy", "M/d/yy", "dd/MM/yyyy" })
        {
            if (DateTime.TryParseExact(date, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && (d == today || d == utc))
            {
                return true;
            }
        }

        return false;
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
    public void Cleanup()
    {
        try
        {
            GoHome();
        }
        catch (Exception)
        {
            // the next scenario finds its way from wherever the app is
        }
    }

    [AfterFeature]
    public static void EndSession()
    {
        try
        {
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
