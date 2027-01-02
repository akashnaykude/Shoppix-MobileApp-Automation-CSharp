using System.Diagnostics;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.ManageShoppix;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Pages.Challenge;
using Shoppix.MobileApp.Automation.Pages.Rewards;
using Shoppix.MobileApp.Automation.Steps.Challenge;
using Shoppix.MobileApp.Automation.Steps.Demographics;
using Shoppix.MobileApp.Automation.Steps.Notifications;
using Shoppix.MobileApp.Automation.Steps.Online;
using Shoppix.MobileApp.Automation.Steps.Passive;
using Shoppix.MobileApp.Automation.Steps.Receipts;
using Shoppix.MobileApp.Automation.Steps.Rewards;
using Shoppix.MobileApp.Automation.Steps.Surveys;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>
/// Sanity (Features/Sanity/Sanity.feature): one flow through every main area. The checks of each area are the regression
/// step methods (Settings, Rewards, Menu, My Profile, Home / Weekly challenge, Receipts, Surveys, Notifications, Passive and
/// Online steps are injected and called directly, their hooks stay out of scope); this class adds the flow: the accounts
/// carried from scenario to scenario, BLOCKED / N/A reporting and the slow server work run in the background (token
/// top-up, survey assignment, notifications).
/// </summary>
[Binding]
[Scope(Tag = "sanity")]
public sealed class SanitySteps
{
    private const string WaitlistPostcode = "SW1A 1AA";
    private const int RedeemCost = 3200;

    // The link notifications S05 sends to the sanity account and S08 opens (the S08 table lists the same links).
    private static readonly (string Link, string Opens, string Back)[] NotificationLinks =
    {
        ("my_vouchers", "Vouchers", "Notifications"),
        ("see_vouchers", "Store", "Notifications"),
    };

    // The survey S05 assigns to the sanity account (Android: iOS has no Surveys build yet) and S07 takes. Its own Tivian
    // survey 5498 (user, 29/12/2026): the Surveys feature assigns 5465 and every assignment wipes the earlier participants.
    private static readonly SurveyValues Survey = new(Tokens: 25, Minutes: 1, DurationDays: 4, DurationHours: 0, Name: "Shoppix sanity survey");
    private const int SurveyQb = 5498;

    // Carried between scenarios (Reqnroll creates the step classes per scenario).
    private static FreshAccount? _account;
    private static bool _accountDeleted;
    private static string _blockedReason = "S01 did not run";
    private static int? _balanceAfterScratch;
    private static Task<string>? _tokenTopUp;
    private static Task<string>? _surveyAssign;
    private static Task<string>? _notificationSend;
    private static string _notificationRun = "";
    private static bool _surveyTaken;
    private static FileStream? _onlineLock;
    private static bool _msConnectStarted;
    private static string _referralEmail = "";
    // S04/S05: the new account shows the Weekly challenge (null: not seen yet); false makes S05 N/A and S17 run.
    private static bool? _challengeOnNewAccount;

    private readonly ScenarioContext _context;
    private readonly SoftChecks _checks;
    private readonly SettingsSteps _settings;
    private readonly RewardsSteps _rewards;
    private readonly DemographicsSteps _profile;
    private readonly MenuSteps _menu;
    private readonly HomeChallengeSteps _home;
    private readonly ReceiptsSteps _receipts;
    private readonly SurveysSteps _surveys;
    private readonly NotificationsSteps _notifications;
    private readonly PassiveSteps _passive;
    private readonly OnlineSteps _online;
    private int? _bellBefore;

    public SanitySteps(ScenarioContext context, SoftChecks checks, SettingsSteps settings, RewardsSteps rewards,
        DemographicsSteps profile, MenuSteps menu, HomeChallengeSteps home, ReceiptsSteps receipts, SurveysSteps surveys,
        NotificationsSteps notifications, PassiveSteps passive, OnlineSteps online)
    {
        _context = context;
        _checks = checks;
        _settings = settings;
        _rewards = rewards;
        _profile = profile;
        _menu = menu;
        _home = home;
        _receipts = receipts;
        _surveys = surveys;
        _notifications = notifications;
        _passive = passive;
        _online = online;
    }

    private static bool Ios => TestHost.Platform == MobilePlatform.Ios;

    private static WelcomePage Welcome => PageFactory.Welcome();

    private static WaitingListPage WaitingList => PageFactory.WaitingList();

    private static RegistrationPage Registration => PageFactory.Registration();

    private static RewardsPage R => PageFactory.Rewards();

    private static MenuPage Menu => PageFactory.Menu();

    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    private static string Evidence(string name) => R.SaveEvidence("sanity_" + name);

    /// <summary>The sanity account for S02-S13; without it those scenarios are BLOCKED (skipped with the reason).</summary>
    private FreshAccount RequireAccount()
    {
        if (_account is null || _accountDeleted)
        {
            Assert.Ignore($"BLOCKED: {(_accountDeleted ? "the sanity account was already deleted" : $"no sanity account ({_blockedReason})")}");
        }

        // The Settings steps work with the scenario's FreshAccount; the same object keeps every email / password change.
        _context.Set(_account!);
        return _account!;
    }

    private static (string Email, string Password) RewardsAccount => RewardsAccounts.Load(RewardsAccountKind.Rewards);

    /// <summary>The sanity account on Home (logged in again when another account or screen is shown).</summary>
    private FreshAccount AccountOnHome()
    {
        var account = RequireAccount();
        AccountFlows.EnsureLoggedInAs(account.Email, account.Password);
        return account;
    }

    // ---------- Background work, fast reads, the Online lock ----------

    /// <summary>
    /// Reads without the Android idle wait (like the Home / Receipts / Surveys / Notifications / Passive / Online regression
    /// hooks; their steps wait for their own conditions). Put back after the scenario for the other areas.
    /// </summary>
    private static void StartFastReads(bool survey = false)
    {
        if (survey)
        {
            // Also includes invisible elements on BrowserStack Android: the S23 hides the Tivian WebView otherwise (run
            // sanity_v14_1229bs: "Begin did not open the survey" with the survey on screen).
            PageFactory.Surveys().StartSession();
            _surveyReads = true;
        }
        else
        {
            PageFactory.Receipts().StartSession();
        }

        _fastReads = true;
    }

    private static bool _fastReads;
    private static bool _surveyReads;

    private static void EndFastReads()
    {
        if (!_fastReads)
        {
            return;
        }

        _fastReads = false;
        var survey = _surveyReads;
        _surveyReads = false;
        try
        {
            if (TestHost.Driver is not null)
            {
                if (survey)
                {
                    PageFactory.Surveys().EndSession();
                }
                else
                {
                    PageFactory.Receipts().EndSession();
                }
            }
        }
        catch (Exception)
        {
            // no session
        }
    }

    /// <summary>
    /// S07's survey (Manage Shoppix + Tivian <see cref="SurveyQb"/>, ~15-20 s; Android only) and S08's link notifications
    /// for the sanity account, started while S05 and S06 walk the app.
    /// </summary>
    private static void StartSurveyAndNotifications(string email)
    {
        // iOS shows a foreground push as a banner over the top-left Back button: a later step's Back tap opened it and the
        // list marked both notifications read (run fx7_J_sanity 01/01/2027). iOS sends them in S08 instead.
        if (!Ios)
        {
            StartNotifications(email);
        }

        if (!Ios && _surveyAssign is null)
        {
            _surveyAssign = Task.Run(async () =>
            {
                try
                {
                    var assignment = await SurveyAssigner.AssignAsync(new[] { email }, 1, Survey, qb: SurveyQb);
                    return $"assigned in {assignment.Elapsed.TotalSeconds:0} s";
                }
                catch (Exception ex)
                {
                    return $"failed: {ex.Message.Split('\n')[0]}";
                }
            });
        }
    }

    /// <summary>
    /// One Marks &amp; Spencer connection per account: a lock file makes a parallel sanity run (Android local + iOS) wait
    /// until the other one disconnected again (up to 8 min, with keep-alive commands for BrowserStack).
    /// </summary>
    private static void AcquireOnlineLock()
    {
        if (_onlineLock is not null)
        {
            return;
        }

        var path = Path.Combine(ManageShoppixSettings.FindRepoRoot(AppContext.BaseDirectory), "artifacts", "state", "sanity_online_ms.lock");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sw = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                _onlineLock = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                if (sw.Elapsed.TotalSeconds > 1)
                {
                    Console.WriteLine($"Online lock taken after {sw.Elapsed.TotalSeconds:0} s (another sanity run had Marks & Spencer)");
                }

                return;
            }
            catch (IOException)
            {
                if (sw.Elapsed.TotalMinutes > 8)
                {
                    Assert.Fail("Another sanity run kept the Marks & Spencer connection (lock artifacts/state/sanity_online_ms.lock) for 8 min");
                }

                if (sw.Elapsed.TotalSeconds < 1)
                {
                    Console.WriteLine("Another sanity run is connecting Marks & Spencer: waiting for it");
                }

                Thread.Sleep(10000);
                KeepAlive();
            }
        }
    }

    private static void ReleaseOnlineLock()
    {
        _onlineLock?.Dispose();
        _onlineLock = null;
    }

    /// <summary>A cheap Appium command: BrowserStack ends a session after ~90 s without one.</summary>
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

    /// <summary>While M&amp;S is connected Nulink keeps sending purchases to the online account: a failed S18 is reported.</summary>
    private static void WarnIfMsConnected()
    {
        if (!_msConnectStarted)
        {
            return;
        }

        try
        {
            var data = OnlineData.Load();
            var c = NulinkTool.State(data.Account.Email).Of(OnlineData.MandSStore);
            if (c?.Status is "Connected" or "ConnectionInProgress")
            {
                Console.WriteLine($"WARNING: Marks & Spencer of {data.Account.Email} is still {c.Status} after the sanity: disconnect it in the app");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Marks & Spencer state not read: {ex.Message.Split('\n')[0]}");
        }
    }

    // ---------- Hooks ----------

    /// <summary>
    /// Starts giving the rewards account back the tokens S15 spends (Manage Shoppix, ~10-60 s) while the UI runs S01-S13.
    /// </summary>
    [BeforeScenario(Order = 100)]
    public void StartTokenTopUp()
    {
        if (_tokenTopUp is not null)
        {
            return;
        }

        string email;
        try
        {
            email = RewardsAccount.Email;
        }
        catch (Exception ex)
        {
            _tokenTopUp = Task.FromResult($"not started: {ex.Message.Split('\n')[0]}");
            return;
        }

        _tokenTopUp = Task.Run(async () =>
        {
            try
            {
                var result = await BulkLoadApi.AddTokensAsync(new[] { email }, RedeemCost);
                return result.SuccessfulUserCount == 1 ? $"{RedeemCost} tokens added" : $"failed ({result.FailedRecordCount} rows failed)";
            }
            catch (Exception ex)
            {
                return $"failed: {ex.Message.Split('\n')[0]}";
            }
        });
    }

    /// <summary>Reports the checks of a scenario whose steps passed (the regression steps record them, the flow goes on).</summary>
    [AfterScenario(Order = 9500)]
    public void ReportChecks(ScenarioContext scenario)
    {
        EndFastReads();
        ReleaseOnlineLock();
        if (scenario.TestError is not null)
        {
            return;
        }

        var settingsChecks = _context.TryGetValue("settings_deferred_checks", out List<string> deferred) ? deferred : new List<string>();
        foreach (var failure in settingsChecks.Where(f => !f.Contains("has no special character")))
        {
            // The special-character password check belongs to the regression's special-character scenarios, not to sanity.
            _checks.Fail(failure);
        }

        settingsChecks.Clear();
        if (_checks.HasFailures)
        {
            Console.WriteLine($"Evidence of the failed checks: {Evidence("checks")}");
        }

        _checks.AssertAll();
    }

    /// <summary>A sanity account that was not deleted by S13 (e.g. a failed step) is deleted at the end of the feature.</summary>
    [AfterFeature]
    public static void DeleteLeftoverAccount()
    {
        ReleaseOnlineLock();
        WarnIfMsConnected();
        if (_account is not { } account || _accountDeleted)
        {
            return;
        }

        if (AccountFlows.DeleteAccount(account, out var detail))
        {
            Console.WriteLine($"Sanity account deleted after the feature: {account.Email}");
        }
        else
        {
            Console.WriteLine($"WARNING: sanity account {account.Email} (password {account.Password}) could not be deleted: {detail}");
        }

        _accountDeleted = true;
    }

    // ---------- S01 Registration ----------

    [Given("the app is on the welcome screen")]
    public void GivenOnWelcome()
    {
        _blockedReason = "S01 Registration failed before the account was created";
        AccountFlows.EnsureWelcomeScreen();
    }

    [Then("welcome screen should show login as existing user and sign up")]
    public void ThenWelcomeContent()
    {
        var welcome = Welcome;
        _checks.Check(welcome.IsLoginCtaVisible(), () => $"Welcome has no \"Login as existing user\" (evidence {welcome.SaveEvidence("sanity_welcome")})");
        _checks.Check(welcome.IsEmailIconVisible(), () => $"Welcome has no email sign up (evidence {welcome.SaveEvidence("sanity_welcome_signup")})");
    }

    [When("user opens sign up from the welcome screen")]
    [When("user opens the waiting list from the logged out screen")]
    public void WhenOpenSignUp()
    {
        if (Welcome.IsWelcomeVisible(2))
        {
            Welcome.TapEmailRegistrationIcon();
        }
        else if (PageFactory.Login().IsLoginScreenVisible(2))
        {
            // Signed out onto login: its Sign up link opens the waiting list (Android) or welcome (iOS 13.1.0, rr4/fx1_I_sanity).
            PageFactory.Login().TapSignUp();
        }
        else
        {
            AccountFlows.EnsureWelcomeScreen();
            Welcome.TapEmailRegistrationIcon();
        }

        // Still (or now) on welcome: its email icon leads to the waiting list (one more try for a lost tap).
        for (var i = 0; i < 2 && !WaitingList.IsWaitingListVisible(4) && Welcome.IsWelcomeVisible(1); i++)
        {
            Welcome.TapEmailRegistrationIcon();
        }
    }

    [Then("waiting list registration screen should be displayed")]
    public void ThenWaitingListShown()
    {
        if (WaitingList.IsWaitingListVisible(10))
        {
            return;
        }

        var registration = Registration.IsRegistrationScreenVisible(1);
        Assert.Fail(registration
            ? "Sign up opened the registration form instead of the waiting list: the waiting list is OFF (it must stay ON)"
            : $"Sign up did not open the waiting list (evidence {WaitingList.SaveEvidence("sanity_no_waitlist")})");
    }

    [When("^user submits the waiting list form with a new email and referral code \"(.+)\"$")]
    public void WhenSubmitWithReferral(string code)
    {
        Assert.That(string.IsNullOrEmpty(TestHost.GmailAddress), Is.False, "Missing GMAIL_ADDRESS in .env: the sanity account is a Gmail alias");
        RequestBudget.Waitlist.WaitForRoom("the waiting list form with the referral code");
        _referralEmail = AccountFlows.FreshEmail("sn");
        var page = WaitingList;
        page.FillValidForm(_referralEmail, WaitlistPostcode);
        page.EnterReferralCode(code);
        page.SetConsent(true);
        try
        {
            page.TapContinue();
        }
        catch (OpenQA.Selenium.WebDriverException ex)
        {
            // iOS: the tap went through and the registration form replaced the waiting list before the fallback lookup of
            // its Continue (run sanity_ios2, S01 screenshot: registration prefilled). The next step checks the screen.
            Console.WriteLine($"Waiting list Continue: {ex.GetType().Name} after the tap; the next step checks which screen is shown");
        }

        RequestBudget.Waitlist.Note();
        _context["sanity_referral_code"] = code;
    }

    [Then("registration should open with that email and the referral code filled in")]
    public void ThenRegistrationPrefilled()
    {
        var registration = Registration;
        Require(registration.IsRegistrationScreenVisible(12),
            () => $"The waiting list with the referral code did not open the registration form (evidence {WaitingList.SaveEvidence("sanity_referral")})");
        var email = registration.GetEmailValue();
        var code = registration.GetReferralValue();
        var wanted = _context.Get<string>("sanity_referral_code");
        _checks.Check(email.Equals(_referralEmail, StringComparison.OrdinalIgnoreCase),
            () => $"Registration shows the email '{email}' instead of '{_referralEmail}'");
        _checks.Check(code.Equals(wanted, StringComparison.OrdinalIgnoreCase), () => $"Registration shows the referral code '{code}' instead of '{wanted}'");
        if (email.Length == 0)
        {
            registration.EnterEmail(_referralEmail);
        }

        if (code.Length == 0)
        {
            registration.EnterReferralCode(wanted);
        }
    }

    [When("^user completes the registration with password \"(.+)\"$")]
    public void WhenCompleteRegistration(string password)
    {
        var registration = Registration;
        RegistrationGate.WaitUntilOpen("registering the sanity account");
        registration.EnterCreatePassword(password);
        registration.EnterConfirmPassword(password);
        registration.SetAgeCheckboxState(true);

        string result = "";
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            registration.TapContinue();
            result = WaitForRegistration(out var message);
            Console.WriteLine($"Sanity registration of {_referralEmail} (attempt {attempt}) -> {result} {message}");
            RegistrationGate.NoteAnswered(result);
            if (result == "throttled")
            {
                PageFactory.ChangePassword().DismissAlert(2);
                RegistrationGate.WaitAfterThrottled();
            }
            else if (result == "rate_limited")
            {
                PageFactory.ChangePassword().DismissAlert(2);
                RateLimit.WaitOut(message);
            }
            else
            {
                _context["sanity_registration"] = (result, message);
                break;
            }

            _context["sanity_registration"] = (result, message);
        }

        if (result == "created")
        {
            _account = new FreshAccount(_referralEmail, password);
            _accountDeleted = false;
            AccountFlows.NoteLoggedIn(_referralEmail);
            Console.WriteLine($"Sanity account registered: {_referralEmail}");
        }
    }

    /// <summary>
    /// After Continue: "created" (the onboarding tutorial or Home), "throttled" / "rate_limited" (limit alerts) or "alert: ..."
    /// / "unknown". The tutorial is left open for S02.
    /// </summary>
    private static string WaitForRegistration(out string message)
    {
        message = "";
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 45)
        {
            AcceptSystemAlertsIfPresent(1);
            var s = R.Read();
            var lower = s.Source.ToLowerInvariant();
            if (lower.Contains("we are shoppix") || s.Screen == RewardsScreen.Home)
            {
                return "created";
            }

            if (System.Text.RegularExpressions.Regex.IsMatch(s.Source, "(name|label|text)=\"OK\""))
            {
                message = string.Join(" | ", s.Texts);
                return RateLimit.IsShown(s.Source) ? "rate_limited"
                    : lower.Contains("too many requests") ? "throttled"
                    : "alert";
            }

            Thread.Sleep(400);
        }

        return "unknown";
    }

    [Then("the sanity account should be created")]
    public void ThenAccountCreated()
    {
        var (result, message) = _context.TryGetValue("sanity_registration", out (string, string) r) ? r : ("not submitted", "");
        if (result != "created")
        {
            _blockedReason = $"S01 registration ended '{result}' {message}".Trim();
        }

        Require(result == "created", () => $"The sanity account was not created: {result} {message} (evidence {Evidence("registration")})");
    }

    // ---------- S02 Home ----------

    [Given("the sanity account was created")]
    public void GivenAccountCreated() => RequireAccount();

    /// <summary>The onboarding tutorial: page titles as the "How Shoppix works" walkthrough, Next to the last page, then Home.</summary>
    [Then("the onboarding tutorial should show its pages with Next and its last button should open Home")]
    public void ThenOnboardingTutorial()
    {
        var tutorial = PageFactory.Tutorials();
        AcceptSystemAlertsIfPresent(1);
        var first = tutorial.WaitForWalkthroughPage(1, 10);
        if (first != 1)
        {
            _checks.Fail($"The onboarding tutorial was not shown after registration (shown: [{string.Join(" | ", R.Read().Texts)}], evidence {Evidence("tutorial")})");
        }
        else
        {
            var pages = TutorialsPage.WalkthroughTitles.Length;
            for (var number = 1; number <= pages; number++)
            {
                var shown = number == 1 ? 1 : tutorial.WaitForWalkthroughPage(number, 8);
                if (shown != number)
                {
                    _checks.Fail($"Onboarding tutorial: page {number} '{TutorialsPage.WalkthroughTitles[number - 1]}' was not shown (page {shown}; evidence {Evidence("tutorial_page")})");
                    break;
                }

                if (number < pages)
                {
                    if (!tutorial.IsShown("Next"))
                    {
                        _checks.Fail($"Onboarding tutorial: page {number} has no Next (evidence {Evidence("tutorial_next")})");
                        break;
                    }

                    tutorial.Tap("Next");
                    continue;
                }

                // The last page's button leads to Home (the How-To walkthrough has Explore there).
                var texts = R.Read().Texts;
                var button = new[] { "Explore", "Get started", "Let's go", "Done", "Continue" }.FirstOrDefault(texts.Contains);
                Console.WriteLine($"Onboarding tutorial last page: [{string.Join(" | ", texts)}]");
                _checks.Check(button is not null, () => $"Onboarding tutorial: the last page has no button to Home (evidence {Evidence("tutorial_last")})");
                if (button is not null)
                {
                    tutorial.Tap(button);
                }
            }
        }

        Require(AccountFlows.WaitForHome(25), () => $"Home was not displayed after the onboarding tutorial (evidence {Evidence("tutorial_home")})");
    }

    [Then("^Home should show 100 tokens, \"You need 3100 tokens for your next voucher\" and \"You have a scratchcard\"$")]
    public void ThenNewHome()
    {
        var home = R.WaitFor(s => R.HomeBalance(s) is not null && R.HomeScratchButton(s) is not null, 15) ?? R.Read();
        _checks.Check(R.HomeBalance(home) == 100, () => $"A new account's Home shows {R.HomeBalance(home)} tokens instead of 100 (evidence {Evidence("home")})");
        _checks.Check(R.HomeBalanceMessage(home) == "You need 3100 tokens for your next voucher",
            () => $"A new account's Home says \"{R.HomeBalanceMessage(home)}\"");
        _checks.Check(R.HomeScratchButton(home) == "You have a scratchcard",
            () => $"A new account's scratchcard button says \"{R.HomeScratchButton(home)}\"");
    }

    // ---------- S03 Rewards (RewardsSteps) ----------

    [Given("the sanity account is on Home")]
    public void GivenOnHome()
    {
        var account = AccountOnHome();
        _rewards.UseAccount(account.Email, account.Password);
        _home.UseAccount(account.Email, account.Password);
    }

    [When("user opens Rewards for the first time")]
    public void WhenOpenRewardsFirstTime() => _rewards.WhenOpenRewardsFirstTime();

    [Then("^the \"Get rewards\" introduction should show \"Send receipts\", \"Answer surveys\", \"Unlock scratchcards\", \"Prize draws\" and \"Redeem for vouchers\"$")]
    public void ThenIntro() => _rewards.ThenIntro();

    [Then("^back should show the Rewards landing page with 100 tokens and \"You need 3100 tokens for your next voucher\"$")]
    public void ThenIntroBack() => _rewards.ThenIntroBack();

    [Then("^Tokens history should show only \"Registration Bonus\" \"Welcome to Shoppix\" \"\\+100 tokens\" with a balance of 100$")]
    public void ThenNewHistory() => _rewards.ThenNewHistory();

    [When("user scratches the welcome scratchcard")]
    public void WhenScratchWelcome() => _rewards.WhenScratchWelcome();

    [Then("^the card should show \"You won!\" and the tokens won$")]
    public void ThenWelcomeWon() => _rewards.ThenWelcomeWon();

    [Then("^Home should show 100 tokens plus the tokens won, the matching \"You need N tokens for your next voucher\" and no scratchcard button$")]
    public void ThenHomeAfterWin()
    {
        _rewards.ThenNewHomeAfterWin();
        _balanceAfterScratch = R.HomeBalance(R.Read());
    }

    // ---------- S04 Home (HomeChallengeSteps) ----------

    [Given("^the sanity account is on Home for the Home walk$")]
    public void GivenOnHomeWalk()
    {
        GivenOnHome();
        StartFastReads();
    }

    [Then("^Home should show the bell, \"Rewards\" and the menu at the top and the tabs \"Home\", \"History\", \"Receipt\", \"Online\" and \"Surveys\"$")]
    public void ThenHomeHeader() => _home.ThenHeaderAndTabs();

    /// <summary>
    /// The Weekly challenge is switched on per account (Statsig): the new accounts of 29/12/2026 had none (run
    /// sanity_v14_1229). A missing card is logged; S05 is then N/A and S17 checks the challenge on the challenge account.
    /// </summary>
    [Then("^the Weekly challenge card, when the account has it, should show \"Weekly challenge\", a message of the challenge and \"View challenge\"$")]
    public void ThenHomeChallengeCard()
    {
        _challengeOnNewAccount = _home.HasChallengeCard();
        if (_challengeOnNewAccount == true)
        {
            _home.ThenHomeChallengeCard();
            return;
        }

        Console.WriteLine($"The new account's Home shows no Weekly challenge card: S17 checks it on the challenge account (evidence {Evidence("no_challenge_card")})");
    }

    [Then("^the token card should show the balance and the next-voucher message of that balance$")]
    public void ThenTokenCard() => _home.ThenTokenCard();

    [Then("^the banner should have (\\d+) slides$")]
    public void ThenBannerSlides(int slides) => _home.ThenBannerSlides(slides);

    [Then("^every info card should show its title, its text and its button$")]
    public void ThenInfoCards() => _home.ThenInfoCards();

    [Then("^Home should show no voucher card and no unread count on the bell$")]
    public void ThenNoVoucherNoBell() => _home.ThenNewHomeHasNot();

    [Then("^the \"Shoppix Online\" card should show the account's forward address, the same as Online$")]
    public void ThenOnlineCard() => _home.ThenOnlineCardAddress();

    [Then("^Home should end with \"([^\"]*)\"$")]
    public void ThenHomeEnds(string last) => _home.ThenHomeEnds(last);

    [Then("^each part of Home should open its screen and back should return to Home:$")]
    public void ThenHomeLinks(Table table) => _home.ThenLinks(table);

    // ---------- S05 Weekly challenge (HomeChallengeSteps) ----------

    [Given("^the sanity account is on Home and its survey and notifications are being sent$")]
    public void GivenOnHomeSending()
    {
        var account = AccountOnHome();
        StartSurveyAndNotifications(account.Email);
        _home.UseAccount(account.Email, account.Password);
        _challengeOnNewAccount ??= _home.HasChallengeCard();
        if (_challengeOnNewAccount == false)
        {
            Assert.Ignore("NOT APPLICABLE: the new account has no Weekly challenge (switched on per account); S17 checks it on the challenge account");
        }

        StartFastReads();
    }

    [When("^user taps \"View challenge\" on Home$")]
    public void WhenViewChallenge() => _home.WhenTapsViewChallenge();

    [Then("^the guide, when it shows, should explain the challenge and \"Start the challenge\" should open it$")]
    public void ThenGuideWhenShown()
    {
        if (!_home.OnGuide)
        {
            Console.WriteLine("The first \"View challenge\" of this login opened the challenge without the guide");
            return;
        }

        _home.ThenGuideShows("Weekly challenge", "Unlock 4 scratchcards", "Send 2 receipts a week for a chance to win tokens.");
        _home.ThenGuideSteps();
        _home.ThenGuideEnds("Ready to win? \U0001F381", "Send your first receipt this week and start scratching.", "Start the challenge");
        _home.WhenStartChallenge();
        _home.ThenChallengeShown();
    }

    [Then("^the challenge should show the title \"Weekly challenge\", back and the info icon$")]
    public void ThenChallengeTitle() => _home.ThenTitleBackInfo();

    [Then("^the week header should show today's day, this week's Monday to Sunday and the days left until next Monday$")]
    public void ThenWeekHeader() => _home.ThenWeekHeader();

    [Then("^the challenge should show \"Email receipt scratchcards:\" and \"Paper receipt scratchcards:\", each with an Instant and a Weekly card$")]
    public void ThenChallengeSections() => _home.ThenSections();

    [Then("^the challenge should show the forward address with \"([^\"]*)\" and \"Snap receipt\"$")]
    public void ThenChallengeAddress(string tip) => _home.ThenAddressTipSnap(tip);

    [Then("^all four cards of a new account should be locked$")]
    public void ThenCardsLocked()
    {
        var cards = _home.Cards;
        _checks.Check(cards.Count == 4 && cards.All(c => c.State == CardState.Locked),
            () => $"A new account's challenge shows {string.Join(", ", cards.Select(c => c.ToString()))}, expected 4 locked cards (evidence {Evidence("challenge_cards")})");
    }

    [Then("^each of the four cards should show this week's state: locked, ready to scratch, scratched or available on Monday$")]
    public void ThenCardsKnownState()
    {
        var cards = _home.Cards;
        Console.WriteLine($"Challenge account cards: {string.Join(", ", cards.Select(c => c.ToString()))}");
        _checks.Check(cards.Count == 4 && cards.All(c => c.State != CardState.Unknown),
            () => $"The challenge shows {string.Join(", ", cards.Select(c => c.ToString()))}, expected 4 cards with a known state (evidence {Evidence("challenge_cards")})");
    }

    // ---------- S17 Weekly challenge on the challenge account (HomeChallengeSteps) ----------

    [Given("^the challenge account is on Home because the new account had no Weekly challenge$")]
    public void GivenChallengeAccount()
    {
        if (_challengeOnNewAccount == true)
        {
            Assert.Ignore("NOT APPLICABLE: the new account had the Weekly challenge, checked in S05");
        }

        _home.GivenOnHome();
        StartFastReads();
    }

    [When("^user goes back from the challenge$")]
    public void WhenBackFromChallenge() => _home.WhenBack();

    [Then("^the Home Weekly challenge card should say what the cards say$")]
    public void ThenHomeCardMatches() => _home.ThenHomeCardMatches();

    // ---------- S06 Receipts (ReceiptsSteps) ----------

    [Given("^the sanity account is on History$")]
    public void GivenOnHistory()
    {
        AccountOnHome();
        StartFastReads();
        _receipts.WhenOpensTab("History");
    }

    [Then("^History should show \"No Receipts Yet!\" and \"(.*)\"$")]
    public void ThenHistoryEmpty(string text) => _receipts.ThenEmpty(text);

    [Given("^a new receipt JPG and a PDF are on the device$")]
    public void GivenReceiptFiles() => _receipts.GivenFilesOnDevice();

    [When("^user opens the Receipt tab$")]
    public void WhenOpenReceiptTab() => _receipts.WhenOpensTab("Receipt");

    [When("^user opens the Gallery of the scanner$")]
    public void WhenOpenGallery() => _receipts.WhenOpensGallery();

    [When("^user picks the receipt JPG$")]
    public void WhenPickJpg() => _receipts.WhenPicksJpg();

    [Then("^the preview should show \"Page 1 of 1\" and only \"Finish\"$")]
    public void ThenGalleryPreview() => _receipts.ThenGalleryPreview();

    [When("^user taps \"Finish\" on the preview$")]
    public void WhenFinish() => _receipts.WhenFinish();

    [Then("^\"Don't forget!\" should list \"([^\"]*)\", \"([^\"]*)\", \"([^\"]*)\" and \"([^\"]*)\" when it is shown$")]
    public void ThenDontForget(string a, string b, string c, string d) => _receipts.ThenDontForget(a, b, c, d);

    [When("^user confirms the receipt shows all of it$")]
    public void WhenConfirmReceipt() => _receipts.WhenConfirms();

    [Then("^the trip survey should ask \"Who paid for this trip\\?\" with \"Me\" and the recommend scale 0 to 10$")]
    public void ThenTripSurvey() => _receipts.ThenSurvey();

    [When("^user answers the trip survey$")]
    public void WhenAnswerTripSurvey() => _receipts.WhenAnswersSurvey();

    [Then("^\"Thanks for your receipt!\" should show \"([^\"]*)\", \"See receipts\", \"New\", \"Done\" and the account's forward address$")]
    public void ThenThanks(string pending) => _receipts.ThenThanks(pending);

    [When("^user taps \"(See receipts|New|Done)\" on Thanks$")]
    public void WhenThanksButton(string button) => _receipts.WhenThanksButton(button);

    [Then("^History should list only the new receipt, as pending$")]
    public void ThenOnlyReceiptPending() => _receipts.CheckOnlyReceiptPending();

    [When("^user opens the first receipt$")]
    public void WhenOpenFirstReceipt() => _receipts.WhenOpensFirst();

    [Then("^the receipt details should show \"([^\"]*)\"$")]
    public void ThenReceiptDetails(string text) => _receipts.ThenDetailsShow(text);

    // ATS (Mon-Fri 9:00-21:00 IST) can approve the receipt in the seconds between the pending list and the details (run
    // sanity_v14_1229bs: "Approved" ~15 s after the upload): both are a working upload.
    [Then("^the receipt details should show \"([^\"]*)\", or \"([^\"]*)\" when ATS already approved it$")]
    public void ThenReceiptDetailsOrApproved(string pending, string approved)
    {
        var shown = _receipts.ThenDetailsShowOneOf(pending, approved);
        if (shown == approved)
        {
            Console.WriteLine($"Receipt details: \"{approved}\" (ATS approved the receipt after the pending History list)");
            ScenarioEvidence.AttachScreen($"Receipt details: {approved} by ATS");
        }
    }

    // ---------- S07 Surveys (SurveysSteps) ----------

    [Given("^the sanity account's survey is on the Surveys list with \"Available \\((\\d+)\\)\" and (\\d+) tokens$")]
    public void GivenSurveyOnList(int count, int tokens)
    {
        if (Ios)
        {
            Assert.Ignore("NOT APPLICABLE: iOS has no Surveys build yet (user, 28/12/2026)");
        }

        var account = AccountOnHome();
        var assigned = _surveyAssign is null ? "not started (S05 did not run)" : RateLimit.KeepAliveWhile(_surveyAssign);
        Console.WriteLine($"Sanity survey: {assigned}");
        Require(assigned.StartsWith("assigned", StringComparison.Ordinal), () => $"The sanity survey was not assigned: {assigned}");
        Require(tokens == Survey.Tokens, () => $"The feature expects {tokens} tokens, the sanity assigns {Survey.Tokens}");
        StartFastReads(survey: true);
        _surveys.UseSanitySurvey(account.Email, account.Password, Survey, count);
    }

    [When("^user taps \"Begin\" on the Home survey card$")]
    public void WhenBegin() => _surveys.WhenTapsBegin();

    [Then("^the survey should open with its whole name as the title and its question, without the bottom bar$")]
    public void ThenSurveyOpens() => _surveys.ThenSurveyOpens();

    [When("^user answers the survey and taps CONTINUE$")]
    public void WhenAnswerSurvey() => _surveys.WhenAnswers();

    [Then(@"^""Survey completed!"" should say ""(.*)"" with the whole ""Scratch now"" and ""Continue"" \(stacked or side by side by the screen size\)$")]
    public void ThenSurveyCompleted(string message)
    {
        _surveys.ThenPopup(message);
        _surveyTaken = true;
    }

    [When("^user taps \"Continue\" on the popup$")]
    public void WhenContinue() => _surveys.WhenTapsContinue();

    [Then("^the Surveys list should show \"(.*)\" and \"(.*)\"$")]
    public void ThenSurveysList(string available, string completed) => _surveys.ThenPopupClosed(available, completed);

    [Then("^Home should show (\\d+) more tokens and (\\d+) more scratchcards?$")]
    public void ThenSurveyHome(int tokens, int cards) => _surveys.CheckHomeCounts(tokens, cards);

    private static void StartNotifications(string email)
    {
        if (_notificationSend is not null)
        {
            return;
        }

        _notificationRun = DateTime.Now.ToString("ddHHmmss");
        var (heading, message) = NotificationsSteps.LinkTemplates(_notificationRun);
        _notificationSend = Task.Run(async () =>
        {
            try
            {
                var results = await BulkLoadApi.SendNotificationsAsync(new[] { email }, heading, message, NotificationLinks.Select(l => l.Link));
                return results.All(r => r.SuccessfulUserCount == 1) ? "sent" : $"failed ({results.Count(r => r.SuccessfulUserCount != 1)} not sent)";
            }
            catch (Exception ex)
            {
                return $"failed: {ex.Message.Split('\n')[0]}";
            }
        });
    }

    // ---------- S08 Notifications (NotificationsSteps) ----------

    [Given("^the sanity account is on Home with its notifications sent$")]
    public void GivenNotificationsSent()
    {
        var account = AccountOnHome();
        var sentHere = Ios && _notificationSend is null;
        if (sentHere)
        {
            StartNotifications(account.Email);
        }

        var sent = _notificationSend is null ? "not started (S05 did not run)" : RateLimit.KeepAliveWhile(_notificationSend);
        Console.WriteLine($"Sanity notifications: {sent}");
        Require(sent == "sent", () => $"The sanity notifications were not sent: {sent}");
        if (sentHere)
        {
            // No tap while the push banners show at the top (they cover the Back button and a tap opens them).
            Thread.Sleep(8000);
        }

        StartFastReads();
        _notifications.UseSent(account.Email, account.Password, _notificationRun, NotificationLinks);
    }

    [When("^user opens another tab and comes back to Home$")]
    // Online, not Surveys: when S07 did not run to the end, the Surveys tab still shows its first-visit tutorial and the
    // bell was read on it (run sanity_v14_1230). S04 already opened Online, so it shows no intro.
    public void WhenTabAndBack()
    {
        _bellBefore = _notifications.BellAfterTabSwitch("Online");
        // The badge follows the server with a delay (user, 01/01/2027: refresh Home, open another page and come back;
        // iOS runs rr4 / fx1 / fx3: 0 right after the tab switch). Up to two more tries.
        for (var i = 0; i < 2 && (_bellBefore ?? 0) < SanityNotificationCount; i++)
        {
            PageFactory.Challenge().PullDown();
            _bellBefore = _notifications.BellAfterTabSwitch("Online");
        }
    }

    // The sanity sends two notifications in S05 (my_vouchers, see_vouchers).
    private const int SanityNotificationCount = 2;

    [Then("^the bell should count at least the (\\d+) new notifications$")]
    public void ThenBellAtLeast(int count) =>
        _checks.Check(_bellBefore >= count, () => $"The bell counts {_bellBefore?.ToString() ?? "nothing"}, expected at least {count} unread (evidence {Evidence("bell")})");

    [When("^user opens Notifications$")]
    public void WhenOpenNotifications() => _notifications.WhenOpen();

    [Then("^the new notifications should be listed with their heading, message and the unread icon$")]
    public void ThenNotificationsListed() => _notifications.CheckSentListed();

    [Then("^the survey notification \"(.*)\" should be listed on Android$")]
    public void ThenSurveyNotification(string heading)
    {
        if (Ios || !_surveyTaken)
        {
            Console.WriteLine(Ios ? "iOS: no survey, no survey notification" : "The survey of S07 did not complete: its notification is not checked");
            return;
        }

        _checks.Check(_notifications.IsListed(heading), () => $"Notifications does not list the survey notification \"{heading}\" (evidence {Evidence("survey_notification")})");
    }

    [Then("^each notification should open its screen and back should go to the screen in the table:$")]
    public void ThenNotificationLinks(Table table)
    {
        var account = RequireAccount();
        var links = table.Rows.Select(r => (r["Link"], r["Opens"], r["Back goes to"])).ToList();
        _checks.Check(links.Select(l => l.Item1).SequenceEqual(NotificationLinks.Select(l => l.Link)),
            "The S08 table lists other links than S05 sent (NotificationLinks in SanitySteps)");
        _notifications.UseSent(account.Email, account.Password, _notificationRun, links);
        _notifications.ThenLinks();
    }

    [When("^user goes back to Home, opens another tab and comes back to Home$")]
    public void WhenBackTabAndBack()
    {
        _notifications.WhenBackTabAndBack();
        var after = NotificationsSteps.SettledBell(PageFactory.Notifications().Read());
        _context["sanity_bell_after"] = after ?? 0;
        Console.WriteLine($"Bell after the list was opened: {after?.ToString() ?? "no count"}");
    }

    [Then("^the bell should count fewer unread notifications than before$")]
    public void ThenBellFewer()
    {
        var after = _context.TryGetValue("sanity_bell_after", out int a) ? a : 0;
        _checks.Check(after < (_bellBefore ?? 0), () => $"The bell counts {after} unread after the list was opened, {_bellBefore} before (evidence {Evidence("bell_after")})");
    }

    [Then("^the new notifications should show the read icon$")]
    public void ThenNotificationsRead() => _notifications.ThenRead();

    // ---------- S09 My Profile (DemographicsSteps) ----------

    [Given("the sanity account is on My Profile")]
    public void GivenOnMyProfile()
    {
        var account = RequireAccount();
        _profile.OpenMyProfileAs(account.Email, account.Password);
    }

    [Then("^My Profile should show the \"([^\"]+)\" banner$")]
    public void ThenBanner(string title) => _profile.ThenBannerOnly(title);

    [Then("^My Profile should show the \"([^\"]+)\" banner with (all five steps|the first step) ticked$")]
    public void ThenBannerTicked(string title, string ticked) => _profile.ThenBanner(title, ticked);

    [Then("^only Your details should be open and the other four sections should be locked$")]
    public void ThenOnlyYourDetailsOpen() => _profile.ThenOnlyYourDetailsOpen();

    [When("^user completes Your details$")]
    public void WhenCompleteYourDetails() => _profile.WhenCompleteYourDetails();

    [Then("^Household should be unlocked and Employment, Pets and Shopping details should still be locked$")]
    public void ThenHouseholdUnlocked() => _profile.ThenHouseholdUnlocked();

    [When("^user completes Household for the first time$")]
    public void WhenCompleteHousehold() => _profile.WhenCompleteHouseholdFirstTime();

    [Then("^Employment should be unlocked and Pets and Shopping details should still be locked$")]
    public void ThenEmploymentUnlocked() => _profile.ThenEmploymentUnlocked();

    [When("^user completes Employment for the first time$")]
    public void WhenCompleteEmployment() => _profile.WhenCompleteEmploymentFirstTime();

    [Then("^Pets should be unlocked and Shopping details should still be locked$")]
    public void ThenPetsUnlocked() => _profile.ThenPetsUnlocked();

    [When("^user completes Pets with no dogs and no cats$")]
    public void WhenCompletePets() => _profile.WhenCompletePetsFirstTime();

    [Then("^Shopping details should be unlocked$")]
    public void ThenShoppingUnlocked() => _profile.ThenShoppingUnlocked();

    [When("^user completes Shopping details for the first time$")]
    public void WhenCompleteShopping() => _profile.WhenCompleteShoppingFirstTime();

    [Then("^My Profile should show the five sections in order, each marked \"Completed\"$")]
    public void ThenSectionsCompleted() => _profile.ThenSectionsCompleted();

    // ---------- S10 Settings and Change email (SettingsSteps) ----------

    [Given("the sanity account is on settings screen")]
    public void GivenOnSettings()
    {
        var account = RequireAccount();
        AccountFlows.EnsureLoggedInAs(account.Email, account.Password);
        Require(AccountFlows.ReturnToHome(), () => "Home could not be reached to open settings");
        PageFactory.Home().OpenSettingsFromHome();
        Require(PageFactory.Settings().IsDisplayed(12), () => $"Settings was not displayed (evidence {Evidence("settings")})");
    }

    [Then("settings screen should display expected UI content")]
    public void ThenSettingsUi() => _settings.ThenSettingsUi();

    [Then("Apple login option should be visible and tappable on iOS and absent on Android")]
    public void ThenAppleOption() => _settings.ThenAppleOption();

    [Then("the Facebook option should open the Facebook login and cancelling it should return to settings")]
    public void ThenFacebookOption()
    {
        var settings = PageFactory.Settings();
        Require(settings.TapOption(SettingsOption.Facebook), () => "Settings has no Facebook option");
        _checks.Check(settings.IsFacebookFlowShown(), () => $"The Facebook option did not open the Facebook login (evidence {settings.SaveEvidence("sanity_facebook")})");
        settings.CancelFacebook();
        if (!settings.IsDisplayed(8))
        {
            // A Facebook app that is logged in and already allowed Shoppix continues on its own (no Cancel to tap); the
            // server then refuses its Facebook identity, linked to another test account (run sanity_and_1812).
            var alerts = PageFactory.ChangePassword();
            if (alerts.PageSourceText().Contains("already linked to a Shoppix account", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Facebook app continued on its own; Shoppix said the Facebook account is already linked (OK).");
                alerts.DismissAlert(2);
                if (settings.IsDisplayed(5))
                {
                    return;
                }
            }

            _checks.Fail($"Cancelling the Facebook login did not return to settings (evidence {settings.SaveEvidence("sanity_facebook_back")})");
            GivenOnSettings();
        }
    }

    [When("user changes email to a new address with the current password")]
    public void WhenChangeEmail()
    {
        var settings = PageFactory.Settings();
        if (settings.IsDisplayed(1) && settings.TapOption(SettingsOption.ChangeEmail))
        {
            PageFactory.ChangeEmail().IsDisplayed(12);
        }

        _settings.WhenChangeEmailWithCurrentPassword();
    }

    [Then("change email success should be displayed")]
    public void ThenChangeEmailSuccess() => _settings.ThenChangeEmailSuccess();

    // ---------- S11 Login and password (SettingsSteps) ----------

    [Given("the sanity account changed its email")]
    public void GivenEmailChanged()
    {
        var account = RequireAccount();
        _checks.Check(!account.Email.Equals(_referralEmail.Length > 0 ? _referralEmail : "-", StringComparison.OrdinalIgnoreCase),
            "The sanity account still has its registration email: S10 did not change it");
    }

    [When("user requests a password reset email")]
    public void WhenRequestReset()
    {
        RequestBudget.ForgotPassword.WaitForRoom("the sanity password reset");
        _settings.WhenRequestPasswordReset();
        RequestBudget.ForgotPassword.Note();
    }

    [When("user logs in with the emailed temporary password")]
    public void WhenLoginTemporary() => _settings.WhenLoginWithTemporaryPassword();

    [When(@"user changes password from the temporary password to ""(.*)""")]
    public void WhenChangeFromTemporary(string password) => _settings.WhenChangeFromTemporaryPassword(password);

    [Then(@"user should be signed out and only ""(.*)"" should log in")]
    public void ThenOnlyNewPassword(string password) => _settings.ThenSignedOutAndOnlyNewPasswordLogsIn(password);

    // ---------- S12 Deactivate (SettingsSteps) ----------

    [Given("the sanity account is on deactivate account screen")]
    public void GivenOnDeactivate()
    {
        var account = RequireAccount();
        AccountFlows.EnsureLoggedInAs(account.Email, account.Password);
        // The balance right before deactivating (S03's prize and S07's survey tokens included); S03's when Home shows none.
        var home = R.WaitFor(s => R.HomeBalance(s) is not null, 10) ?? R.Read();
        _context[SettingsSteps.TokenBalanceKey] = R.HomeBalance(home) ?? _balanceAfterScratch;
        AccountFlows.OpenDeactivateAccount();
    }

    [When("user deactivates the account with the current password")]
    public void WhenDeactivate() => _settings.WhenDeactivateWithCurrentPassword();

    [Then("user should be logged out to the login screen")]
    public void ThenLoggedOutAfterDeactivate() => _settings.ThenLoggedOutAfterDeactivate();

    [When("user logs in with the deactivated account")]
    public void WhenLoginDeactivated() => _settings.WhenLoginDeactivated();

    [Then("reactivate screen should be displayed")]
    public void ThenReactivateShown() => _settings.ThenReactivateStillDisplayed();

    [When("user ticks the terms checkbox and taps Reactivate")]
    public void WhenReactivate() => _settings.WhenTickTermsAndReactivate();

    [Then("user should be logged in on the home screen")]
    public void ThenHomeAfterReactivate() => _settings.ThenLoggedInAfterReactivate();

    // ---------- S13 Delete (SettingsSteps) ----------

    [Given("the sanity account is on delete account screen")]
    public void GivenOnDelete()
    {
        var account = RequireAccount();
        AccountFlows.EnsureLoggedInAs(account.Email, account.Password);
        AccountFlows.OpenDeleteAccount();
    }

    [When("user deletes the account with the current password")]
    public void WhenDelete() => _settings.WhenDeleteWithCurrentPassword();

    [Then("user should be logged out to the welcome screen and the sanity account is gone")]
    public void ThenDeleted()
    {
        var screen = AccountFlows.WaitForLoggedOutScreenName(25);
        Require(screen is not null, () => $"The app did not log out after deleting the account (evidence {Evidence("delete")})");
        _accountDeleted = true;
        Console.WriteLine($"Sanity account deleted: {_account!.Email}");
        _checks.Check(screen == "Welcome", $"After deleting the account the {screen} screen is shown instead of the welcome screen");
    }

    [When("user logs in with the deleted account")]
    public void WhenLoginDeleted() => _settings.WhenLoginDeletedAccount();

    [Then("login should be rejected as invalid credentials")]
    public void ThenDeletedRejected() => _settings.ThenDeletedLoginRejected();

    // ---------- S14-S15 Existing user ----------

    [Given("the rewards account is on the menu")]
    public void GivenRewardsOnMenu()
    {
        var (email, password) = RewardsAccount;
        _menu.UseAccount(email, password);
        if (Menu.IsDisplayed(1))
        {
            return;
        }

        AccountFlows.EnsureLoggedInAs(email, password);
        Require(AccountFlows.ReturnToHome(), () => "Home could not be reached to open the menu");
        PageFactory.Home().OpenMenuFromHome();
        Require(Menu.IsDisplayed(12), () => $"The menu was not displayed (evidence {Evidence("menu")})");
    }

    [Then("menu should show every option and toggle in order with their descriptions")]
    public void ThenMenuContent() => _menu.ThenMenuContent();

    [Then("app version should be shown below Sign Out")]
    public void ThenAppVersion()
    {
        Console.WriteLine($"SANITY_APP_VERSION: {Menu.VersionText()}");
        _menu.ThenAppVersion();
    }

    [When("user opens How-To from Tutorials")]
    public void WhenOpenHowTo() => _menu.WhenOpenHowTo();

    [Then("How-To should list every guide")]
    public void ThenHowToGuides() => _menu.ThenHowToGuides();

    [Then("back from How-To should return to the menu")]
    public void ThenBackFromHowTo()
    {
        var tutorials = PageFactory.Tutorials();
        TryTap(tutorials.TapBack);
        if (tutorials.IsTutorialsDisplayed(8))
        {
            TryTap(tutorials.TapBack);
        }

        CheckBackOnMenu("Back from How-To");
    }

    [When(@"^user opens ""(.+)"" from the menu$")]
    public void WhenOpenFromMenu(string row) => _menu.WhenOpenFromMenu(row);

    [Then(@"^""(.+)"" should open inside the app with its heading and current version$")]
    public void ThenLegalPage(string row) => _menu.ThenLegalPage(row);

    [Then(@"^back from ""(.+)"" should return to the menu$")]
    public void ThenBackFromLegal(string row)
    {
        _menu.ExcludeInvisibleElements();
        TryTap(PageFactory.Legal(LegalPage.FromMenuRow(row)).TapBack);
        CheckBackOnMenu($"Back from {row}");
    }

    private static void TryTap(Action tap)
    {
        try
        {
            tap();
        }
        catch (OpenQA.Selenium.WebDriverException)
        {
            // the screen check that follows records where the user is
        }
    }

    private void CheckBackOnMenu(string context)
    {
        if (Menu.IsDisplayed(8))
        {
            return;
        }

        _checks.Fail($"{context}: the menu was not displayed (evidence {Menu.SaveEvidence("sanity_menu_not_back")})");
        GivenRewardsOnMenu();
    }

    [Given("^the rewards account is on the £5 Amazon.co.uk voucher of the Store$")]
    public void GivenOnVoucher()
    {
        if (_tokenTopUp is { } topUp)
        {
            Console.WriteLine($"Background token top-up of the rewards account: {RateLimit.KeepAliveWhile(topUp)}");
        }

        _rewards.GivenOnVoucher("rewards", "£5", "Amazon.co.uk");
    }

    [When("user redeems the voucher")]
    public void WhenRedeem() => _rewards.WhenRedeem();

    [Then("^\"Your redemption was successful! 🎉\" and \"Check your email to claim your voucher.\" should be shown with \"View voucher\"$")]
    public void ThenRedeemSuccess() => _rewards.ThenRedeemSuccess();

    [Then("^Vouchers should show \"£5\", \"Amazon.co.uk\" and today's redemption date at the top$")]
    public void ThenNewVoucher() => _rewards.ThenNewVoucherOnTop();

    [Then("^Tokens history should have a new top entry \"Award Redeemed\" \"Amazon.co.uk\" of \"-3200 tokens\" dated today$")]
    public void ThenRedeemEntry() => _rewards.ThenRedeemEntry();

    // ---------- S16 Passive (PassiveSteps) ----------

    [Given("^the passive account is on Home$")]
    public void GivenPassiveOnHome()
    {
        StartFastReads();
        // Another account (rewards, S15) is logged in deep in Rewards: a relaunch opens Home at once (run sanity_v14_1229b:
        // 7 backs, ~8 s) before the account switch.
        if (!string.Equals(AccountFlows.LoggedInEmail, PassiveData.Load().Account.Email, StringComparison.OrdinalIgnoreCase))
        {
            StepHelpers.SoftRelaunchApp();
            AccountFlows.ReturnToHomeAfterRelaunch();
        }

        _passive.LoginWithoutMails();
    }

    [When("^user taps the passive banner$")]
    public void WhenTapPassiveBanner() => _passive.WhenTapBanner();

    [Then("^the passive landing should show \"([^\"]*)\", its text, Gmail, Outlook/Hotmail and Yahoo$")]
    public void ThenPassiveLanding(string title) => _passive.ThenLandingParts(title);

    [Then("^the passive landing should list the account's scan inbox$")]
    public void ThenScanInbox() => _passive.CheckScanInboxListed();

    [Then("^the passive landing should end with \"([^\"]*)\" and the account's forward address$")]
    public void ThenPassiveForward(string prefix) => _passive.ThenForwardLink(prefix);

    [When("^user taps Info on the passive landing$")]
    public void WhenPassiveInfo() => _passive.WhenTapInfo();

    [Then("^the tutorial should show \"([^\"]*)\", \"([^\"]*)\" and its steps:$")]
    public void ThenPassiveTutorial(string title, string headline, Table table) => _passive.ThenTutorial(title, headline, table);

    [When("^user goes back on the passive flow$")]
    public void WhenPassiveBack() => _passive.WhenBack();

    [Then("^the passive landing should be shown$")]
    public void ThenPassiveLandingShown() => _passive.ThenLandingShown();

    // ---------- S18 Online and Nulink (OnlineSteps) ----------

    [Given("^the online account is on the Online tab with Marks & Spencer not connected$")]
    public void GivenOnlineTab()
    {
        try
        {
            // From the passive landing of S16 (the Online flow does not know its screens).
            PassiveSteps.BackToHome();
        }
        catch (Exception)
        {
            // the Online login finds its way from wherever the app is
        }

        StartFastReads();
        // Locked before the state check: a leftover connection of a parallel run must not be disconnected under it.
        AcquireOnlineLock();
        _online.GivenMsNotConnected();
    }

    [Then("^the Online tab should show its title, \"Get even more tokens\", its text and the account's forward address$")]
    public void ThenOnlineTop()
    {
        _online.ReadTop();
        _online.ThenOnlineTop();
    }

    [Then("^the Online tab should show \"\\+25\" \"Tokens per receipt\" and \"\\+5\" \"Same-day bonus\"$")]
    public void ThenOnlineBonuses() => _online.ThenBonuses();

    [When("^user connects Marks & Spencer with the M&S login$")]
    public void WhenConnectMs()
    {
        _msConnectStarted = true;
        _online.WhenConnectReal();
    }

    [Then("^the Marks & Spencer page should say the connection is in progress and may take up to 24 hours$")]
    public void ThenMsInProgress() => _online.ThenInProgressPage();

    [Then("^the Online tab should list Marks & Spencer under \"In progress\"$")]
    public void ThenMsListInProgress() => _online.ThenListInProgress();

    [When("^user taps Info on the Online tab$")]
    public void WhenOnlineInfo() => _online.WhenInfo();

    [Then("^the \"Email receipts\" tab should show \"Send your email receipts\", \"Unlock even more tokens!\" and 3 steps with the forward address$")]
    public void ThenOnlineInfoEmail() => _online.ThenInfoEmail();

    [When("^user goes back on the Online flow$")]
    public void WhenOnlineBack() => _online.WhenBack();

    [Then("^the stage DB should show Marks & Spencer connected within 3 minutes$")]
    public void ThenMsConnected() => _online.ThenDbConnected();

    [Then("^the Online tab should list Marks & Spencer under \"Active\" with \"View\"$")]
    public void ThenMsListActive() => _online.ThenListActive();

    [When("^user opens Marks & Spencer with \"View\" and taps \"Disconnect account\"$")]
    public void WhenOpenMsDisconnect() => _online.WhenOpenDisconnect();

    [Then("^\"Are you sure you want to disconnect\\?\" should list what disconnecting means with \"Cancel\" and \"Disconnect\"$")]
    public void ThenMsDisconnectDialog() => _online.ThenDisconnectDialog();

    [When("^user taps \"Disconnect account\" and confirms with \"Disconnect\"$")]
    public void WhenMsDisconnect() => _online.WhenDisconnect();

    [Then("^the Marks & Spencer page should show \"Account disconnected\", \"We'll miss you!\", its text and \"Accept & Connect\"$")]
    public void ThenMsDisconnectedPage() => _online.ThenDisconnectedPage();

    [Then("^the stage DB should show the Marks & Spencer connection disconnected$")]
    public void ThenMsDbDisconnected()
    {
        _online.ThenDbDisconnected();
        _msConnectStarted = false;
    }

    [Then("^the Online tab should list Marks & Spencer under \"Disconnected\" with \"Reconnect\"$")]
    public void ThenMsListDisconnected() => _online.ThenListDisconnected();

    // ---------- S19 Waiting list ----------

    /// <summary>The account the flow ended with (the online account); the rewards account when the app is logged out.</summary>
    [Given("^a user is logged in$")]
    public void GivenAnyUserLoggedIn()
    {
        if (AccountFlows.LoggedInEmail is not null)
        {
            try
            {
                // S18 ends on the Online tab, a tab without a back.
                OnlineSteps.BackToHome();
            }
            catch (Exception)
            {
                // checked below
            }

            if (AccountFlows.ReturnToHome())
            {
                return;
            }
        }

        var (email, password) = RewardsAccount;
        AccountFlows.EnsureLoggedInAs(email, password);
    }

    /// <summary>
    /// Signs out and stays on the logged-out screen the app shows (welcome or login). Not walked to Welcome: on BrowserStack
    /// Samsung login is the root screen after a sign out and Android back closes the app (runs sanity_andbs2/3).
    /// </summary>
    [When("user signs out")]
    public void WhenSignOut()
    {
        if (!AccountFlows.TryReachLoginScreen())
        {
            AccountFlows.WaitForLoggedOutScreen(30);
        }
    }

    [Then("the logged out screen should be displayed")]
    public void ThenLoggedOut() =>
        _checks.Check(AccountFlows.WaitForLoggedOutScreen(5), () => $"Signing out did not show the welcome or login screen (evidence {Evidence("signout")})");

    [When("user submits a valid waiting list form")]
    public void WhenSubmitWaitingList()
    {
        Require(WaitingList.IsWaitingListVisible(10), () => $"Sign up did not open the waiting list (evidence {WaitingList.SaveEvidence("sanity_waitlist")})");
        RequestBudget.Waitlist.WaitForRoom("the sanity waiting list form");
        var page = WaitingList;
        page.FillValidForm($"autowl_sanity_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}@test.com", WaitlistPostcode);
        AccountFlows.SubmitOutlastingWaitlistLimit(t => page.IsSuccessAlertVisible(t), page.TapContinue);
        RequestBudget.Waitlist.Note();
    }

    [Then("the waiting list success alert should be displayed")]
    public void ThenWaitlistSuccess() =>
        Require(WaitingList.IsSuccessAlertVisible(25), () => $"The waiting list success alert was not shown (evidence {WaitingList.SaveEvidence("sanity_waitlist_success")})");

    [When("user taps Done on the waiting list success alert")]
    public void WhenTapDone() => WaitingList.TapDone();

    [Then("the logged out screen should be displayed again")]
    public void ThenLoggedOutAgain() =>
        _checks.Check(AccountFlows.WaitForLoggedOutScreen(12), () => $"Done did not return to the welcome or login screen (evidence {Welcome.SaveEvidence("sanity_waitlist_done")})");
}
