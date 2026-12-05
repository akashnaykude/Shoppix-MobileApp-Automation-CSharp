using System.Diagnostics;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>Port of Steps/Registration_steps.py (scoped to the Registration feature).</summary>
[Binding]
[Scope(Feature = "Registration screen")]
public sealed class RegistrationSteps
{
    private const string CreatePassword = "Test@123";
    private const string WeakPassword = "weak";
    private const string InvalidEmail = "invalid-email";

    private const string RegistrationSkippedMessage =
        "Registration.feature scenarios were skipped because Waiting list is enabled in manage shoppix for this " +
        "environment or check Threshold of Live Buyers in manage shoppix.";

    // Session-scoped environment classification: "waitlist" | "registration".
    private static string? _envMode;

    private readonly ScenarioContext _context;

    public RegistrationSteps(ScenarioContext context) => _context = context;

    private RegistrationPage Registration => PageFactory.Registration();

    private static string UniqueEmail() => $"autoreg_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}@test.com";

    private string ClassifyScreen()
    {
        string src;
        try
        {
            src = (Driver.PageSource ?? "").ToLowerInvariant();
        }
        catch
        {
            return "unknown";
        }

        if (src.Contains("enter your postcode") || src.Contains("thank you for your interest"))
        {
            return "waitlist";
        }

        if (src.Contains("confirm password") || src.Contains("confirm your password")
            || src.Contains("create your password") || src.Contains("welcome to shoppix"))
        {
            return "registration";
        }

        return "unknown";
    }

    private string PollClassify(double timeout = 6.0)
    {
        var sw = Stopwatch.StartNew();
        var mode = "unknown";
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            mode = ClassifyScreen();
            if (mode != "unknown")
            {
                return mode;
            }

            Thread.Sleep(400);
        }

        return mode;
    }

    private string QuickScreenState()
    {
        string src;
        try
        {
            src = (Driver.PageSource ?? "").ToLowerInvariant();
        }
        catch
        {
            return "unknown";
        }

        if (src.Contains("welcome back!") || src.Contains("enter your email"))
        {
            return "login";
        }

        if (src.Contains("let's get started") || src.Contains("lets get started") || src.Contains("let\u2019s get started"))
        {
            return "welcome";
        }

        if (src.Contains("menu_action_setting") || src.Contains("img_header"))
        {
            return "home";
        }

        if (src.Contains("confirm password") || src.Contains("confirm your password")
            || src.Contains("create your password") || src.Contains("welcome to shoppix"))
        {
            return "registration";
        }

        if (src.Contains("terms and conditions") || src.Contains("privacy policy"))
        {
            return "legal";
        }

        return "unknown";
    }

    private RegistrationPage EnsureRegistrationScreen()
    {
        var page = Registration;

        if (_envMode == "waitlist")
        {
            Assert.Ignore(RegistrationSkippedMessage);
        }

        bool SettleOnRegistration()
        {
            page.RestoreRegistrationTop(4);
            return page.IsRegistrationScreenVisible(3);
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var mode = ClassifyScreen();

            if (mode == "waitlist")
            {
                _envMode = "waitlist";
                Assert.Ignore(RegistrationSkippedMessage);
            }

            if (mode == "registration" && SettleOnRegistration())
            {
                _envMode = "registration";
                return page;
            }

            var state = QuickScreenState();
            if (state == "legal")
            {
                SafeBack();
            }
            else if (state == "home")
            {
                PageFactory.Home().LogoutFromMenu();
            }
            else if (state == "login")
            {
                try
                {
                    PageFactory.Login().TapSignUp();
                }
                catch
                {
                    SafeBack();
                    if (PageFactory.Welcome().IsWelcomeVisible(2))
                    {
                        PageFactory.Welcome().TapEmailRegistrationIcon();
                    }
                }
            }
            else if (state == "welcome")
            {
                PageFactory.Welcome().TapEmailRegistrationIcon();
            }
            else if (state != "registration")
            {
                SafeBack();
                if (PageFactory.Welcome().IsWelcomeVisible(2))
                {
                    PageFactory.Welcome().TapEmailRegistrationIcon();
                }
            }

            var resolved = PollClassify(5);
            if (resolved == "waitlist")
            {
                _envMode = "waitlist";
                Assert.Ignore(RegistrationSkippedMessage);
            }

            if (resolved == "registration" && SettleOnRegistration())
            {
                _envMode = "registration";
                return page;
            }

            if (attempt == 2)
            {
                SoftRelaunchApp();
                if (PageFactory.Welcome().IsWelcomeVisible(6))
                {
                    PageFactory.Welcome().TapEmailRegistrationIcon();
                }

                if (PollClassify(6) == "waitlist")
                {
                    _envMode = "waitlist";
                    Assert.Ignore(RegistrationSkippedMessage);
                }
            }
        }

        if (SettleOnRegistration())
        {
            _envMode = "registration";
            return page;
        }

        Assert.That(page.IsRegistrationScreenVisible(6), Is.True, "Registration screen was not visible");
        _envMode = "registration";
        return page;
    }

    private bool ToggleUntil(RegistrationPage page, string field, bool expectedVisible, string password, int taps = 2)
    {
        for (var i = 0; i < taps; i++)
        {
            if (field == "create")
            {
                page.TapCreatePasswordToggle();
                if (expectedVisible && page.WaitUntilCreatePasswordVisibleAs(password, 1.5))
                {
                    return true;
                }

                if (!expectedVisible && page.WaitUntilCreatePasswordHiddenFrom(password, 1.5))
                {
                    return true;
                }
            }
            else
            {
                page.TapConfirmPasswordToggle();
                if (expectedVisible && page.WaitUntilConfirmPasswordVisibleAs(password, 1.5))
                {
                    return true;
                }

                if (!expectedVisible && page.WaitUntilConfirmPasswordHiddenFrom(password, 1.5))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void AssertRegistrationSuccessAndCleanup()
    {
        var home = PageFactory.Home();
        var state = home.WaitForPostRegistrationState(40);

        if (state == "rate_limited")
        {
            home.DismissOopsIfPresent(2);
            Assert.Ignore("Registration throttled by backend: Too many requests. Please try again later.");
        }

        if (state == "tutorial")
        {
            Assert.That(home.SkipTutorialIfPresent(30), Is.True, "Tutorial skip did not reach home screen");
        }
        else if (state == "home")
        {
            // already home
        }
        else
        {
            Assert.Fail($"Registration did not reach tutorial/home. Observed state: {state}");
        }

        // Delete the newly registered account (Settings -> Delete account -> password -> confirm),
        // which also logs out back to the welcome screen for the next scenario.
        Assert.That(
            home.CleanupNewlyRegisteredAccount(CurrentCreatePassword()),
            Is.True,
            "Registration succeeded but cleanup (delete account) failed");
    }

    private string CurrentCreatePassword() => _context.TryGetValue("current_create_password", out string value) ? value : CreatePassword;

    [Given("user is on registration screen")]
    public void GivenUserOnRegistrationScreen()
    {
        var page = EnsureRegistrationScreen();
        page.ResetForm();
    }

    [Then("registration screen should display expected UI content")]
    public void ThenRegistrationDisplaysExpectedContent()
    {
        var page = Registration;
        Assert.Multiple(() =>
        {
            Assert.That(page.IsRegistrationScreenVisible(6), Is.True, "Registration screen did not load");
            Assert.That(page.IsLogoVisible(), Is.True, "App logo not visible on registration screen");
            Assert.That(page.IsHeadingVisible(), Is.True, "Welcome heading not visible on registration screen");
            Assert.That(page.IsSubtitleVisible(), Is.True, "Subtitle not visible on registration screen");
            Assert.That(page.IsBackButtonVisible(), Is.True, "Back button not visible on registration screen");
            Assert.That(page.IsEmailLabelVisible(), Is.True, "Email field label not visible");
            Assert.That(page.IsEmailPlaceholderVisible(), Is.True, "Email placeholder not visible");
            Assert.That(page.IsCreatePasswordLabelVisible(), Is.True, "Create password label not visible");
            Assert.That(page.IsCreatePasswordPlaceholderVisible(), Is.True, "Create password placeholder not visible");
            Assert.That(page.IsConfirmPasswordLabelVisible(), Is.True, "Confirm password label not visible");
            Assert.That(page.IsConfirmPasswordPlaceholderVisible(), Is.True, "Confirm password placeholder not visible");
            Assert.That(page.IsReferralLabelVisible(), Is.True, "Referral code label not visible");
            Assert.That(page.IsReferralPlaceholderVisible(), Is.True, "Referral code placeholder not visible");
            Assert.That(page.IsAgeCheckboxVisible(), Is.True, "Age confirmation checkbox not visible");
            Assert.That(page.IsTermsAndConditionsTextVisible(), Is.True, "Terms and Conditions text not visible");
            Assert.That(page.IsPrivacyPolicyTextVisible(), Is.True, "Privacy Policy text not visible");
            Assert.That(page.IsContinueButtonVisible(), Is.True, "Continue button not visible");
            Assert.That(page.IsSocialRegistrationTextVisible(), Is.True, "Social registration section text not visible");
            Assert.That(page.IsFacebookRegistrationVisible(), Is.True, "Facebook registration button not visible");
        });
    }

    [When("user enters valid email address")]
    public void WhenEnterValidEmail()
    {
        var email = UniqueEmail();
        Registration.EnterEmail(email);
        _context["registration_email"] = email;
    }

    [Then("email input should show entered value")]
    public void ThenEmailShowsValue()
    {
        var page = Registration;
        var expected = _context.TryGetValue("registration_email", out string value) ? value : "";
        var actual = page.GetEmailValue().Trim().ToLowerInvariant();
        if (expected.Length > 0)
        {
            Assert.That(actual, Is.EqualTo(expected.Trim().ToLowerInvariant()), "Entered email value not reflected");
        }
        else
        {
            Assert.That(actual, Does.Contain("@"), "Entered email value was not retained");
        }
    }

    [When("user enters invalid email address")]
    public void WhenEnterInvalidEmail() => Registration.EnterEmail(InvalidEmail);

    [Then("email format validation message should be displayed")]
    public void ThenEmailFormatValidation() => Assert.That(Registration.IsEmailFormatErrorVisible(), Is.True, "Email format validation message not displayed");

    [When("user leaves email field empty")]
    public void WhenLeaveEmailEmpty() => Registration.EnterEmail("");

    [Then("email required validation message should be displayed")]
    public void ThenEmailRequiredValidation() => Assert.That(Registration.IsEmailRequiredErrorVisible(), Is.True, "Email required validation not displayed");

    [When("user enters create password")]
    public void WhenEnterCreatePassword()
    {
        Registration.EnterCreatePassword(CreatePassword);
        _context["current_create_password"] = CreatePassword;
    }

    [Then("create password input should show masked value")]
    public void ThenCreatePasswordMasked() => Assert.That(Registration.IsCreatePasswordMasked(), Is.True, "Create password was not masked");

    [Then("create password should be hidden by default")]
    public void ThenCreatePasswordHiddenByDefault() => Assert.That(Registration.IsCreatePasswordMasked(), Is.True, "Create password is not hidden by default");

    [When("user taps create password visibility toggle icon")]
    public void WhenTapCreatePasswordToggle()
    {
        var page = Registration;
        var togglePassword = _context.TryGetValue("create_toggle_password", out string value) ? value : CreatePassword;
        if (page.GetEmailValue().Length == 0)
        {
            page.EnterEmail(UniqueEmail());
        }

        page.EnterCreatePassword(togglePassword);
        _context["create_toggle_password"] = togglePassword;
        Assert.That(ToggleUntil(page, "create", true, togglePassword), Is.True, "Unable to toggle create password visibility ON");
    }

    [Then("create password should be visible")]
    public void ThenCreatePasswordVisible()
    {
        var pwd = _context.TryGetValue("create_toggle_password", out string value) ? value : CreatePassword;
        Assert.That(Registration.WaitUntilCreatePasswordVisibleAs(pwd, 2), Is.True, "Create password did not become visible");
    }

    [When("user taps create password visibility toggle icon again")]
    public void WhenTapCreatePasswordToggleAgain()
    {
        var page = Registration;
        var pwd = _context.TryGetValue("create_toggle_password", out string value) ? value : CreatePassword;
        Assert.That(ToggleUntil(page, "create", false, pwd), Is.True, "Unable to toggle create password visibility OFF");
    }

    [Then("create password should be hidden")]
    public void ThenCreatePasswordHidden()
    {
        var pwd = _context.TryGetValue("create_toggle_password", out string value) ? value : CreatePassword;
        Assert.That(Registration.WaitUntilCreatePasswordHiddenFrom(pwd, 2), Is.True, "Create password did not become hidden");
    }

    [When("user enters weak create password")]
    public void WhenEnterWeakCreatePassword()
    {
        Registration.EnterCreatePassword(WeakPassword);
        _context["current_create_password"] = WeakPassword;
    }

    [Then("password strength validation message should be displayed")]
    public void ThenPasswordStrengthValidation() => Assert.That(Registration.IsPasswordStrengthErrorVisible(), Is.True, "Password strength validation was not displayed");

    [When("user leaves create password field empty")]
    public void WhenLeaveCreatePasswordEmpty()
    {
        Registration.EnterCreatePassword("");
        _context["current_create_password"] = "";
    }

    [Then("create password required validation message should be displayed")]
    public void ThenCreatePasswordRequiredValidation() => Assert.That(Registration.IsCreatePasswordRequiredErrorVisible(), Is.True, "Create password required validation not displayed");

    [When("user enters confirm password")]
    public void WhenEnterConfirmPassword() => Registration.EnterConfirmPassword(CurrentCreatePassword());

    [Then("confirm password input should show masked value")]
    public void ThenConfirmPasswordMasked() => Assert.That(Registration.IsConfirmPasswordMasked(), Is.True, "Confirm password was not masked");

    [Then("confirm password should be hidden by default")]
    public void ThenConfirmPasswordHiddenByDefault() => Assert.That(Registration.IsConfirmPasswordMasked(), Is.True, "Confirm password is not hidden by default");

    [When("user taps confirm password visibility toggle icon")]
    public void WhenTapConfirmPasswordToggle()
    {
        var page = Registration;
        var togglePassword = _context.TryGetValue("confirm_toggle_password", out string value) ? value : CreatePassword;
        page.EnterConfirmPassword(togglePassword);
        _context["confirm_toggle_password"] = togglePassword;
        Assert.That(ToggleUntil(page, "confirm", true, togglePassword), Is.True, "Unable to toggle confirm password visibility ON");
    }

    [Then("confirm password should be visible")]
    public void ThenConfirmPasswordVisible()
    {
        var pwd = _context.TryGetValue("confirm_toggle_password", out string value) ? value : CreatePassword;
        Assert.That(Registration.WaitUntilConfirmPasswordVisibleAs(pwd, 2), Is.True, "Confirm password did not become visible");
    }

    [When("user taps confirm password visibility toggle icon again")]
    public void WhenTapConfirmPasswordToggleAgain()
    {
        var page = Registration;
        var pwd = _context.TryGetValue("confirm_toggle_password", out string value) ? value : CreatePassword;
        Assert.That(ToggleUntil(page, "confirm", false, pwd), Is.True, "Unable to toggle confirm password visibility OFF");
    }

    [Then("confirm password should be hidden")]
    public void ThenConfirmPasswordHidden()
    {
        var pwd = _context.TryGetValue("confirm_toggle_password", out string value) ? value : CreatePassword;
        Assert.That(Registration.WaitUntilConfirmPasswordHiddenFrom(pwd, 2), Is.True, "Confirm password did not become hidden");
    }

    [When("user enters matching confirm password")]
    public void WhenEnterMatchingConfirmPassword() => Registration.EnterConfirmPassword(CurrentCreatePassword());

    [Then("passwords should match successfully")]
    public void ThenPasswordsMatch() => Assert.That(Registration.IsPasswordMismatchErrorVisible(), Is.False, "Password mismatch error displayed for matching passwords");

    [When("user enters non matching confirm password")]
    public void WhenEnterNonMatchingConfirmPassword() => Registration.EnterConfirmPassword("Mismatch@123");

    [Then("password mismatch validation message should be displayed")]
    public void ThenPasswordMismatchValidation() => Assert.That(Registration.IsPasswordMismatchErrorVisible(), Is.True, "Password mismatch validation message not displayed");

    [When("user leaves confirm password field empty")]
    public void WhenLeaveConfirmPasswordEmpty() => Registration.EnterConfirmPassword("");

    [Then("confirm password required validation message should be displayed")]
    public void ThenConfirmPasswordRequiredValidation() => Assert.That(Registration.IsConfirmPasswordRequiredErrorVisible(), Is.True, "Confirm password required validation not displayed");

    [When("user enters referral code")]
    public void WhenEnterReferralCode() => Registration.EnterReferralCode("ABC123");

    [Then("referral code input should show entered value")]
    public void ThenReferralShowsValue() => Assert.That(Registration.GetReferralValue(), Is.Not.EqualTo(""), "Referral code value was not retained");

    [When("user taps age confirmation checkbox")]
    public void WhenTapAgeCheckbox()
    {
        var page = Registration;
        for (var i = 0; i < 3; i++)
        {
            page.TapAgeCheckbox();
            if (page.WaitUntilAgeCheckboxState(true, 0.6))
            {
                return;
            }

            page.TapAgeCheckboxByRelativeLayout();
            if (page.WaitUntilAgeCheckboxState(true, 0.6))
            {
                return;
            }
        }
    }

    [Then("age confirmation checkbox should be selected")]
    public void ThenAgeCheckboxSelected() => Assert.That(Registration.WaitUntilAgeCheckboxState(true, 1.2), Is.True, "Age checkbox was not selected");

    [When("user taps age confirmation checkbox again")]
    public void WhenTapAgeCheckboxAgain() => Registration.SetAgeCheckboxState(false);

    [Then("age confirmation checkbox should be deselected")]
    public void ThenAgeCheckboxDeselected()
    {
        var page = Registration;
        page.TapContinue();
        Assert.That(page.IsConsentRequiredErrorVisible(), Is.True, "Age checkbox deselection was not applied");
    }

    [When("user taps terms and conditions link")]
    public void WhenTapTermsLink()
    {
        var page = Registration;
        page.ScrollToTermsAndConditionsLink();
        Assert.That(page.TapTermsAndConditionsTextSimple(), Is.True, "Could not open Terms & Conditions screen from the link");
    }

    [Then("terms and conditions screen should be displayed")]
    public void ThenTermsScreenDisplayed()
    {
        Assert.That(Registration.IsTermsScreenVisible(6), Is.True, "Terms and Conditions screen was not displayed");
        SafeBack();
    }

    [When("user taps privacy policy link")]
    public void WhenTapPrivacyLink()
    {
        var page = Registration;
        page.ScrollToPrivacyPolicyLink();
        Assert.That(page.TapPrivacyPolicyTextSimple(), Is.True, "Could not open Privacy Policy screen from the link");
    }

    [Then("privacy policy screen should be displayed")]
    public void ThenPrivacyScreenDisplayed()
    {
        Assert.That(Registration.IsPrivacyScreenVisible(6), Is.True, "Privacy Policy screen was not displayed");
        SafeBack();
    }

    [When("user enters valid create password")]
    public void WhenEnterValidCreatePassword()
    {
        Registration.EnterCreatePassword(CreatePassword);
        _context["current_create_password"] = CreatePassword;
    }

    [When("user taps continue button")]
    public void WhenTapContinue() => Registration.TapContinue();

    [Then("user should proceed to next registration step")]
    public void ThenProceedToNextStep()
    {
        var page = Registration;
        if (page.IsAlreadyRegisteredAlertVisible())
        {
            throw new AssertionException("Already registered alert displayed for unique registration flow");
        }

        AssertRegistrationSuccessAndCleanup();
    }

    [When("user enters already registered email address")]
    public void WhenEnterAlreadyRegisteredEmail()
    {
        var existingEmail = TestHost.Email;
        Assert.That(string.IsNullOrEmpty(existingEmail), Is.False, "Missing SHOPPIX_LOGIN_EMAIL in .env for already registered scenario");
        Registration.EnterEmail(existingEmail);
    }

    [Then("already registered alert should be displayed")]
    public void ThenAlreadyRegisteredAlert() => Assert.That(Registration.IsAlreadyRegisteredAlertVisible(), Is.True, "Already registered alert was not displayed");

    [When("user taps already registered alert OK button")]
    public void WhenTapAlreadyRegisteredOk() => Registration.DismissAlreadyRegisteredAlert();

    [When("user taps Facebook registration button")]
    public void WhenTapFacebookRegistration() => Registration.TapFacebookRegistration();

    [Then("Facebook auth flow should be displayed")]
    public void ThenFacebookAuthFlowDisplayed()
    {
        var page = Registration;
        Assert.That(page.IsFacebookAuthFlowDisplayed(), Is.True, "Facebook auth flow did not open");

        if (!page.IsRegistrationScreenVisible(2))
        {
            SafeBack();
        }
    }

    [When("user cancels Facebook registration")]
    public void WhenCancelFacebookRegistration()
    {
        // iOS has no hardware/OS back, so SafeBack is a no-op there. A clean relaunch
        // aborts the external OAuth flow, then navigate back to the registration screen.
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            SoftRelaunchApp();
            if (PageFactory.Welcome().IsWelcomeVisible(15))
            {
                PageFactory.Welcome().TapEmailRegistrationIcon();
            }

            return;
        }

        SafeBack();
    }

    [Then("registration screen should be displayed")]
    public void ThenRegistrationScreenDisplayed() =>
        Assert.That(EnsureRegistrationScreen().IsRegistrationScreenVisible(6), Is.True, "Registration screen was not displayed");

    [When("app is sent to background")]
    public void WhenAppSentToBackground() => BackgroundApp(2);

    [When("app is brought to foreground")]
    public void WhenAppBroughtToForeground()
    {
        Assert.That(string.IsNullOrEmpty(AppPackage), Is.False, "App package not available in capabilities");
        ActivateApp();
    }

    [When("device orientation is changed")]
    public void WhenOrientationChanged() => ChangeOrientation();

    [Then("registration screen should be displayed correctly")]
    public void ThenRegistrationDisplayedCorrectly()
    {
        var page = EnsureRegistrationScreen();
        Assert.That(page.IsCoreContentVisible(), Is.True, "Registration screen did not render correctly");
    }

    [When("user presses Android back")]
    public void WhenPressAndroidBack() => SafeBack();

    [Then("user should be navigated as per expected back behavior")]
    public void ThenNavigatedPerBackBehavior()
    {
        var state = QuickScreenState();
        Assert.That(new[] { "welcome", "login", "registration", "home" }, Does.Contain(state), "Back navigation did not land on a known app screen");
    }

    [Then("all visible elements should have accessibility labels")]
    public void ThenElementsHaveAccessibilityLabels()
    {
        var page = Registration;
        Assert.That(page.HasBasicAccessibilityLabels(), Is.True,
            "One or more key registration elements are missing accessibility labels: " + string.Join(", ", page.LastAccessibilityMissing()));
        Assert.That(page.RestoreRegistrationTop(6), Is.True, "Could not restore registration screen to top (Welcome to Shoppix heading not visible)");
    }

    [Then("registration screen should render correctly on small screen device")]
    public void ThenRendersOnSmallScreen() =>
        Assert.That(EnsureRegistrationScreen().IsCoreContentVisible(), Is.True, "Registration layout integrity failed for small-screen check");

    [Then("registration screen should render correctly on large screen device")]
    public void ThenRendersOnLargeScreen() =>
        Assert.That(EnsureRegistrationScreen().IsCoreContentVisible(), Is.True, "Registration layout integrity failed for large-screen check");

    // ---------- Create password rules (only a NEW password is validated) ----------

    private const string PasswordChecksKey = "registration_password_checks";
    private const string RegisteredAccountKey = "registration_registered_account";
    private const string RegisterResultKey = "registration_register_result";
    private const string ReLoginKey = "registration_relogin";

    [When("user checks each create password without submitting")]
    public void WhenCheckEachCreatePassword(DataTable table)
    {
        var page = EnsureRegistrationScreen();
        var email = UniqueEmail();
        var localPart = email[..email.IndexOf('@')];
        var failures = new List<string>();
        var first = true;
        foreach (var row in table.Rows)
        {
            var password = row["password"]
                .Replace("{email_local_part}", localPart)
                .Replace("{email}", email)
                .Replace("{space}", " ");
            var accepted = row["expected"].Equals("accepted", StringComparison.OrdinalIgnoreCase);
            var result = page.ValidatePasswordWithoutSubmitting(first ? email : null, password);
            first = false;
            Console.WriteLine($"Create password '{password}' ({row["case"]}) -> {result}");

            if (!result.Ran)
            {
                failures.Add($"{row["case"]} '{password}': the on-device validation did not run (no age confirmation message)");
            }
            else if (!result.Kept)
            {
                failures.Add($"{row["case"]} '{password}': the create password field did not keep every typed character");
            }
            else if (accepted && (result.RuleMessageShown || result.MismatchShown))
            {
                failures.Add($"{row["case"]} '{password}': a valid password was rejected on the device " +
                             (result.RuleMessageShown ? "(password rule message)" : "(passwords do not match)"));
            }
            else if (!accepted && !result.RuleMessageShown)
            {
                failures.Add($"{row["case"]} '{password}': an invalid password was not rejected with the password rule message");
            }
        }

        _context[PasswordChecksKey] = failures;
    }

    [Then("each create password should get the expected validation result")]
    public void ThenEachCreatePasswordValidated()
    {
        var failures = _context.Get<List<string>>(PasswordChecksKey);
        Assert.That(failures, Is.Empty, "Create password validation:\n" + string.Join("\n", failures));
    }

    /// <summary>Registers a new Gmail-alias account (deleted after the scenario); stage limits are waited out.</summary>
    [When(@"user registers a new account with password ""(.*)""")]
    public void WhenRegisterWithPassword(string template)
    {
        var password = template.Replace("{space}", " ");
        Assert.That(string.IsNullOrEmpty(TestHost.GmailAddress), Is.False,
            "Missing GMAIL_ADDRESS in .env: the account is a Gmail alias so it can be deleted with a temporary password if needed");
        var account = new FreshAccount(AccountFlows.FreshEmail("rg"), password);
        var (result, message) = AccountFlows.RegisterWaitingOutLimits(account.Email, password, "a special character password");
        result = AccountFlows.ConfirmCreatedByLogin(account.Email, password, result);
        if (result == "home")
        {
            // Cleaned up after the scenario even when a later check fails.
            _context[RegisteredAccountKey] = account;
        }

        _context[RegisterResultKey] = (result, message);
    }

    [Then("the new account should reach the home screen")]
    public void ThenNewAccountHome()
    {
        var (result, message) = _context.Get<(string, string)>(RegisterResultKey);
        Assert.That(result, Is.EqualTo("home"),
            $"Registration with a special character password did not create the account: {result} '{message}'" +
            (result is "throttled" or "rate_limited" ? " (stage limit still active after waiting and retrying)" : ""));
    }

    [When("user signs out and logs in with the registered password")]
    public void WhenReLoginWithRegisteredPassword()
    {
        var account = _context.Get<FreshAccount>(RegisteredAccountKey);
        AccountFlows.EnsureLoginScreen();
        var ok = AccountFlows.TryLogin(account.Email, account.Password, out var detail);
        _context[ReLoginKey] = (ok, detail);
    }

    [Then("user should be logged in on the home screen with the registered password")]
    public void ThenReLoggedIn()
    {
        var (ok, detail) = _context.Get<(bool, string)>(ReLoginKey);
        Assert.That(ok, Is.True, $"Login with the password set at registration failed: {detail}");
    }

    [AfterScenario(Order = 20000)]
    public void DeleteRegisteredAccount()
    {
        if (!_context.TryGetValue(RegisteredAccountKey, out FreshAccount account))
        {
            return;
        }

        if (AccountFlows.DeleteAccount(account, out var detail))
        {
            Console.WriteLine($"Registered account deleted: {account.Email}");
            return;
        }

        var message = $"Registered account {account.Email} (password '{account.Password}') could not be deleted: {detail}";
        Console.WriteLine("WARNING: " + message);
        Assert.Warn(message);
    }
}
