using System.Diagnostics;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>
/// Registration screen steps (scoped to the Registration feature). Checks are recorded (<see cref="SoftChecks"/>) and the
/// last step of each scenario reports them.
/// </summary>
[Binding]
[Scope(Feature = "Registration screen")]
public sealed class RegistrationSteps
{
    private const string TogglePassword = "Test@123";
    private const string AgeMessage = "please confirm";

    private const string RegistrationSkippedMessage =
        "Registration screen could not be reached: the waiting list form with the referral code did not open it.";

    // Visible copies of the on-device validation messages (Android | iOS); both email messages share one copy on iOS.
    private static readonly Dictionary<string, string[]> MessageTexts = new()
    {
        ["email_required"] = new[] { "please enter an email", "please enter a valid email address" },
        ["email_format"] = new[] { "valid email" },
        ["password_rule"] = new[] { "must consist of at least 8 characters", "please check your password" },
        ["mismatch"] = new[] { "confirm password are different", "passwords do not match" },
        ["age"] = new[] { AgeMessage },
    };

    private readonly ScenarioContext _context;
    private readonly SoftChecks _checks;
    private string _orientation = "";

    public RegistrationSteps(ScenarioContext context, SoftChecks checks)
    {
        _context = context;
        _checks = checks;
    }

    private RegistrationPage Registration => PageFactory.Registration();

    /// <summary>
    /// Waiting list ON: its referral path opens registration with the email and code filled in; the screen checks start
    /// from an empty form, so it is cleared.
    /// </summary>
    private static RegistrationPage PassWaitingList(RegistrationPage page)
    {
        if (!AccountFlows.PassWaitingListWithReferral(AccountFlows.FreshEmail("rs")))
        {
            Assert.Ignore(RegistrationSkippedMessage);
        }

        page.ResetForm();
        return page;
    }

    private static string UniqueEmail() => $"autoreg_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}@test.com";

    /// <summary>Back on registration (scrolled to the top); when not, records it with evidence and reopens it.</summary>
    private void CheckBackOnRegistration(string context)
    {
        if (Registration.RestoreRegistrationTop(6))
        {
            return;
        }

        _checks.Fail($"{context}: the registration screen was not displayed (evidence {Registration.SaveEvidence("registration_not_back")})");
        EnsureRegistrationScreen();
    }

    private string ClassifyScreen()
    {
        string src;
        try
        {
            src = (StepHelpers.FullSource() ?? "").ToLowerInvariant();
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
            src = (StepHelpers.FullSource() ?? "").ToLowerInvariant();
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
                return PassWaitingList(page);
            }

            if (mode == "registration" && SettleOnRegistration())
            {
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
                return PassWaitingList(page);
            }

            if (resolved == "registration" && SettleOnRegistration())
            {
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
                    return PassWaitingList(page);
                }
            }
        }

        if (SettleOnRegistration())
        {
            return page;
        }

        Assert.That(page.IsRegistrationScreenVisible(6), Is.True, "Registration screen was not visible");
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

    [Given("user is on registration screen")]
    public void GivenUserOnRegistrationScreen()
    {
        var page = EnsureRegistrationScreen();
        page.ResetForm();
        _emailLocked = page.IsEmailLocked();
        if (_emailLocked)
        {
            Console.WriteLine($"Registration came from the waiting list with the referral code: email '{page.GetEmailValue()}' " +
                              $"and code '{page.GetReferralValue()}' are filled in and locked; the email cases are not testable here");
        }
    }

    // Registration reached from the waiting list form (the only way while it is ON): email and code filled in and locked.
    private bool _emailLocked;

    // ---------- Content, fields, links and navigation ----------

    [Then("registration screen should display expected UI content")]
    public void ThenRegistrationDisplaysExpectedContent()
    {
        var page = Registration;
        // Clearing the form (Given) leaves the keyboard up and the form scrolled: the top and bottom content is then hidden.
        page.HideKeyboard();
        page.RestoreRegistrationTop(6);
        var logo = page.IsLogoVisible();
        var heading = page.IsHeadingVisible();
        var evidence = logo && heading ? "" : $" (evidence {page.SaveEvidence("registration_content")})";
        _checks.Check(logo, "App logo not visible on registration screen" + evidence);
        _checks.Check(heading, "Welcome heading not visible on registration screen" + evidence);
        _checks.Check(page.IsSubtitleVisible(), "Subtitle not visible on registration screen");
        _checks.Check(page.IsBackButtonVisible(), "Back button not visible on registration screen");
        _checks.Check(page.IsEmailLabelVisible(), "Email field label not visible");
        if (_emailLocked)
        {
            _checks.Check(page.GetEmailValue().Contains('@'), () => $"The locked email field shows '{page.GetEmailValue()}' instead of the waiting list email");
        }
        else
        {
            _checks.Check(page.IsEmailPlaceholderVisible(), "Email placeholder not visible");
        }

        _checks.Check(page.IsCreatePasswordLabelVisible(), "Create password label not visible");
        _checks.Check(page.IsCreatePasswordPlaceholderVisible(), "Create password placeholder not visible");
        _checks.Check(page.IsConfirmPasswordLabelVisible(), "Confirm password label not visible");
        _checks.Check(page.IsConfirmPasswordPlaceholderVisible(), "Confirm password placeholder not visible");
        _checks.Check(page.IsReferralLabelVisible(), "Referral code label not visible");
        if (_emailLocked)
        {
            _checks.Check(string.Equals(page.GetReferralValue(), TestHost.ReferralCode, StringComparison.OrdinalIgnoreCase),
                () => $"The locked referral code field shows '{page.GetReferralValue()}' instead of '{TestHost.ReferralCode}'");
        }
        else
        {
            _checks.Check(page.IsReferralPlaceholderVisible(), "Referral code placeholder not visible");
        }
        _checks.Check(page.IsAgeCheckboxVisible(), "Age confirmation checkbox not visible");
        _checks.Check(page.IsTermsAndConditionsTextVisible(), "Terms and Conditions text not visible");
        _checks.Check(page.IsPrivacyPolicyTextVisible(), "Privacy Policy text not visible");
        _checks.Check(page.IsContinueButtonVisible(), "Continue button not visible");
        _checks.Check(page.IsSocialRegistrationTextVisible(), "Social registration section text not visible");
        _checks.Check(page.IsFacebookRegistrationVisible(), "Facebook registration button not visible");
        page.RestoreRegistrationTop(4);
    }

    [Then("email and referral code fields should keep the typed values")]
    public void ThenFieldsKeepValues()
    {
        var page = Registration;
        if (_emailLocked)
        {
            // Typing into the locked fields must change nothing (the waiting list values stay).
            var lockedEmail = page.GetEmailValue();
            var lockedCode = page.GetReferralValue();
            try
            {
                page.EnterEmail(UniqueEmail());
                page.EnterReferralCode("ABC123");
            }
            catch (OpenQA.Selenium.InvalidElementStateException)
            {
                // Android refuses to type into a disabled field.
            }

            _checks.Check(page.GetEmailValue() == lockedEmail && page.GetReferralValue() == lockedCode, () =>
                $"The locked fields changed: email '{page.GetEmailValue()}' (was '{lockedEmail}'), code '{page.GetReferralValue()}' (was '{lockedCode}')");
            page.RestoreRegistrationTop(4);
            return;
        }

        var email = UniqueEmail();
        page.EnterEmail(email);
        var shownEmail = page.GetEmailValue();
        _checks.Check(string.Equals(shownEmail, email, StringComparison.OrdinalIgnoreCase),
            $"Email field shows '{shownEmail}' instead of '{email}'");

        page.EnterReferralCode("ABC123");
        var shownReferral = page.GetReferralValue();
        _checks.Check(shownReferral == "ABC123", $"Referral code field shows '{shownReferral}' instead of 'ABC123'");
        page.ResetForm();
        page.RestoreRegistrationTop(4);
    }

    [Then("create and confirm password should be masked and their toggles should show and hide them")]
    public void ThenPasswordToggles()
    {
        var page = Registration;
        page.EnterCreatePassword(TogglePassword);
        _checks.Check(page.IsCreatePasswordMasked(), "Create password is not masked");
        _checks.Check(ToggleUntil(page, "create", true, TogglePassword), "Create password toggle did not show the password");
        _checks.Check(ToggleUntil(page, "create", false, TogglePassword), "Create password toggle did not mask the password again");

        page.EnterConfirmPassword(TogglePassword);
        _checks.Check(page.IsConfirmPasswordMasked(), "Confirm password is not masked");
        _checks.Check(ToggleUntil(page, "confirm", true, TogglePassword), "Confirm password toggle did not show the password");
        _checks.Check(ToggleUntil(page, "confirm", false, TogglePassword), "Confirm password toggle did not mask the password again");
        page.ResetForm();
    }

    [Then("age checkbox should be selected and deselected")]
    public void ThenAgeCheckbox()
    {
        var page = Registration;
        page.SetAgeCheckboxState(true);
        _checks.Check(page.WaitUntilAgeCheckboxState(true, 1.2), "Age checkbox was not selected");
        page.SetAgeCheckboxState(false);
        _checks.Check(page.WaitUntilAgeCheckboxState(false, 1.2), "Age checkbox was not deselected");
    }

    private void LeaveLegalScreen()
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            Registration.TapBack();
        }
        else
        {
            SafeBack();
        }
    }

    [Then("terms and privacy policy links should open their screens and back should return to registration")]
    public void ThenLegalLinks()
    {
        var page = Registration;
        page.ScrollToTermsAndConditionsLink();
        if (page.TapTermsAndConditionsTextSimple() && page.IsTermsScreenVisible(6))
        {
            LeaveLegalScreen();
            CheckBackOnRegistration("Back from Terms and Conditions");
        }
        else
        {
            _checks.Fail($"The Terms and Conditions link did not open its screen (evidence {page.SaveEvidence("registration_terms")})");
            CheckBackOnRegistration("Terms and Conditions link");
        }

        page.ScrollToPrivacyPolicyLink();
        if (page.TapPrivacyPolicyTextSimple() && page.IsPrivacyScreenVisible(6))
        {
            LeaveLegalScreen();
            CheckBackOnRegistration("Back from Privacy Policy");
        }
        else
        {
            _checks.Fail($"The Privacy Policy link did not open its screen (evidence {page.SaveEvidence("registration_privacy")})");
            CheckBackOnRegistration("Privacy Policy link");
        }
    }

    /// <summary>The Facebook login is the same flow as from settings, so the settings page helpers detect and cancel it.</summary>
    [Then("Facebook registration should open and cancelling it should return to registration")]
    public void ThenFacebookRegistration()
    {
        var page = Registration;
        var facebook = PageFactory.Settings();
        page.TapFacebookRegistration();
        if (facebook.IsFacebookFlowShown())
        {
            facebook.CancelFacebook();
            CheckBackOnRegistration("After cancelling the Facebook registration");
            return;
        }

        _checks.Fail($"The Facebook registration was not displayed (evidence {page.SaveEvidence("registration_facebook")})");
        CheckBackOnRegistration("Facebook registration");
    }

    [When("app is sent to background")]
    public void WhenAppSentToBackground() => SendAppToBackground();

    [When("app is brought to foreground")]
    public void WhenAppBroughtToForeground() => ResumeAppFromRecents();

    [When("device orientation is changed")]
    public void WhenOrientationChanged()
    {
        _orientation = RotateToLandscape();
        Console.WriteLine($"Orientation after rotating: {_orientation}");
    }

    private void CheckRegistrationContent(string context)
    {
        var page = Registration;
        if (!page.RestoreRegistrationTop(6))
        {
            _checks.Fail($"{context}: the registration screen was not displayed (evidence {page.SaveEvidence("registration_" + context.Replace(' ', '_'))})");
            return;
        }

        _checks.Check(page.IsCoreContentVisible(), $"{context}: registration content not displayed");
    }

    [Then("registration screen should be displayed with its content")]
    public void ThenRegistrationAfterResume() => CheckRegistrationContent("after background and resume");

    [Then("registration screen should be displayed with its content in landscape and back in portrait")]
    public void ThenRegistrationAfterRotation()
    {
        CheckRegistrationContent($"in landscape ({_orientation})");
        RotateToPortrait();
        CheckRegistrationContent("back in portrait");
    }

    /// <summary>Back returns to the screen registration was opened from: welcome (email icon), login (sign up link) or the
    /// waiting list form (referral code path).</summary>
    [Then("back button and Android back should leave registration")]
    public void ThenBackLeavesRegistration()
    {
        foreach (var useSystemBack in TestHost.Platform == MobilePlatform.Android ? new[] { false, true } : new[] { false })
        {
            EnsureRegistrationScreen();
            if (useSystemBack)
            {
                if (Driver.IsKeyboardShown())
                {
                    SafeBack();
                }

                SafeBack();
            }
            else
            {
                Registration.TapBack();
            }

            // Registration reached through the waiting list form (SHOPTEST path while the waiting list is ON) goes back to it.
            var left = PageFactory.Welcome().IsWelcomeVisible(6) || PageFactory.Login().IsLoginScreenShown(2) ||
                       PageFactory.WaitingList().IsWaitingListVisible(2);
            _checks.Check(left, () => $"{(useSystemBack ? "Android back" : "Back button")} from registration did not return to welcome, " +
                                      $"login or the waiting list form (evidence {Registration.SaveEvidence("registration_back")})");
        }

        _checks.AssertAll();
    }

    // ---------- On-device validation ----------

    [When("user submits each form without the age confirmation")]
    public void WhenSubmitEachFormWithoutAge(DataTable table)
    {
        var page = Registration;
        foreach (var row in table.Rows)
        {
            if (_emailLocked && row["email"] != "{unique_email}")
            {
                Console.WriteLine($"Form [{row["case"]}] -> not testable: the email is filled in from the waiting list and locked");
                continue;
            }

            var email = _emailLocked ? null : row["email"].Replace("{unique_email}", UniqueEmail());
            var shown = page.SubmitWithoutAgeAndReadMessages(email, row["create password"], row["confirm password"]);
            var expected = row["expected messages"].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            // iOS by design also shows "Passwords do not match" when both password fields are empty (tester-confirmed);
            // Android shows only the password rule message.
            if (TestHost.Platform == MobilePlatform.Ios && row["create password"].Length == 0 && row["confirm password"].Length == 0)
            {
                expected.Add("mismatch");
            }

            bool Shown(string key) => MessageTexts[key].Any(shown.Contains);

            var problems = new List<string>();
            foreach (var key in expected.Where(k => !Shown(k)))
            {
                problems.Add($"{key} not shown");
            }

            // Both email messages share one copy on iOS: an email message is unexpected only when neither is expected.
            if (!expected.Overlaps(new[] { "email_required", "email_format" }) && (Shown("email_required") || Shown("email_format")))
            {
                problems.Add("an email message is shown");
            }

            foreach (var key in new[] { "password_rule", "mismatch" }.Where(k => !expected.Contains(k) && Shown(k)))
            {
                problems.Add($"{key} is shown");
            }

            Console.WriteLine($"Form [{row["case"]}] -> {(problems.Count == 0 ? "as expected" : string.Join(", ", problems))}");
            if (problems.Count > 0)
            {
                _checks.Fail($"Form [{row["case"]}]: {string.Join(", ", problems)} (visible: '{shown.Replace('\n', '|')}'; " +
                             $"evidence {page.SaveEvidence("registration_validation")})");
            }
        }
    }

    [Then("each form should show exactly the expected validation messages")]
    public void ThenEachFormValidated()
    {
        // Recorded by the previous step; reported with the scenario's other checks at its last step.
    }

    [When("user checks each create password without submitting")]
    public void WhenCheckEachCreatePassword(DataTable table)
    {
        var page = EnsureRegistrationScreen();
        var locked = _emailLocked || page.IsEmailLocked();
        var email = locked ? page.GetEmailValue() : UniqueEmail();
        var localPart = email[..email.IndexOf('@')];
        var first = !locked;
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
                _checks.Fail($"{row["case"]} '{password}': the on-device validation did not run (no age confirmation message)");
            }
            else if (!result.Kept)
            {
                _checks.Fail($"{row["case"]} '{password}': the create password field did not keep every typed character");
            }
            else if (accepted && result.RuleMessageShown)
            {
                _checks.Fail($"{row["case"]} '{password}': a valid password was rejected on the device (password rule message)");
            }
            else if (!accepted && !result.RuleMessageShown)
            {
                _checks.Fail($"{row["case"]} '{password}': an invalid password was not rejected with the password rule message");
            }
        }
    }

    [Then("each create password should get the expected validation result")]
    public void ThenEachCreatePasswordValidated()
    {
        // Recorded by the previous step; reported with the scenario's other checks at its last step.
    }

    /// <summary>
    /// Sent to the server (age ticked). An active account's email is never limited, but the answer arms the stage
    /// registration limit, so it is recorded for <see cref="RegistrationGate"/>.
    /// </summary>
    [Then("an already registered email should get the already registered alert and stay on registration")]
    public void ThenAlreadyRegisteredEmail()
    {
        Assert.That(string.IsNullOrEmpty(TestHost.Email), Is.False, "Missing SHOPPIX_LOGIN_EMAIL in .env for the already registered check");
        var page = Registration;
        page.RestoreRegistrationTop(4);
        if (_emailLocked)
        {
            // The registered email cannot be typed here; the waiting list form answers a registered email itself
            // (WaitingList feature). Reported as not testable on this path.
            Console.WriteLine("Already registered email: not testable on registration (the email is locked from the waiting list)");
            _checks.AssertAll();
            return;
        }

        page.EnterEmail(TestHost.Email);
        page.EnterCreatePassword("Valid*Pass1");
        page.EnterConfirmPassword("Valid*Pass1");
        page.SetAgeCheckboxState(true);
        page.TapContinue();
        if (page.IsAlreadyRegisteredAlertVisible())
        {
            RegistrationGate.NoteAnswered("already_registered");
            page.DismissAlreadyRegisteredAlert();
            CheckBackOnRegistration("After dismissing the already registered alert");
        }
        else
        {
            _checks.Fail($"No already registered alert for {TestHost.Email} (evidence {page.SaveEvidence("registration_already_registered")})");
        }

        _checks.AssertAll();
    }

    // ---------- Real registration ----------

    private const string RegisteredAccountKey = "registration_registered_account";
    private const string RegisterResultKey = "registration_register_result";
    private const string ReLoginKey = "registration_relogin";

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
