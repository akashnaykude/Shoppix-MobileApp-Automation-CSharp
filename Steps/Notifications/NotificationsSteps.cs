using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenQA.Selenium.Appium.Android;
using Reqnroll;
using Shoppix.MobileApp.Automation.ManageShoppix;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Pages.Notifications;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Notifications;

/// <summary>
/// Notifications steps: the Home bell count and the list (one page source per read, <see cref="NotificationsSnapshot"/>).
/// Notifications are sent through Manage Shoppix by app user id; their headings carry the scenario's start time so each
/// scenario finds its own. Checks are recorded (<see cref="SoftChecks"/>) and reported after the scenario.
/// </summary>
[Binding]
[Scope(Tag = "notifications")]
public sealed class NotificationsSteps
{
    private readonly SoftChecks _checks;
    private string _run = DateTime.Now.ToString("ddHHmmss");

    private (string Email, string Password) _account;
    private string? _appUserId;

    // What the scenario compares against later.
    private int _bellBefore;
    private int? _bellSeen;
    private readonly List<(string Heading, string Message)> _sent = new();
    private readonly List<(string Link, string Opens, string Back)> _links = new();
    private NotificationsSnapshot? _list;

    public NotificationsSteps(SoftChecks checks) => _checks = checks;

    // A known-defect scenario checks its defect strictly; the normal scenarios log a known defect and go on.
    private bool _knownDefectScenario;

    [BeforeScenario]
    public void ReadScenarioTags(ScenarioContext scenario) =>
        _knownDefectScenario = scenario.ScenarioInfo.CombinedTags.Contains("known_defects");

    private static NotificationsPage N => PageFactory.Notifications();

    private static bool Ios => TestHost.Platform == MobilePlatform.Ios;

    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    private static string Evidence(string name) => N.SaveEvidence("nt_" + name);

    // ---------- Navigation ----------

    /// <summary>Home is the only screen with the bell.</summary>
    private static bool IsHome(NotificationsSnapshot s) => s.BellCount is not null;

    private static NotificationsSnapshot WaitHome(double timeout = 10) =>
        N.WaitFor(IsHome, timeout) ?? N.Read();

    /// <summary>Back to Home from the list, a tab, or a screen a notification opened (one read per step).</summary>
    private static NotificationsSnapshot GoHome(bool require = true, NotificationsSnapshot? current = null)
    {
        for (var i = 0; i < 6; i++)
        {
            var s = current ?? N.Read();
            current = null;
            if (IsHome(s))
            {
                return s;
            }

            if (s.IsList)
            {
                N.BackFromList();
            }
            else if (s.SelectedTab is not null || TabBarShown(s))
            {
                try
                {
                    N.TapTab("Home");
                }
                catch (OpenQA.Selenium.WebDriverException)
                {
                    N.BackFromScreen(s.Source);
                }
            }
            else if (CameraAlert(s))
            {
                AcceptCameraAlert(s);
            }
            else if (s.Has("Cancel") && !s.Has("Back"))
            {
                N.TapText("Cancel", s);
            }
            else if (LoggedOut(s))
            {
                AccountFlows.NoteLoggedOut();
                break;
            }
            else
            {
                N.BackFromScreen(s.Source);
            }

            if (N.WaitFor(x => IsHome(x) || x.Source != s.Source, 4) is { } next && IsHome(next))
            {
                return next;
            }
        }

        Require(AccountFlows.ReturnToHome() || !require, () => $"Home could not be reached (evidence {Evidence("no_home")})");
        return N.Read();
    }

    private static bool TabBarShown(NotificationsSnapshot s) =>
        new[] { "Home", "History", "Receipt", "Online", "Surveys" }.Count(s.Has) >= 4;

    /// <summary>The camera permission (iOS system alert; Android permission dialog, run nt_abs2).</summary>
    private static void AcceptCameraAlert(NotificationsSnapshot s)
    {
        if (Ios)
        {
            StepHelpers.AcceptSystemAlertsIfPresent(1);
            return;
        }

        _ = new[] { "While using the app", "Only this time", "Allow" }.Any(b => N.TapText(b, s));
    }

    private static bool CameraAlert(NotificationsSnapshot s) => s.Texts.Any(t =>
        t.Contains("Would Like to Access the Camera", StringComparison.OrdinalIgnoreCase) ||
        t.Contains("to take pictures and record", StringComparison.OrdinalIgnoreCase));

    private static bool LoggedOut(NotificationsSnapshot s) =>
        s.Has("Welcome back!") || s.Has("Let's get started") || s.Has("Login as existing user");

    /// <summary>Opens the list from wherever the app is.</summary>
    private NotificationsSnapshot OpenList()
    {
        var s = N.Read();
        if (s.IsList)
        {
            _list = s;
            return s;
        }

        if (!IsHome(s))
        {
            GoHome();
        }

        var list = N.Open();
        Require(list is not null, () => $"Notifications did not open from the bell (evidence {Evidence("no_list")})");
        _list = list;
        return list!;
    }

    /// <summary>A table cell: "iOS value / Android value" when the platforms differ, else the value of both.</summary>
    private static string Pick(string cell)
    {
        var parts = cell.Split(" / ", 2, StringSplitOptions.TrimEntries);
        return parts.Length == 2 ? parts[Ios ? 0 : 1] : cell.Trim();
    }

    /// <summary>
    /// Another tab, then Home again: Home reads the bell count when it shows. Right after a login the first tab tap is
    /// ignored now and then (run nt_ios2, twice): it is tapped again.
    /// </summary>
    private static NotificationsSnapshot SwitchTabAndBack(string tab = "Surveys")
    {
        GoHome();
        StepHelpers.AcceptSystemAlertsIfPresent(1);
        NotificationsSnapshot? other = null;
        for (var attempt = 0; attempt < 3 && other is null; attempt++)
        {
            N.TapTab(tab);
            other = N.WaitFor(s => !IsHome(s), 4);
        }

        Require(other is not null, () => $"The {tab} tab did not open (evidence {Evidence("no_tab")})");
        HistoryVisited |= tab == "History";
        // A new account's first Surveys visit shows the surveys intro without the tab bar (runs nt_ios7, nt_and2): back.
        if (TabBarShown(other!))
        {
            N.TapTab("Home");
            return WaitHome();
        }

        return GoHome();
    }

    /// <summary>
    /// History was opened in this app session: back from a FAQ notification then goes to History (known defect), so the
    /// links scenario relaunches the app first.
    /// </summary>
    private static bool HistoryVisited { get; set; }

    // ---------- Accounts and sending ----------

    /// <summary>
    /// The notifications account, or the empty account (no notification is ever sent to it); each is registered and saved
    /// on the first run of a target.
    /// </summary>
    private void UseNotificationsAccount(bool empty = false)
    {
        if (!NotificationsAccount.Exists(empty))
        {
            GoHome(require: false);

            // A Gmail alias: an @test.com address got "Oops | We apologize but an error occured" on the waiting list +
            // SHOPTEST registration (Android 14.0.0, runs nt_abs1, rw_and_reg2).
            AccountFlows.RegisterFreshAccount(empty ? "nte" : "nt", "Notif*Pass1",
                a => NotificationsAccount.Save(new NotificationsAccount.Entry(a.Email, a.Password, null), empty));
        }

        var entry = NotificationsAccount.Load(empty);
        _account = (entry.Email, entry.Password);
        _appUserId = entry.AppUserId;
    }

    private void LoginAndGoHome()
    {
        if (!string.Equals(AccountFlows.LoggedInEmail, _account.Email, StringComparison.OrdinalIgnoreCase) || !IsHome(GoHome(require: false)))
        {
            // A login keeps the app process: HistoryVisited stays (run nt_ios3, FAQ back went to History after a login).
            AccountFlows.EnsureLoggedInAs(_account.Email, _account.Password);
        }

        GoHome();
    }

    /// <summary>
    /// The bell count before the scenario's first notification. Home keeps an old count after the list was opened (known
    /// defect): the app back from the background refreshes it first. No tab is visited: after a History visit back from a
    /// FAQ notification goes to History (known defect).
    /// </summary>
    private void TakeBellBaseline()
    {
        GoHome();
        StepHelpers.AcceptSystemAlertsIfPresent(1);
        StepHelpers.SendAppToBackground();
        StepHelpers.ResumeAppFromRecents();
        _bellBefore = WaitHome().BellCount ?? 0;
        _baselineTaken = true;
        Console.WriteLine($"Bell count before: {_bellBefore}");
    }

    private bool _baselineTaken;

    private void Send(string heading, string message, string link = "home", string? appUserId = null)
    {
        var results = RateLimit.KeepAliveWhile(BulkLoadApi.SendNotificationsAsync(new[] { appUserId ?? _appUserId! }, heading, message, new[] { link }));
        Require(results.All(r => r.SuccessfulUserCount == 1), () => $"Manage Shoppix did not send \"{heading}\"");
        if (appUserId is null)
        {
            _sent.Add((heading, message));
        }
    }

    private void SendNew()
    {
        if (!_baselineTaken)
        {
            TakeBellBaseline();
        }

        var n = _sent.Count + 1;
        Send($"NT {_run} new {n}", $"Notification test {_run}: notification {n}");
    }

    // ---------- Sanity (Features/Sanity/Sanity.feature) ----------

    /// <summary>Heading and message templates of the link notifications ("{screen}" = the link), as the links step expects.</summary>
    internal static (string Heading, string Message) LinkTemplates(string run) => ($"NT {run} {{screen}}", $"Link to {{screen}} ({run})");

    /// <summary>The sanity account and the link notifications the sanity flow sent it (with <see cref="LinkTemplates"/>).</summary>
    internal void UseSent(string email, string password, string run, IEnumerable<(string Link, string Opens, string Back)> links)
    {
        _account = (email, password);
        _appUserId = email;
        _run = run;
        _links.Clear();
        _links.AddRange(links);
        _sent.Clear();
        _sent.AddRange(_links.Select(l => ($"NT {_run} {l.Link}", $"Link to {l.Link} ({_run})")));
    }

    /// <summary>The bell count after another tab and Home again (the way Home reads a new count).</summary>
    internal int? BellAfterTabSwitch(string tab = "Surveys")
    {
        _bellSeen = SettledBell(SwitchTabAndBack(tab));
        Console.WriteLine($"Bell after a tab switch: {Show(_bellSeen)}");
        return _bellSeen;
    }

    /// <summary>
    /// Home draws the badge a moment after the screen (Realme 7342ffa0, run sanity_v14_1229: no count in the source, "3"
    /// on the screenshot right after): a Home without a badge is read again for up to <paramref name="timeout"/> s.
    /// </summary>
    internal static int? SettledBell(NotificationsSnapshot home, double timeout = 3)
    {
        if (home.BellCount is null)
        {
            return null;
        }

        // The badge can change right after Home shows (run sanity_v14_1229e: "1" read, more unread sent): the same count
        // twice in a row.
        var last = home.BellCount;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            var next = N.Read();
            if (!IsHome(next))
            {
                break;
            }

            if (next.BellCount == last && last > 0)
            {
                return last;
            }

            last = next.BellCount;
        }

        return last ?? 0;
    }

    /// <summary>Every sent notification is in the list with its message and the unread icon (other notifications may be newer).</summary>
    internal void CheckSentListed()
    {
        var start = _list ?? OpenList();
        foreach (var (heading, message) in _sent)
        {
            var item = start.Item(heading) ?? N.Bring(i => i.Heading == Pages.Rewards.RewardsPage.Normalize(heading), button: false, start)?.Item;
            _checks.Check(item is not null, () => $"\"{heading}\" is not in the list (evidence {Evidence("sanity_missing")})");
            if (item is null)
            {
                continue;
            }

            _checks.Check(item.Message == message, $"\"{heading}\" shows the message \"{item.Message}\", expected \"{message}\"");
            if (item.Unread is { } unread)
            {
                _checks.Check(unread, $"\"{heading}\" shows the read icon ({item.Icon}), expected the unread one");
            }
        }
    }

    /// <summary>A notification with this heading is in the list (brought on screen when needed).</summary>
    internal bool IsListed(string heading)
    {
        var start = _list ?? OpenList();
        return start.Item(heading) is not null || N.Bring(i => i.Heading == Pages.Rewards.RewardsPage.Normalize(heading), button: false, start) is not null;
    }

    // ---------- Given ----------

    [Given("^a notification was just sent to the rewards account$")]
    public void GivenSentToRewardsAccount()
    {
        var rewards = RewardsAccounts.Load(RewardsAccountKind.Rewards);
        Send($"NT {_run} other account", $"Only for {rewards.Email} ({_run})", appUserId: RewardsData.AppUserId(rewards.Email));
    }

    [Given("^user is logged in with the (notifications|empty) account and on (Home|Notifications)$")]
    public void GivenNotificationsAccount(string kind, string screen)
    {
        UseNotificationsAccount(empty: kind == "empty");
        LoginAndGoHome();
        if (screen == "Notifications")
        {
            OpenList();
        }
    }

    [Given("^user is logged in with the rewards account and on Notifications$")]
    public void GivenRewardsAccount()
    {
        // A target whose Rewards account has no cards can name another account with them (notifications_cards_account).
        _account = NotificationsAccount.Exists(cards: true)
            ? (NotificationsAccount.Load(cards: true).Email, NotificationsAccount.Load(cards: true).Password)
            : RewardsAccounts.Load(RewardsAccountKind.Rewards);
        LoginAndGoHome();
        OpenList();
    }

    // ---------- Bell ----------

    [When("^(?:a|another) notification is sent to the account$")]
    public void WhenSent() => SendNew();

    [When("^user opens another tab and comes back to Home$")]
    public void WhenTabAndBack() => SwitchTabAndBack();

    [When("^the app goes to the background and comes back$")]
    public void WhenBackgroundAndBack()
    {
        StepHelpers.SendAppToBackground();
        StepHelpers.ResumeAppFromRecents();
        WaitHome();
    }

    [When("^a notification is sent to the account and user stays on Home for 30 seconds$")]
    public void WhenSentAndStay()
    {
        SendNew();
        RateLimit.KeepAliveSleep(TimeSpan.FromSeconds(20));
    }

    [Then("^the bell should count (\\d+) more unread notifications?$")]
    public void ThenBellMore(int more)
    {
        var expected = _bellBefore + more;
        var s = N.WaitFor(x => x.BellCount == expected, 10) ?? N.Read();
        _bellSeen = s.BellCount;
        _checks.Check(s.BellCount == expected,
            () => $"The bell showed {Show(s.BellCount)} unread, expected {expected} ({_bellBefore} before + {more}) (evidence {Evidence("bell")})");
    }

    [Then("^the bell should show no unread count$")]
    public void ThenNoBadge()
    {
        var s = N.WaitFor(x => x.BellCount == 0, 8) ?? N.Read();
        _checks.Check(s.BellCount == 0, () => $"The bell showed {Show(s.BellCount)} unread, expected none (evidence {Evidence("badge")})");
    }

    private static string Show(int? count) => count is null ? "no bell (not on Home)" : count.ToString()!;

    [When("^user opens Notifications$")]
    public void WhenOpen()
    {
        GoHome();
        OpenList();
    }

    [When("^user opens Notifications and goes back to Home$")]
    public void WhenOpenAndBack()
    {
        OpenList();
        N.BackFromList();
        Require(IsHome(WaitHome()), () => $"Back from Notifications did not return to Home (evidence {Evidence("back_home")})");
    }

    [When("^user goes back to Home, opens another tab and comes back to Home$")]
    public void WhenBackTabAndBack()
    {
        // The last link may have left the app on Home already.
        if (N.Read().IsList)
        {
            N.BackFromList();
        }

        GoHome();
        SwitchTabAndBack();
    }

    // ---------- List ----------

    [Then("^the new notifications should be listed with their heading, message, \"Just now\" or \"1 min ago\" and the unread icon$")]
    public void ThenNewListed()
    {
        // Sent in parallel, so their order among themselves is not known; nothing newer exists, so they are the top items.
        var list = _list!;
        var ours = _sent.Select(s => s.Heading).ToHashSet();
        var top = list.Items.Take(_sent.Count).ToList();
        var leading = top.TakeWhile(i => ours.Contains(i.Heading)).Count();
        _checks.Check(top.Count > 0 && leading == top.Count,
            () => $"The top of the list is [{string.Join(" | ", top.Select(i => i.Heading))}], expected only the {_sent.Count} new notifications (evidence {Evidence("order")})");
        foreach (var item in top.Where(i => ours.Contains(i.Heading)))
        {
            var message = _sent.First(s => s.Heading == item.Heading).Message;
            _checks.Check(item.Message == message, $"\"{item.Heading}\" shows the message \"{item.Message}\", expected \"{message}\"");
            _checks.Check(item.Time is "Just now" or "1 min ago", $"\"{item.Heading}\" shows the age \"{item.Time}\", expected \"Just now\" or \"1 min ago\"");
            if (item.Unread is { } unread)
            {
                _checks.Check(unread, $"\"{item.Heading}\" shows the read icon ({item.Icon}), expected the unread one");
            }
        }

        Console.WriteLine($"{top.Count} of the {_sent.Count} new notifications are loaded in the list (the links step finds every one)");
    }

    [Then("^the bell count should have been the number of unread notifications in the list$")]
    public void ThenBellIsUnreadCount()
    {
        var states = _list!.Items.Select(i => i.Unread).ToList();
        if (states.Any(u => u is null))
        {
            Console.WriteLine("The list does not tell the read state on this platform: bell count not compared");
            return;
        }

        // iOS loads only part of a long list: when every loaded item is unread, more unread ones can follow.
        var unread = states.Count(u => u == true);
        var whole = states.Contains(false);
        _checks.Check(whole ? _bellSeen == unread : _bellSeen >= unread,
            $"The bell showed {Show(_bellSeen)} unread, the list has {unread} unread notifications{(whole ? "" : " loaded (all unread)")}");
    }

    [Then("^the new notifications should show the read icon$")]
    public void ThenRead()
    {
        // Newer notifications (receipt, survey, shelf) push the sent ones below the screen: brought into view when needed.
        var loaded = _sent.Select(s => _list!.Item(s.Heading) ??
                                       N.Bring(i => i.Heading == Pages.Rewards.RewardsPage.Normalize(s.Heading), button: false, _list)?.Item)
            .Where(i => i is not null).Select(i => i!).ToList();
        _checks.Check(loaded.Count > 0, () => $"None of the {_sent.Count} new notifications is in the list any more (evidence {Evidence("gone")})");
        var unread = loaded.Where(i => i.Unread == true).Select(i => i.Heading).ToList();
        _checks.Check(unread.Count == 0,
            () => $"{unread.Count} notifications still show the unread icon after the list was opened: {string.Join(" | ", unread)} (evidence {Evidence("still_unread")})");
    }

    // ---------- Empty list ----------

    [Then("^Notifications should show \"No notifications yet\", \"Notifications will appear here when there's something new to see.\" and \"Start snapping\"$")]
    public void ThenEmpty()
    {
        var s = _list!;
        foreach (var text in new[] { NotificationsPage.EmptyTitle, NotificationsPage.EmptyText, NotificationsPage.StartSnapping })
        {
            _checks.Check(s.Has(text), () => $"Notifications does not show \"{text}\" (evidence {Evidence("empty")})");
        }

        _checks.Check(s.Items.Count == 0, $"The new account has {s.Items.Count} notifications: {string.Join(" | ", s.Items.Select(i => i.Heading))}");
    }

    [When("^user taps \"Start snapping\"$")]
    public void WhenStartSnapping() =>
        Require(N.TapText(NotificationsPage.StartSnapping, _list!), () => $"\"Start snapping\" is not shown (evidence {Evidence("no_start")})");

    [Then("^the camera should open, with its tips the first times$")]
    public void ThenCamera()
    {
        // The tips show only the first times (run nt_and3 opened the camera itself).
        var s = N.WaitFor(x => x.Has("Get the perfect shot") || CameraAlert(x) || x.HasStarting("Snap the receipt inside the dotted lines"), 12);
        _checks.Check(s is not null, () => $"\"Start snapping\" did not open the camera (evidence {Evidence("no_camera")})");
    }

    [Then("^back from the camera should return to \"(.+)\"$")]
    public void ThenBackToList(string cell)
    {
        // "A or B": either screen passes (Android local and BrowserStack differ, see the feature).
        var targets = Pick(cell).Split(" or ", StringSplitOptions.TrimEntries);
        bool Target(NotificationsSnapshot x) => targets.Any(t => Shows(t, x));
        var target = string.Join(" or ", targets);
        // The tips, then the camera permission alert and the camera itself (probe p2/a11-a14).
        NotificationsSnapshot? s = null;
        for (var i = 0; i < 5 && (s is null || !Target(s)); i++)
        {
            s = N.Read();
            if (Target(s))
            {
                break;
            }

            if (CameraAlert(s))
            {
                AcceptCameraAlert(s);
            }
            else
            {
                N.BackFromScreen(s.Source);
            }

            // The camera's source changes all the time: wait for the list itself (run nt_and1 went back past it).
            s = N.WaitFor(x => Target(x) || CameraAlert(x), 5) ?? N.Read();
            if (!Target(s) && (IsHome(s) || s.IsList))
            {
                break; // Home or the list, but not the expected one: one more back would leave the app
            }
        }

        _checks.Check(s is not null && Target(s), () => $"Back from the camera did not return to {target} (evidence {Evidence("camera_back")})");
    }

    // ---------- Refresh and content ----------

    private static string Filled(string start, int length)
    {
        var text = start;
        for (var i = 0; text.Length < length; i++)
        {
            text += $" word{i}";
        }

        text = text[..length];
        return text.EndsWith(' ') ? text[..^1] + "x" : text;
    }

    // Emoji, a currency sign, & % quotes and an accent: the list must show them as sent (no commas: iOS cell labels are
    // "heading, message, age").
    [When("^a notification with a 100-character heading and a 400-character message with emoji and special characters is sent to the account$")]
    public void WhenLongSent() =>
        Send(Filled($"NT {_run} long 🧾 £5 & 50% \"off\" café's", 100),
            Filled($"Notification test {_run}: a long message 🎉 £10 & 25% 'extra' naïve 1 < 2 > 0", 400));

    [When("^user pulls the list down$")]
    public void WhenPull()
    {
        var (heading, _) = _sent[^1];
        for (var attempt = 0; attempt < 2; attempt++)
        {
            N.PullToRefresh();
            _list = N.WaitFor(s => s.Item(heading) is not null, 8);
            if (_list is not null)
            {
                return;
            }
        }

        _list = N.Read();
        Require(false, () => $"\"{heading}\" did not show after pulling the list down twice (evidence {Evidence("no_refresh")})");
    }

    [Then("^the new notification should be on top with the whole heading and message$")]
    public void ThenLongOnTop()
    {
        var (heading, message) = _sent[^1];
        var top = _list!.Items.FirstOrDefault();
        _checks.Check(top?.Heading == heading, () => $"The top notification is \"{top?.Heading}\", expected \"{heading}\" (evidence {Evidence("long_top")})");
        var item = _list.Item(heading);
        _checks.Check(item?.Message == message, () => $"The long message shows \"{item?.Message}\", expected all {message.Length} characters \"{message}\"");
        if (item?.Unread is { } unread)
        {
            _checks.Check(unread, $"\"{heading}\" shows the read icon ({item.Icon}), expected the unread one");
        }
    }

    // ---------- Links ----------

    [When("^a notification for each link below is sent to the account$")]
    public void WhenLinksSent(Table table)
    {
        foreach (var row in table.Rows)
        {
            _links.Add((row["Link"], row["Opens"], row["Back goes to"]));
        }

        if (HistoryVisited)
        {
            StepHelpers.SoftRelaunchApp();
            Require(AccountFlows.ReturnToHomeAfterRelaunch(), () => $"Home did not show after the relaunch (evidence {Evidence("relaunch")})");
            HistoryVisited = false;
        }

        if (!_baselineTaken)
        {
            TakeBellBaseline();
        }

        var results = RateLimit.KeepAliveWhile(BulkLoadApi.SendNotificationsAsync(new[] { _appUserId! },
            $"NT {_run} {{screen}}", $"Link to {{screen}} ({_run})", _links.Select(l => l.Link)));
        Require(results.All(r => r.SuccessfulUserCount == 1), () => $"Manage Shoppix did not send every link notification to {_account.Email}");
        _sent.AddRange(_links.Select(l => ($"NT {_run} {l.Link}", $"Link to {l.Link} ({_run})")));
    }

    [Then("^each notification should open its screen and back should go to the screen in the table$")]
    public void ThenLinks()
    {
        // The list a back returned to is read already: the next link starts from it (no extra read).
        NotificationsSnapshot? current = null;
        foreach (var (link, opensCell, backCell) in _links)
        {
            var (opens, back) = (Pick(opensCell), Pick(backCell));
            var heading = $"NT {_run} {link}";
            var start = current ?? OpenList();
            current = null;
            if (opens == "Notifications")
            {
                var found = N.Bring(i => i.Heading == heading, button: false, start);
                if (found is null)
                {
                    _checks.Fail($"{link}: \"{heading}\" is not in the list (evidence {Evidence("no_" + link)})");
                    continue;
                }

                CheckLinkMessage(link, found.Value.Item);
                N.Tap(found.Value.Item.Body);
                current = Stays();
                _checks.Check(current is not null, () => $"{link}: the tap left Notifications (evidence {Evidence("open_" + link)})");
                continue;
            }

            var (item, landed) = TapItem(i => i.Heading == heading, false, s => Shows(opens, s), link, start);
            if (item is null)
            {
                _checks.Fail($"{link}: \"{heading}\" is not in the list (evidence {Evidence("no_" + link)})");
                continue;
            }

            CheckLinkMessage(link, item);
            if (landed is null)
            {
                if (link == "surveys_list" && !Ios && !_knownDefectScenario)
                {
                    // Known defect (user, 01/01/2027; runs fx1_L, fx1_B, fx4_L): Android opens a blank screen. Checked strictly
                    // in the known-defect scenario; here it does not hide the other links.
                    Console.WriteLine($"KNOWN DEFECT: {link} opened a blank screen instead of {opens} (evidence {Evidence("open_" + link)})");
                    GoHome();
                    continue;
                }

                _checks.Fail($"{link}: did not open {opens} (evidence {Evidence("open_" + link)})");
                GoHome();
                continue;
            }

            var after = CheckBack(link, back, landed);
            if (opens == "History")
            {
                HistoryVisited = true;
            }

            if (back == "Notifications")
            {
                current = after;
            }
            else
            {
                GoHome(current: after ?? landed);
            }
        }
    }

    private void CheckLinkMessage(string link, NotificationItem item)
    {
        var message = $"Link to {link} ({_run})";
        _checks.Check(item.Message == message, $"{link}: the notification shows the message \"{item.Message}\", expected \"{message}\"");
    }

    /// <summary>
    /// Brings the first matching item on screen, taps it (its button when <paramref name="button"/>) and waits for
    /// <paramref name="landed"/>. A tap that changed nothing is repeated once (logged): run nt_ios1 lost a "Start now" tap
    /// that the same card answered in a probe right after.
    /// </summary>
    private static (NotificationItem? Item, NotificationsSnapshot? Landed) TapItem(Func<NotificationItem, bool> match, bool button,
        Func<NotificationsSnapshot, bool> landed, string what, NotificationsSnapshot? start = null)
    {
        NotificationItem? item = null;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var found = N.Bring(match, button, start);
            if (found is null)
            {
                return (item, null);
            }

            item = found.Value.Item;
            N.Tap(button ? item.ButtonNode! : item.Body);
            var s = N.WaitFor(landed, attempt == 0 ? 8 : 12);
            if (s is not null)
            {
                if (attempt > 0)
                {
                    Console.WriteLine($"WARNING: {what} opened only after a second tap");
                }

                return (item, s);
            }

            start = N.Read();
            if (!start.IsList)
            {
                return (item, null);
            }

            Console.WriteLine($"{what}: nothing opened after the tap, tapping once more (evidence {Evidence("retap")})");
        }

        return (item, null);
    }

    /// <summary>The list stays open for 2 s after a tap (a link opens its screen within ~1 s).</summary>
    private static NotificationsSnapshot? Stays()
    {
        Thread.Sleep(2000);
        var s = N.Read();
        return s.IsList ? s : null;
    }

    /// <summary>Goes back from the screen a tap opened and checks where it lands; that screen's read (null when wrong).</summary>
    private NotificationsSnapshot? CheckBack(string what, string back, NotificationsSnapshot landed)
    {
        switch (back)
        {
            case "-":
                return null;
            case "Shoppix online" when Shows("Shoppix online tab", landed):
                // Already on the tab (active_submission opened it without the guide).
                return null;
        }

        N.BackFromScreen(landed.Source);
        var after = N.WaitFor(s => Shows(back, s), 8);
        _checks.Check(after is not null, () => $"{what}: back from {Describe(landed)} did not go to {back} (evidence {Evidence("back_" + what.Replace(' ', '_'))})");
        return after;
    }

    private static string Describe(NotificationsSnapshot s) => string.Join(" | ", s.Texts.Take(4));

    /// <summary>The screen a notification or card button opened, from one read.</summary>
    private static bool Shows(string screen, NotificationsSnapshot s) => screen switch
    {
        "Notifications" => s.IsList,
        "Home" => IsHome(s),
        "FAQ" => s.Has(FaqPage.FirstQuestion),
        "Settings" => s.Texts.Any(t => t.Equals("Change Email", StringComparison.OrdinalIgnoreCase)) &&
                      s.Texts.Any(t => t.Equals("Change Password", StringComparison.OrdinalIgnoreCase)),
        "Vouchers" => s.Has("Vouchers") && (s.HasStarting("Redemption date") || s.Has("No vouchers yet.")),
        "Store" => s.Has("Store") && s.Has("Food") && s.Has("Wallet"),
        "Token History" => (s.Has("Token History") || s.Has("Tokens history")) && s.Has("My Balance"),
        "Tutorials" => s.Has("How-To") && s.Has("Watch videos") && !s.Has(TutorialsPage.Walkthrough),
        "How-To" => s.Has("How-To") && s.Has(TutorialsPage.Walkthrough),
        "Watch videos" => s.Has("Watch videos") && !s.Has("How-To"),
        "Send your email receipts" => s.Has("Send your email receipts"),
        "Shoppix online tab" => (s.Has("Shoppix online") || s.Has("Online")) && s.Has("Get even more tokens"),
        "Shoppix online" => Shows("Shoppix online tab", s) || Shows("Send your email receipts", s),
        "History" => s.SelectedTab == "History" || (s.SelectedTab is null && s.Has("History") && s.Has("My Balance") && !s.Has("Token History")),
        "Surveys" => s.SelectedTab == "Surveys" || (s.SelectedTab is null && s.Has("Surveys") &&
                                                   (s.HasStarting("Available") || s.HasStarting("You have no surveys") ||
                                                    s.Has("What are surveys?"))),
        "Voucher detail" => s.Has("Voucher details"),
        "Scratchcards" => s.HasStarting("Your scratchcards are here!") || s.Has("No scratchcards available!"),
        "Rewards intro" => s.Has("Get rewards") && s.Has("Redeem for vouchers"),
        "Survey popup" => s.Texts.Any(t => Regex.IsMatch(t, @"\d+ days? remaining")) && s.Has("Cancel"),
        _ => throw new ArgumentException($"Unknown screen {screen}"),
    };

    // ---------- Card buttons ----------

    // The list a back returned to (read already): the next tap starts from it.
    private NotificationsSnapshot? _current;

    [Then("^each card button should open its screen and back should go to the screen in the table$")]
    public void ThenCardButtons(Table table)
    {
        _current = _list;
        foreach (var row in table.Rows)
        {
            var (button, opens, back) = (row["Button"], row["Opens"], Pick(row["Back goes to"]));
            var start = _current ?? OpenList();
            _current = null;

            // An account's first Scratchcards visit shows the Rewards introduction first (by design). "Start now" of a
            // survey that is no longer offered (expired or reassigned) opens the empty Surveys list (runs fx1_L/B 01/01/2027).
            bool SurveyGone(NotificationsSnapshot s) => opens == "Survey popup" && s.Has("No surveys available!");
            var (item, landed) = TapItem(i => i.Button == button, true,
                s => Shows(opens, s) || Shows("Rewards intro", s) || SurveyGone(s), button, start);
            if (item is null)
            {
                // A "Scratch now" card comes only from a completed survey (no tool makes one); an account without one is
                // a data gap, reported as not verified (runs fx1_L/B 01/01/2027: passive@test.com had none).
                if (button == "Scratch now")
                {
                    Console.WriteLine($"NOT VERIFIED: {_account.Email} has no \"Scratch now\" card (complete a survey on it to get one; evidence {Evidence("no_card")})");
                    continue;
                }

                _checks.Fail($"{_account.Email} has no card with \"{button}\" (evidence {Evidence("no_card")})");
                continue;
            }

            if (landed is not null && Shows("Rewards intro", landed))
            {
                N.BackFromScreen(landed.Source);
                landed = N.WaitFor(s => Shows(opens, s), 8);
            }

            if (landed is null)
            {
                _checks.Fail($"\"{button}\" of \"{item.Heading}\" did not open {opens} (evidence {Evidence("card_" + button.Replace(' ', '_'))})");
                GoHome();
                continue;
            }

            if (SurveyGone(landed))
            {
                Console.WriteLine($"\"{button}\" of \"{item.Heading}\": its survey is no longer offered, the Surveys list says " +
                                  "\"No surveys available!\" (the popup needs a live survey on the account)");
                var afterList = CheckBack($"\"{button}\"", back, landed);
                _current = back == "Notifications" ? afterList : null;
                continue;
            }

            if (opens == "Survey popup")
            {
                N.TapText("Cancel", landed);
                var cancelled = N.WaitFor(s => Shows(back, s), 6);
                _checks.Check(cancelled is not null, () => $"Cancel on the survey popup did not return to {back} (evidence {Evidence("popup_cancel")})");
                _current = back == "Notifications" ? cancelled : null;
                continue;
            }

            var after = CheckBack($"\"{button}\"", back, landed);
            _current = back == "Notifications" ? after : null;
        }
    }

    [Then("^tapping the text of a card with a button should keep Notifications open$")]
    public void ThenCardTextNoOp()
    {
        var start = _current ?? OpenList();
        var found = N.Bring(i => i.Button is "Scratch now" or "View voucher", button: false, start);
        if (found is null)
        {
            _checks.Fail($"{_account.Email} has no scratchcard or voucher card (evidence {Evidence("no_text_card")})");
            return;
        }

        N.Tap(found.Value.Item.Body);
        _checks.Check(Stays() is not null,
            () => $"Tapping the text of \"{found.Value.Item.Heading}\" left Notifications (evidence {Evidence("text_tap")})");
    }

    // ---------- Known defects ----------

    [When("^user taps the card \"(.+)\"$")]
    public void WhenTapCard(string heading)
    {
        var found = N.Bring(i => i.Heading == heading, button: false);
        Require(found is not null, () => $"{_account.Email} has no card \"{heading}\" (evidence {Evidence("no_card")})");
        N.Tap(found!.Value.Item.Body);
    }

    [Then("^the user should still be logged in$")]
    public void ThenStillLoggedIn()
    {
        var s = N.WaitFor(LoggedOut, 8);
        if (s is not null)
        {
            AccountFlows.NoteLoggedOut();
        }

        _checks.Check(s is null, () => $"The app logged the user out (evidence {Evidence("logged_out")})");
    }

    [When("^user scrolls to the end of the list$")]
    public void WhenScrollToEnd() => _list = ReadWholeList();

    /// <summary>Scrolls to the end of the list (stops when a scroll changes nothing); every item seen is kept in order.</summary>
    private NotificationsSnapshot ReadWholeList()
    {
        var s = OpenList();
        var seen = new List<NotificationItem>();
        for (var i = 0; i < 60; i++)
        {
            seen.AddRange(s.Items.Where(item => seen.All(x => x.Id != item.Id)));
            N.ScrollListDown();
            Thread.Sleep(400);
            var next = N.Read();
            if (next.Items.Select(x => (x.Id, x.Body.Y1)).SequenceEqual(s.Items.Select(x => (x.Id, x.Body.Y1))))
            {
                s = next;
                break;
            }

            s = next;
        }

        seen.AddRange(s.Items.Where(item => seen.All(x => x.Id != item.Id)));
        return new NotificationsSnapshot(s.Source, true, seen, s.Texts, null, null);
    }

    [Then("^\"Loading more notifications...\" should not show after 10 seconds$")]
    public void ThenNoSpinner()
    {
        Thread.Sleep(10000);
        var s = N.Read();
        _checks.Check(!s.HasStarting("Loading more notifications"),
            () => $"\"Loading more notifications...\" still shows at the end of {_list!.Items.Count} notifications (evidence {Evidence("spinner")})");
    }

    [Then("^no notification should say \"You Shoppix pro!\"$")]
    public void ThenNoTypo()
    {
        var all = ReadWholeList();
        var wrong = all.Items.Where(i => i.Message.Contains("You Shoppix pro!", StringComparison.Ordinal)).ToList();
        _checks.Check(wrong.Count == 0, $"{wrong.Count} notifications say \"{wrong.FirstOrDefault()?.Message}\"");
    }

    // ---------- Push ----------

    [When("^the app is in the background and a notification with the \"(.+)\" link is sent to the account$")]
    public void WhenPushSent(string link)
    {
        if (Ios)
        {
            StepHelpers.Driver.ExecuteScript("mobile: pressButton", new Dictionary<string, object> { ["name"] = "home" });
        }
        else
        {
            ((AndroidDriver)StepHelpers.Driver).PressKeyCode(3);
        }

        Send($"NT {_run} push {link}", $"Push test {_run}", link);
    }

    [Then("^the phone should show the notification with its heading and message$")]
    public void ThenPushShown()
    {
        var (heading, _) = _sent[^1];
        if (Ios)
        {
            var size = StepHelpers.Driver.Manage().Window.Size;
            PageFactory.Rewards().Drag(size.Width / 6, 2, size.Width / 6, size.Height * 3 / 4, 400);
        }
        else
        {
            ((AndroidDriver)StepHelpers.Driver).OpenNotifications();
        }

        var shown = N.WaitFor(s => s.Source.Contains(heading, StringComparison.Ordinal), 60);
        Require(shown is not null, () => $"The phone shows no \"{heading}\" notification (evidence {Evidence("no_push")})");
    }

    [When("^user taps the phone notification$")]
    public void WhenTapPush()
    {
        var (heading, _) = _sent[^1];
        var s = N.Read();
        Require(N.TapText(s.Texts.FirstOrDefault(t => t.Contains(heading, StringComparison.Ordinal)) ?? heading, s),
            () => $"\"{heading}\" could not be tapped (evidence {Evidence("push_tap")})");
    }

    [Then("^FAQ should open$")]
    public void ThenFaq() =>
        _checks.Check(N.WaitFor(s => Shows("FAQ", s), 15) is not null, () => $"FAQ did not open (evidence {Evidence("push_faq")})");

    // ---------- Cleanup ----------

    [AfterScenario(Order = 9500)]
    public void ReportChecks(ScenarioContext scenario)
    {
        if (scenario.TestError is null)
        {
            _checks.AssertAll();
        }
    }

    /// <summary>Leaves the app on Home for the next scenario.</summary>
    [AfterScenario(Order = 9000)]
    public void Cleanup()
    {
        try
        {
            GoHome(require: false);
        }
        catch (Exception)
        {
            // the next scenario finds its way from wherever the app is
        }
    }
}
