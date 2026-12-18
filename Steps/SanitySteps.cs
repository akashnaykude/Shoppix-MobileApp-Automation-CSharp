using System.Diagnostics;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.ManageShoppix;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Pages.Rewards;
using Shoppix.MobileApp.Automation.Steps.Demographics;
using Shoppix.MobileApp.Automation.Steps.Rewards;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>
/// Sanity (Features/Sanity/Sanity.feature): one flow through every main area. The checks of each area are the regression
/// step methods (Settings, Rewards, Menu, My Profile steps are injected and called directly, their hooks stay out of scope);
/// this class adds the flow: the accounts carried from scenario to scenario, BLOCKED reporting and the background token top-up.
/// </summary>
[Binding]
[Scope(Tag = "sanity")]
public sealed class SanitySteps
{
    private const string WaitlistPostcode = "SW1A 1AA";
    private const int RedeemCost = 3200;

    // Carried between scenarios (Reqnroll creates the step classes per scenario).
    private static FreshAccount? _account;
    private static bool _accountDeleted;
    private static string _blockedReason = "S01 did not run";
    private static int? _balanceAfterScratch;
    private static Task<string>? _tokenTopUp;
    private static string _referralEmail = "";

    private readonly ScenarioContext _context;
    private readonly SoftChecks _checks;
    private readonly SettingsSteps _settings;
    private readonly RewardsSteps _rewards;
    private readonly DemographicsSteps _profile;
    private readonly MenuSteps _menu;

    public SanitySteps(ScenarioContext context, SoftChecks checks, SettingsSteps settings, RewardsSteps rewards,
        DemographicsSteps profile, MenuSteps menu)
    {
        _context = context;
        _checks = checks;
        _settings = settings;
        _rewards = rewards;
        _profile = profile;
        _menu = menu;
    }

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

    /// <summary>The sanity account for S02-S08; without it those scenarios are BLOCKED (skipped with the reason).</summary>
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

    // ---------- Hooks ----------

    /// <summary>
    /// Starts giving the rewards account back the tokens S11 spends (Manage Shoppix, ~10-60 s) while the UI runs S01-S08.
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

    /// <summary>A sanity account that was not deleted by S08 (e.g. a failed step) is deleted at the end of the feature.</summary>
    [AfterFeature]
    public static void DeleteLeftoverAccount()
    {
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
            return;
        }

        // Signed out onto login: its Sign up link opens the same waiting list.
        if (PageFactory.Login().IsLoginScreenVisible(2))
        {
            PageFactory.Login().TapSignUp();
            return;
        }

        AccountFlows.EnsureWelcomeScreen();
        Welcome.TapEmailRegistrationIcon();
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
        var account = RequireAccount();
        AccountFlows.EnsureLoggedInAs(account.Email, account.Password);
        _rewards.UseAccount(account.Email, account.Password);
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

    // ---------- S04 My Profile (DemographicsSteps) ----------

    [Given("the sanity account is on My Profile")]
    public void GivenOnMyProfile()
    {
        var account = RequireAccount();
        _profile.OpenMyProfileAs(account.Email, account.Password);
    }

    [Given("^user opens My Profile with the rewards account$")]
    [When("^user opens My Profile with the rewards account$")]
    public void WhenOpenMyProfileRewards()
    {
        var (email, password) = RewardsAccount;
        _profile.OpenMyProfileAs(email, password);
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

    [Then("^My Profile should show the five sections in order, each marked \"Completed\"$")]
    public void ThenSectionsCompleted() => _profile.ThenSectionsCompleted();

    // ---------- S05 Settings and Change email (SettingsSteps) ----------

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

    // ---------- S06 Login and password (SettingsSteps) ----------

    [Given("the sanity account changed its email")]
    public void GivenEmailChanged()
    {
        var account = RequireAccount();
        _checks.Check(!account.Email.Equals(_referralEmail.Length > 0 ? _referralEmail : "-", StringComparison.OrdinalIgnoreCase),
            "The sanity account still has its registration email: S05 did not change it");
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

    // ---------- S07 Deactivate (SettingsSteps) ----------

    [Given("the sanity account is on deactivate account screen")]
    public void GivenOnDeactivate()
    {
        var account = RequireAccount();
        AccountFlows.EnsureLoggedInAs(account.Email, account.Password);
        // When S03 did not finish, the balance is read on Home here so S07 still checks its own feature.
        _context[SettingsSteps.TokenBalanceKey] = _balanceAfterScratch ?? R.HomeBalance(R.Read());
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

    // ---------- S08 Delete (SettingsSteps) ----------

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

    // ---------- S09-S12 Existing user ----------

    [Given("user logs in with the rewards account")]
    public void GivenLoginRewards()
    {
        var (email, password) = RewardsAccount;
        AccountFlows.EnsureLoggedInAs(email, password);
    }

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

    [Given("the rewards account is logged in")]
    public void GivenRewardsLoggedIn() => GivenLoginRewards();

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
        page.TapContinue();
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
