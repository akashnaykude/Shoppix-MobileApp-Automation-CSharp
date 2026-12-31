using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Receipts;

/// <summary>
/// Receipts steps (History tab and Receipt tab), one partial file per area. This file: accounts, navigation between the
/// screens, the shared steps and the cleanup. Screens are read with one page source each (<see cref="ReceiptsSnapshot"/>).
/// Checks are recorded (<see cref="SoftChecks"/>) and reported after the scenario.
/// </summary>
[Binding]
[Scope(Tag = "receipts")]
public sealed partial class ReceiptsSteps
{
    private const string Accounts = "history|upload|empty";

    // The account whose first History visit after its login was checked for "Sending receipts".
    private static string? _introCheckedFor;

    private readonly SoftChecks _checks;

    private (string Email, string Password) _account;
    private string? _homeBalance;
    private ReceiptsSnapshot? _current;
    private string? _forwardAddress;
    private bool _permissionTaken;

    public ReceiptsSteps(SoftChecks checks) => _checks = checks;

    private static ReceiptsPage R => PageFactory.Receipts();

    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    private static string Evidence(string name) => R.SaveEvidence("rc_" + name);

    private void Check(bool passed, Func<string> failure) => _checks.Check(passed, failure);

    private ReceiptsSnapshot Current => _current ??= R.Read();

    private ReceiptsSnapshot Wait(string what, double timeout, params ReceiptScreen[] screens)
    {
        var s = R.WaitForAny(timeout, screens);
        Require(s is not null, () => $"{what} was not shown (evidence {Evidence(what.Replace(' ', '_'))})");
        _current = s;
        return s!;
    }

    // ---------- Accounts and navigation ----------

    [Given($"^user is logged in with the ({Accounts}) account and on (History|Receipt|Home|Online)$")]
    public void GivenOn(string account, string screen)
    {
        var kind = account switch
        {
            "history" => ReceiptsAccountKind.History,
            "upload" => ReceiptsAccountKind.Upload,
            _ => ReceiptsAccountKind.Empty,
        };
        _account = ReceiptsAccounts.Load(kind);
        GoHome();
        // Already this account and on Home (the usual case between scenarios): no account check needed (on iOS it costs
        // ~5 s of source-mode switches).
        if (AccountFlows.LoggedInEmail != _account.Email || R.Read().Screen != ReceiptScreen.Home)
        {
            AccountFlows.EnsureLoggedInAs(_account.Email, _account.Password);
        }
        var home = R.WaitFor(s => s.Screen == ReceiptScreen.Home && R.HomeBalance(s) is not null, 10) ?? R.Read();
        _homeBalance = R.HomeBalance(home);
        _current = home;
        switch (screen)
        {
            case "History":
                OpenHistory();
                if (kind == ReceiptsAccountKind.Empty && !Current.Has(ReceiptsPage.EmptyTitle))
                {
                    // Right after an account switch History can still show the previous account's list: wait, reload.
                    _current = R.WaitFor(x => x.Has(ReceiptsPage.EmptyTitle), 6) ??
                               (Current.Screen == ReceiptScreen.History ? R.PullToRefresh(R.Read()) : R.Read());
                }

                if (kind == ReceiptsAccountKind.Empty && !Current.Has(ReceiptsPage.EmptyTitle))
                {
                    Console.WriteLine($"Empty account History shows: {string.Join("; ", Current.Rows.Take(3).Select(r => r.Key))} (evidence {Evidence("empty_has_rows")})");
                    RegisterEmptyAccount();
                    OpenHistory();
                }

                break;
            case "Receipt":
                OpenScanner();
                break;
            case "Online":
                R.TapTab("Online", home);
                OnlineMain();
                break;
        }
    }

    /// <summary>The Online screen; iOS shows "Send your email receipts" first after a login (closed with Back).</summary>
    private ReceiptsSnapshot OnlineMain()
    {
        var s = Wait("Online", 12, ReceiptScreen.Online, ReceiptScreen.OnlineIntro);
        if (s.Screen == ReceiptScreen.OnlineIntro)
        {
            R.Back(s);
            s = Wait("Online", 10, ReceiptScreen.Online);
        }

        return s;
    }

    /// <summary>
    /// The stored empty account got a receipt (19/12/2026: the Notifications empty account had one): a new account is
    /// registered (waiting list + SHOPTEST) and stored as the Receipts empty account.
    /// </summary>
    private void RegisterEmptyAccount()
    {
        Console.WriteLine($"The empty account {_account.Email} has receipts: registering a new empty account");
        GoHome();
        var account = AccountFlows.RegisterFreshAccount("rc_empty", "Receipts*Pass1",
            a => ReceiptsAccounts.SaveEmpty(a.Email, a.Password));
        _account = (account.Email, account.Password);
        var home = R.WaitFor(s => s.Screen == ReceiptScreen.Home && R.HomeBalance(s) is not null, 15) ?? R.Read();
        _homeBalance = R.HomeBalance(home);
        _current = home;
    }

    /// <summary>The History tab; the "Sending receipts" page the first visit after a login opens is closed.</summary>
    private ReceiptsSnapshot OpenHistory(bool resetIos = true)
    {
        // The scanner flow and the detail screens have no bottom tabs.
        var now = R.Read();
        if (now.Screen is not (ReceiptScreen.Home or ReceiptScreen.History or ReceiptScreen.Online))
        {
            GoHome();
            now = R.Read();
        }

        R.TapTab("History", now);
        var s = Wait("History", 15, ReceiptScreen.History, ReceiptScreen.SendingReceipts, ReceiptScreen.Details, ReceiptScreen.ChallengeReasons,
            ReceiptScreen.ImageFull, ReceiptScreen.DateFilterPopup);

        // iOS keeps each tab's screens: History can open on the receipt the previous scenario left open.
        for (var i = 0; i < 4 && s.Screen is ReceiptScreen.Details or ReceiptScreen.ChallengeReasons or ReceiptScreen.ImageFull; i++)
        {
            R.Back(s);
            s = Wait("History", 8, ReceiptScreen.History, ReceiptScreen.Details, ReceiptScreen.ChallengeReasons, ReceiptScreen.ImageFull);
        }

        if (s.Screen == ReceiptScreen.DateFilterPopup)
        {
            R.Back(s);
            s = Wait("History", 8, ReceiptScreen.History);
        }

        // The first visit after a login opens "Sending receipts", sometimes a moment after History (run rc_and_f2).
        if (s.Screen == ReceiptScreen.History && AccountFlows.LoggedInEmail != _introCheckedFor)
        {
            s = R.WaitFor(ReceiptScreen.SendingReceipts, 4) ?? s;
        }

        _introCheckedFor = AccountFlows.LoggedInEmail;
        if (s.Screen == ReceiptScreen.SendingReceipts)
        {
            R.Back(s);
            s = Wait("History", 10, ReceiptScreen.History);
        }

        // Opening the tab resets the chips, the search and the date range (Android). iOS keeps them: they are reset here.
        _chips = new List<string> { "All" };
        if (resetIos && TestHost.Platform == MobilePlatform.Ios)
        {
            ResetIosFilters();
        }

        // The rows load after the screen.
        _current = R.WaitFor(x => x.Screen == ReceiptScreen.History && (x.Rows.Count > 0 || x.Has(ReceiptsPage.EmptyTitle)), 12) ?? s;
        if (resetIos)
        {
            _allRows = _current.Rows.Select(r => r.Key).ToList();
        }

        return _current;
    }

    /// <summary>iOS keeps the History search, date range and chips when another tab is opened: each is undone when set.</summary>
    private void ResetIosFilters()
    {
        var s = _current!;
        if (s.Screen != ReceiptScreen.History)
        {
            return;
        }

        var changed = false;
        if (s.Nodes.FirstOrDefault(n => n.Label == "Clear search") is { } clear)
        {
            R.Tap(clear);
            R.HideKeyboard();
            s = R.Read();
            changed = true;
        }

        if (R.SelectedRange(s) is not null && R.OpenDateFilter(s) is { } popup && R.PopupReset(popup) is { } reset)
        {
            R.Tap(reset);
            s = R.WaitFor(x => x.Screen == ReceiptScreen.History, 5) ?? R.Read();
            changed = true;
        }

        for (var i = 0; i < 3; i++)
        {
            var chip = R.SelectedChips(s).FirstOrDefault(c => c != "All");
            if (chip is null)
            {
                break;
            }

            R.TapChip(chip, s);
            s = R.Read();
            changed = true;
        }

        if (changed)
        {
            Console.WriteLine("iOS: History filters of the previous scenario undone");
            _current = R.WaitFor(x => x.Screen == ReceiptScreen.History && x.Rows.Count > 0, 8) ?? R.Read();
        }
    }

    /// <summary>The scanner from the Receipt tab: the permission is allowed and the camera tips page passed when they show.</summary>
    private ReceiptsSnapshot OpenScanner()
    {
        R.TapTab("Receipt", _current);
        return PassToScanner(Wait("The camera", 15, ReceiptScreen.Scanner, ReceiptScreen.CameraTips, ReceiptScreen.Permission));
    }

    private ReceiptsSnapshot PassToScanner(ReceiptsSnapshot s)
    {
        // The system dialog slides in: a tap on the first read's place can miss (Realme 7342ffa0, run sanity_v14_1229b),
        // so the button is read again once it stopped moving and tapped until the dialog is gone.
        for (var i = 0; i < 3 && s.Screen == ReceiptScreen.Permission; i++)
        {
            var settled = s;
            for (var j = 0; j < 8; j++)
            {
                Thread.Sleep(200);
                var next = R.Read();
                var (a, b) = (R.Control(ScanControl.PermissionAllow, settled), R.Control(ScanControl.PermissionAllow, next));
                settled = next;
                if (next.Screen != ReceiptScreen.Permission || (a is not null && b is not null && a.Y1 == b.Y1))
                {
                    break;
                }
            }

            if (settled.Screen == ReceiptScreen.Permission)
            {
                R.TapControl(ScanControl.PermissionAllow, settled);
            }

            s = R.WaitFor(x => x.Screen != ReceiptScreen.Permission, 3) ?? R.Read();
        }

        if (s.Screen is not (ReceiptScreen.Scanner or ReceiptScreen.CameraTips))
        {
            s = Wait("The camera", 10, ReceiptScreen.Scanner, ReceiptScreen.CameraTips);
        }

        if (s.Screen == ReceiptScreen.CameraTips)
        {
            s = StartSnapping(s);
        }

        return s;
    }

    /// <summary>"Start snapping" is at the bottom of the camera tips page.</summary>
    private ReceiptsSnapshot StartSnapping(ReceiptsSnapshot s)
    {
        for (var i = 0; i < 4 && s.Text("Start snapping") is null; i++)
        {
            R.SwipeUp();
            s = R.Read();
        }

        // Tapped once the page stopped scrolling.
        s = StableText("Start snapping", 4) ?? s;
        Require(R.TapText("Start snapping", s), () => $"The camera tips have no \"Start snapping\" (evidence {Evidence("no_start_snapping")})");
        var next = R.WaitForAny(10, ReceiptScreen.Scanner, ReceiptScreen.Permission);
        if (next is null && StableText("Start snapping", 1) is { } again)
        {
            R.TapText("Start snapping", again);
            next = R.WaitForAny(10, ReceiptScreen.Scanner, ReceiptScreen.Permission);
        }

        if (next?.Screen == ReceiptScreen.Permission)
        {
            // iOS asks for the camera on the first Start snapping of an install.
            R.TapControl(ScanControl.PermissionAllow, next);
        }

        return Wait("The scanner", 10, ReceiptScreen.Scanner);
    }

    /// <summary>Back to Home from any Receipts screen (dialogs and the scanner flow left).</summary>
    private static void GoHome()
    {
        for (var i = 0; i < 10; i++)
        {
            var s = R.Read();
            switch (s.Screen)
            {
                case ReceiptScreen.Home:
                    return;
                case ReceiptScreen.Thanks:
                    R.TapControl(ScanControl.ThanksDone, s);
                    break;
                case ReceiptScreen.RetakeDialog:
                    R.TapControl(ScanControl.DialogYes, s);
                    break;
                case ReceiptScreen.Permission:
                    R.TapControl(ScanControl.PermissionAllow, s);
                    break;
                case ReceiptScreen.History:
                case ReceiptScreen.Online:
                case ReceiptScreen.Details when TestHost.Platform == MobilePlatform.Ios:
                    R.TapTab("Home", s);
                    break;
                case ReceiptScreen.Unknown:
                    AccountFlows.ReturnToHome();
                    return;
                default:
                    R.Back(s);
                    break;
            }

            R.WaitFor(x => x.Screen != s.Screen, 4);
        }

        AccountFlows.ReturnToHome();
    }

    [When("^user goes back$")]
    public void WhenBack()
    {
        var before = Current;
        R.Back(before);
        _current = R.WaitFor(x => x.Screen != before.Screen, 6) ?? R.Read();
    }

    [When("^user opens the (History|Receipt) tab$")]
    public void WhenOpensTab(string tab)
    {
        if (tab == "History")
        {
            OpenHistory();
            return;
        }

        R.TapTab("Receipt", Current);
        _current = R.WaitForAny(15, ReceiptScreen.Scanner, ReceiptScreen.CameraTips, ReceiptScreen.Permission) ?? R.Read();
        // A device that never gave the camera permission (e.g. a new phone) asks for it first: allowed like a user would.
        if (_current.Screen is ReceiptScreen.Scanner or ReceiptScreen.CameraTips or ReceiptScreen.Permission && !_permissionTaken)
        {
            _current = PassToScanner(_current);
        }
    }

    [When("^user taps \"([^\"]*)\"$")]
    public void WhenTaps(string text)
    {
        var s = StableText(text, 5);
        if (s is null)
        {
            // Below the screen (e.g. "Get Tokens" on Sending receipts).
            R.SwipeUp();
            s = StableText(text, 3);
        }

        Require(s is not null, () => $"\"{text}\" is not shown (evidence {Evidence("no_" + text.Replace(' ', '_'))})");
        R.TapText(text, s!);
        var next = R.WaitFor(x => x.Screen != s!.Screen || x.Text(text) is null, 4);
        if (next is null && StableText(text, 1) is { } again)
        {
            // The tap went in while the screen was still moving: once more.
            Console.WriteLine($"\"{text}\" tapped again (the first tap did nothing)");
            R.TapText(text, again);
            next = R.WaitFor(x => x.Screen != s!.Screen || x.Text(text) is null, 8);
        }

        _current = next ?? R.Read();
    }

    /// <summary>A read where <paramref name="text"/> is shown at the same place as in the read before (no animation).</summary>
    private static ReceiptsSnapshot? StableText(string text, double timeout)
    {
        (int, int)? last = null;
        return R.WaitFor(x =>
        {
            var n = x.Text(text);
            var at = n is null ? ((int, int)?)null : (n.CenterX, n.CenterY);
            var stable = at is not null && at == last;
            last = at;
            return stable;
        }, timeout);
    }

    [Then("^History should be shown$")]
    public void ThenHistoryShown() => Wait("History", 10, ReceiptScreen.History);

    [Then("^Home should be shown$")]
    public void ThenHomeShown() => Wait("Home", 10, ReceiptScreen.Home);

    [Then("^the camera should open$")]
    public void ThenCameraOpens()
    {
        if (_noSnapAgain)
        {
            _noSnapAgain = false;
            return;
        }

        var s = Wait("The camera", 15, ReceiptScreen.Scanner, ReceiptScreen.CameraTips, ReceiptScreen.Permission);
        Check(s.Screen != ReceiptScreen.Unknown, () => $"The camera did not open (evidence {Evidence("no_camera")})");
    }

    [Then("^Online should show the account's forward address$")]
    public void ThenOnlineAddress()
    {
        var s = OnlineMain();
        var address = s.Texts.FirstOrDefault(t => ReceiptsPage.ForwardAddress.IsMatch(t));
        Check(address is not null, () => $"Online shows no forward address <word>-<word>@staging.shoppix.me (evidence {Evidence("no_address")})");
        Check(_forwardAddress is null || address == _forwardAddress,
            () => $"Online shows {address}, Thanks showed {_forwardAddress} (evidence {Evidence("address_differs")})");
        _forwardAddress ??= address;
    }

    // ---------- Cleanup ----------

    [BeforeScenario(Order = 100)]
    public void SkipOtherPlatform(ScenarioContext scenario)
    {
        var tags = scenario.ScenarioInfo.CombinedTags;
        var ios = TestHost.Platform == MobilePlatform.Ios;
        if (tags.Contains("android") != tags.Contains("ios") && tags.Contains("ios") != ios)
        {
            Assert.Ignore($"{(ios ? "Android" : "iOS")} only");
        }

        if (tags.Contains("local_only") && string.IsNullOrEmpty(Hooks.LocalUdid))
        {
            Assert.Ignore("Local device only (needs adb)");
        }

        R.StartSession();
    }

    [AfterFeature]
    public static void EndSession()
    {
        try
        {
            if (TestHost.Driver is not null)
            {
                R.EndSession();
            }
        }
        catch (Exception)
        {
            // no session
        }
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
        if (_permissionTaken)
        {
            _permissionTaken = false;
            try
            {
                ReceiptFiles.SetCameraPermission(true);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"WARNING: the camera permission could not be given back: {ex.Message}");
            }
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
}
