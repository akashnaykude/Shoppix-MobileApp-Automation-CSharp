using System.Diagnostics;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>Port of Steps/RegistrationFlowWithWaitingListEnabled_steps.py.</summary>
[Binding]
[Scope(Feature = "Registration flow with waiting list enabled")]
public sealed partial class WaitingListSteps
{
    private const string ValidUkPostcode = "SW1A 1AA";
    private const string NonUkPostcode = "12345";
    private const string InvalidUkPostcode = "QW";
    private const string InvalidEmail = "a@hsbsbsjsn";
    private const string ReferralCode = "FRIEND50";
    // A known email that is already on the waitlist, so the duplicate-waitlist scenarios
    // trigger the "already registered" alert in a single submit (no slow self-heal).
    // Waitlisted emails auto-expire after ~90 days; re-seed or override WAITLIST_DUPLICATE_EMAIL
    // if the duplicate alert stops appearing.
    private const string DefaultWaitlistDuplicateEmail = "sample@test.com";

    private static readonly bool WaitlistDuplicateSelfHeal =
        (Environment.GetEnvironmentVariable("WAITLIST_DUPLICATE_SELF_HEAL") ?? "0").Trim() == "1";

    private const string WaitlistDisabledSkipMessage =
        "Waiting list is disabled in this environment, so RegistrationFlowWithWaitingListEnabled.feature scenarios were " +
        "skipped. Update Threshold of Live Buyers in manage shoppix to enable waiting list.";

    private static string? _envMode;
    private static string? _seededWaitlistEmail;

    private readonly ScenarioContext _context;
    private readonly SoftChecks _checks;

    public WaitingListSteps(ScenarioContext context, SoftChecks checks)
    {
        _context = context;
        _checks = checks;
    }

    private WaitingListPage WaitingList => PageFactory.WaitingList();

    private static string UniqueEmail() => $"autowl_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}@test.com";

    /// <summary>
    /// After a relaunch the app starts on welcome, or on login when an account logged in before (last email filled in):
    /// both are polled together and login is left for welcome (waiting 15s for welcome alone cost ~15s, run
    /// wl_android_local_run1).
    /// </summary>
    private static void ReachWelcomeAfterRelaunch()
    {
        var welcome = PageFactory.Welcome();
        var login = PageFactory.Login();
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 15)
        {
            if (welcome.IsWelcomeVisible(0.5))
            {
                return;
            }

            if (login.IsLoginScreenVisible(0.5))
            {
                if (TestHost.Platform == MobilePlatform.Android && Driver.IsKeyboardShown())
                {
                    SafeBack();
                }

                login.OpenWelcome();
                welcome.IsWelcomeVisible(6);
                return;
            }
        }
    }

    private static string ConfiguredDuplicateEmail() =>
        (Environment.GetEnvironmentVariable("WAITLIST_DUPLICATE_EMAIL") ?? DefaultWaitlistDuplicateEmail).Trim().ToLowerInvariant();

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

        if (src.Contains("confirm password") || src.Contains("welcome to shoppix"))
        {
            return "registration";
        }

        return "unknown";
    }

    private WaitingListPage EnsureWaitingListScreen()
    {
        var page = WaitingList;

        // Clear any leftover app alert (e.g. a prior failed submit's "Sorry"
        // dialog) up front so it never blocks this scenario.
        page.DismissStrayAlert();

        if (_envMode == "registration")
        {
            Assert.Ignore(WaitlistDisabledSkipMessage);
        }

        if (page.IsWaitingListVisible(2))
        {
            _envMode = "waitlist";
            return page;
        }

        var welcome = PageFactory.Welcome();
        if (!welcome.IsWelcomeVisible(2))
        {
            // A logged-in app (e.g. after a Rewards run) needs a sign-out first: one back never reaches welcome (run fr_and_auth).
            AccountFlows.EnsureWelcomeScreen();
        }

        if (welcome.IsWelcomeVisible(3))
        {
            welcome.TapEmailRegistrationIcon();
        }

        // One page-source read per poll tells either screen apart, so a disabled waiting list is known as soon as the
        // registration form shows instead of after the waiting list wait.
        var sw = Stopwatch.StartNew();
        var mode = "unknown";
        while (mode == "unknown" && sw.Elapsed.TotalSeconds < 6)
        {
            mode = ClassifyScreen();
            if (mode == "unknown")
            {
                Thread.Sleep(300);
            }
        }

        if (mode == "waitlist" && page.IsWaitingListVisible(2))
        {
            _envMode = "waitlist";
            return page;
        }

        if (mode == "registration")
        {
            _envMode = "registration";
            Assert.Ignore(WaitlistDisabledSkipMessage);
        }

        Assert.Ignore("Could not reach the waiting list screen (entry point unavailable).");
        return page;
    }

    private WaitingListPage SubmitWaitlistForm(string email, bool doubleTap = false)
    {
        var page = WaitingList;

        // A prior submit can leave a "Sorry" alert overlaying the form (form stays
        // present-but-hidden, so IsWaitingListVisible alone can't see it). Clear it
        // first so the form fill below is not blocked.
        page.DismissStrayAlert();

        if (!page.IsWaitingListVisible(2))
        {
            page = EnsureWaitingListScreen();
        }

        page.FillValidForm(email, ValidUkPostcode);
        if (doubleTap)
        {
            page.TapContinueTwice();
        }
        else
        {
            page.TapContinue();
        }

        return page;
    }

    private (string Email, bool DuplicateAlreadyVisible) ResolveDuplicateEmail()
    {
        if (!string.IsNullOrEmpty(_seededWaitlistEmail))
        {
            return (_seededWaitlistEmail!, false);
        }

        var email = ConfiguredDuplicateEmail();
        var page = SubmitWaitlistForm(email);
        if (page.IsDuplicateAlertVisible(15))
        {
            _seededWaitlistEmail = email;
            return (email, true);
        }

        if (!WaitlistDuplicateSelfHeal)
        {
            Assert.Fail(
                "Configured duplicate email did not trigger duplicate alert. " +
                "Use a known waitlisted email or set WAITLIST_DUPLICATE_SELF_HEAL=1 for one-time reseeding.");
        }

        if (page.IsSuccessAlertVisible(6))
        {
            page.TapDone();
            // A cold relaunch guarantees a genuinely fresh form for the re-submit:
            // re-navigating in-place after Done leaves the age dropdown in a state
            // where option taps silently no-op, so the age never gets selected.
            SoftRelaunchApp();
            ReachWelcomeAfterRelaunch();
            page = SubmitWaitlistForm(email);
            if (page.IsDuplicateAlertVisible(15))
            {
                _seededWaitlistEmail = email;
                return (email, true);
            }
        }

        var fallback = UniqueEmail();
        page = SubmitWaitlistForm(fallback);
        Assert.That(page.IsSuccessAlertVisible(18), Is.True, "Could not seed waitlist email for duplicate scenario");
        page.TapDone();
        SoftRelaunchApp();
        ReachWelcomeAfterRelaunch();
        page = SubmitWaitlistForm(fallback);
        Assert.That(page.IsDuplicateAlertVisible(15), Is.True, "Duplicate alert not shown after fallback seeding");
        _seededWaitlistEmail = fallback;
        return (fallback, true);
    }

    [Given("user is on waiting list registration screen")]
    public void GivenUserOnWaitingListScreen()
    {
        var page = EnsureWaitingListScreen();
        page.ResetForm();
        page.SetConsent(false);
    }

    [Given("user freshly reopens waiting list registration screen")]
    public void GivenUserFreshlyReopens()
    {
        // When waiting list is already known to be disabled, skip immediately BEFORE the
        // expensive cold relaunch below (otherwise this scenario pays a full app relaunch
        // just to then be ignored). _envMode is set by the earlier waiting-list scenarios.
        if (_envMode == "registration")
        {
            Assert.Ignore(WaitlistDisabledSkipMessage);
        }

        // A genuine cold relaunch is required here: navigating back alone keeps the
        // previously selected age in the dropdown (the app retains form state across
        // back-navigation), which suppresses the age-range validation error. A fresh
        // launch guarantees an unselected age field so Continue raises every error.
        SoftRelaunchApp();
        ReachWelcomeAfterRelaunch();

        var page = EnsureWaitingListScreen();
        page.ResetForm();
        page.SetConsent(false);
    }

    [Then("waiting list registration screen should display expected UI content")]
    public void ThenWaitingListDisplaysExpectedContent()
    {
        var page = WaitingList;
        _checks.Check(page.IsWaitingListVisible(6), "Waiting list screen did not load");
        _checks.Check(page.IsLogoVisible(), "App logo not visible");
        _checks.Check(page.IsBackButtonVisible(), "Back button not visible");
        _checks.Check(page.IsHeadingVisible(), "Main heading not visible");
        _checks.Check(page.IsDescriptionTextVisible(), "Description text not visible");
        _checks.Check(page.IsReferralInstructionVisible(), "Referral instruction text not visible");
        _checks.Check(page.IsEmailLabelVisible(), "Email label not visible");
        _checks.Check(page.IsEmailPlaceholderVisible(), "Email placeholder not visible");
        _checks.Check(page.IsPostcodeLabelVisible(), "Postcode label not visible");
        _checks.Check(page.IsPostcodePlaceholderVisible(), "Postcode placeholder not visible");
        _checks.Check(page.IsAgeLabelVisible(), "Age range label not visible");
        _checks.Check(page.IsAgeDropdownVisible(), "Age range dropdown not visible");
        _checks.Check(page.IsReferralLabelVisible(), "Referral code label not visible");
        _checks.Check(page.IsReferralPlaceholderVisible(), "Referral code placeholder not visible");
        _checks.Check(page.IsConsentCheckboxVisible(), "Consent checkbox not visible");
        _checks.Check(page.IsConsentTextVisible(), "Consent text not visible");
        _checks.Check(page.IsPrivacyNoteVisible(), "Privacy information text not visible");
        _checks.Check(page.IsContinueButtonVisible(), "Continue button not visible");
    }

    [When("user enters valid email address")]
    public void WhenEnterValidEmail()
    {
        var email = UniqueEmail();
        _context["email"] = email;
        WaitingList.EnterEmail(email);
    }

    [Then("email input should show entered value")]
    public void ThenEmailShowsValue() =>
        _checks.Check(WaitingList.GetEmailValue() == _context.Get<string>("email"), "Email value mismatch");

    [When("user enters invalid email address")]
    public void WhenEnterInvalidEmail() => WaitingList.EnterEmail(InvalidEmail);

    [Then("email format validation message should be displayed")]
    public void ThenEmailInvalidError() => _checks.Check(WaitingList.IsEmailInvalidErrorVisible(), "Email invalid format error not shown");

    [When("user enters email address with leading and trailing spaces")]
    public void WhenEnterEmailWithSpaces()
    {
        _context["trim_email"] = "spaced.user@test.com";
        WaitingList.EnterEmail($"  {_context.Get<string>("trim_email")}  ");
    }

    [Then("email input should trim spaces correctly")]
    public void ThenEmailTrimmed() =>
        _checks.Check(WaitingList.GetEmailValue() == _context.Get<string>("trim_email"), "Email was not trimmed");

    [When("user enters postcode")]
    public void WhenEnterPostcode()
    {
        _context["postcode"] = ValidUkPostcode;
        WaitingList.EnterPostcode(ValidUkPostcode);
    }

    [Then("postcode input should show entered value")]
    public void ThenPostcodeShowsValue() =>
        _checks.Check(WaitingList.GetPostcodeValue() == _context.Get<string>("postcode"), "Postcode value mismatch");

    [When("user enters valid UK postcode")]
    public void WhenEnterValidUkPostcode() => WaitingList.EnterPostcode(ValidUkPostcode);

    [Then("postcode should be accepted without validation error")]
    public void ThenPostcodeAccepted() => _checks.Check(!WaitingList.IsPostcodeInvalidErrorPresent(), "Valid UK postcode was flagged as invalid");

    [When("user enters postcode value {string}")]
    public void WhenEnterPostcodeValue(string postcode) => WaitingList.EnterPostcode(postcode);

    [Then("valid postcode validation message should be displayed")]
    public void ThenPostcodeInvalidError() => _checks.Check(WaitingList.IsPostcodeInvalidErrorVisible(), "Invalid postcode error not shown");

    [When("user enters postcode with leading and trailing spaces")]
    public void WhenEnterPostcodeWithSpaces()
    {
        _context["trim_postcode"] = ValidUkPostcode;
        WaitingList.EnterPostcode($"  {ValidUkPostcode}  ");
    }

    [Then("postcode input should trim spaces correctly")]
    public void ThenPostcodeTrimmed() =>
        _checks.Check(WaitingList.GetPostcodeValue() == _context.Get<string>("trim_postcode"), "Postcode was not trimmed");

    [When("user taps age range dropdown")]
    public void WhenTapAgeDropdown() => WaitingList.OpenAgeDropdown();

    [Then("age range options should be displayed")]
    public void ThenAgeOptionsDisplayed() => _checks.Check(WaitingList.IsAgeOptionsDisplayed(), "Age range options not displayed");

    [Then("all age range options should be visible")]
    public void ThenAllAgeOptionsVisible() => _checks.Check(WaitingList.AreAllAgeOptionsVisible(), "Not all age range options are visible");

    [Then("each age range option should be selectable")]
    public void ThenEachAgeSelectable()
    {
        var page = WaitingList;
        foreach (var age in new[] { "18-24", "25-34", "35-44", "45-54", "55-64", "65+" })
        {
            // The dropdown closes after a selection: a no-wait presence check (a 1s wait per option cost ~6s).
            if (!page.IsAgeOptionsDisplayed(0))
            {
                page.OpenAgeDropdown();
            }

            page.SelectAgeRange(age);
            var selected = page.GetSelectedAge();
            _checks.Check(selected == age, $"Age range {age}: the field shows '{selected}'");
        }
    }

    [When("user selects an age range option")]
    public void WhenSelectAnAge()
    {
        _context["age"] = "25-34";
        WaitingList.SelectAgeRange("25-34");
    }

    [When("user enters referral code")]
    public void WhenEnterReferral()
    {
        _context["referral"] = ReferralCode;
        WaitingList.EnterReferralCode(ReferralCode);
    }

    [Then("referral code input should show entered value")]
    public void ThenReferralShowsValue() =>
        _checks.Check(WaitingList.GetReferralValue() == _context.Get<string>("referral"), "Referral value mismatch");

    [When("user leaves referral code empty")]
    public void WhenLeaveReferralEmpty() => WaitingList.EnterReferralCode("");

    [Then("referral code field should remain optional")]
    public void ThenReferralOptional()
    {
        var page = WaitingList;
        _checks.Check(page.GetReferralValue() == "", "Referral code should be empty");
        _checks.Check(page.IsWaitingListVisible(3), "Screen should stay usable with empty referral");
    }

    [When("user taps consent checkbox")]
    public void WhenTapConsent() => WaitingList.TapConsentCheckbox();

    [When("user taps consent checkbox again")]
    public void WhenTapConsentAgain() => WaitingList.TapConsentCheckbox();

    [Then("consent checkbox should be selected")]
    public void ThenConsentSelected() => _checks.Check(WaitingList.IsConsentChecked(), "Consent checkbox not selected");

    [Then("consent checkbox should be deselected")]
    public void ThenConsentDeselected() => _checks.Check(!WaitingList.IsConsentChecked(), "Consent checkbox not deselected");

    [When("user taps continue button")]
    public void WhenTapContinue() => WaitingList.TapContinue();

    [When("user tries to continue")]
    public void WhenTryContinue() => WaitingList.TapContinue();

    [Then("required field validation messages should be displayed")]
    public void ThenRequiredValidations()
    {
        var page = WaitingList;
        var sw = Stopwatch.StartNew();
        var email = false;
        var postcode = false;
        var age = false;
        var consent = false;
        while (sw.Elapsed.TotalSeconds < 8)
        {
            email = page.IsEmailRequiredErrorVisible(2);
            postcode = page.IsPostcodeRequiredErrorVisible(2);
            age = page.IsAgeRequiredErrorVisible(2);
            consent = page.IsConsentRequiredErrorVisible(2);
            if (email && postcode && age && consent)
            {
                break;
            }

            Thread.Sleep(300);
        }

        _checks.Check(email, "Email required error not shown");
        _checks.Check(postcode, "Postcode required error not shown");
        _checks.Check(age, "Age required error not shown");
        _checks.Check(consent, "Consent required error not shown");
    }

    [Then("consent validation message should be displayed")]
    public void ThenConsentValidation()
    {
        _checks.Check(WaitingList.IsConsentRequiredErrorVisible(), "Consent required error not shown");
        _checks.AssertAll();
    }

    [Then("success alert should be displayed")]
    public void ThenSuccessAlert() => Assert.That(
        AccountFlows.SubmitOutlastingWaitlistLimit(t => WaitingList.IsSuccessAlertVisible(t), WaitingList.TapContinue, submitted: true, waitSeconds: 25),
        Is.True, $"Success alert not displayed (evidence {WaitingList.SaveEvidence("waitlist_no_success")})");

    [Then("success alert message should be shown")]
    public void ThenSuccessMessage() => Assert.That(WaitingList.IsSuccessAlertVisible(6), Is.True, "Success alert message not shown");

    [Then("Done button should be visible on success alert")]
    public void ThenDoneVisible() => Assert.That(WaitingList.IsDoneButtonVisible(), Is.True, "Done button not visible");

    [When("user taps Done button")]
    public void WhenTapDone() => WaitingList.TapDone();

    [Then("user should be redirected to welcome screen")]
    public void ThenRedirectedToWelcome() =>
        Assert.That(PageFactory.Welcome().IsWelcomeVisible(12), Is.True, "Not redirected to welcome screen");

    [When("user submits a valid form using an email already on the waitlist")]
    public void WhenSubmitDuplicateEmail()
    {
        var (email, duplicateAlreadyVisible) = ResolveDuplicateEmail();
        if (!duplicateAlreadyVisible)
        {
            SubmitWaitlistForm(email);
        }
    }

    [When("user submits a valid form using an email already on the waitlist tapping continue twice quickly")]
    public void WhenSubmitDuplicateEmailDouble()
    {
        var (email, _) = ResolveDuplicateEmail();
        var page = WaitingList;
        page.DismissStrayAlert();

        // Android keeps the form filled after the duplicate alert: when it still holds the duplicate email, an age and the
        // ticked consent, Continue is tapped twice without refilling it (refilling cost ~8s, run wl_android_bs_run3). iOS
        // returns to welcome instead (RemainsOnScreenAfterDuplicateDismiss), so the form is refilled there (reading the
        // empty form only cost ~19s, run wl_ios_bs_run5).
        if (TestHost.Platform == MobilePlatform.Android && FormStillFilled(page, email))
        {
            page.TapContinueTwice();
            return;
        }

        SubmitWaitlistForm(email, doubleTap: true);
    }

    private static bool FormStillFilled(WaitingListPage page, string email)
    {
        try
        {
            var shownEmail = page.GetEmailValue();
            var age = page.GetSelectedAge();
            var consent = page.IsConsentChecked();
            Console.WriteLine($"Form after the duplicate alert: email='{shownEmail}', age='{age}', consent={consent}");
            return shownEmail.Equals(email, StringComparison.OrdinalIgnoreCase) && age.Length > 0 && consent;
        }
        catch (OpenQA.Selenium.WebDriverException ex)
        {
            // e.g. the email field scrolled out of the Android tree: refill the form
            Console.WriteLine($"Form after the duplicate alert could not be read ({ex.GetType().Name}): refilling it");
            return false;
        }
    }

    [Then("duplicate waitlist alert should be displayed")]
    public void ThenDuplicateAlert() => Assert.That(WaitingList.IsDuplicateAlertVisible(), Is.True, "Duplicate waitlist alert not displayed");

    [Then("alert message should be {string}")]
    public void ThenAlertMessageEquals(string message)
    {
        var page = WaitingList;
        var actual = page.GetDuplicateAlertText();
        // The duplicate-alert wording differs per platform (Android vs iOS), so verify the
        // actual alert contains the platform's expected phrase rather than an exact literal.
        Assert.That(actual, Does.Contain(page.ExpectedDuplicateMessageFragment).IgnoreCase,
            $"Duplicate alert message mismatch. Expected to contain '{page.ExpectedDuplicateMessageFragment}', " +
            $"actual: '{actual}', gherkin: '{message}'");
    }

    [Then("OK button should be visible on alert")]
    public void ThenOkVisible() => Assert.That(WaitingList.IsOkButtonVisible(), Is.True, "OK button not visible on alert");

    [When("user taps OK button")]
    public void WhenTapOk() => WaitingList.TapOk();

    [Then("alert should be dismissed")]
    public void ThenAlertDismissed() => Assert.That(WaitingList.IsAlertDismissed(), Is.True, "Alert was not dismissed");

    [Then("user should remain on waiting list registration screen")]
    public void ThenRemainOnScreen() => Assert.That(WaitingList.RemainsOnScreenAfterDuplicateDismiss(), Is.True, "User did not remain on the expected screen after dismissing the duplicate alert");

    [Then("only one duplicate waitlist alert should be displayed")]
    public void ThenSingleDuplicateAlert()
    {
        var page = WaitingList;
        Assert.That(page.IsDuplicateAlertVisible(), Is.True, "Duplicate waitlist alert not displayed");
        Assert.That(page.DuplicateAlertCount(), Is.EqualTo(1), "More than one duplicate alert was shown");
    }

    [When("app is sent to background")]
    public void WhenAppSentToBackground() => SendAppToBackground();

    [When("app is brought to foreground")]
    public void WhenAppBroughtToForeground() => ResumeAppFromRecents();

    [Then("waiting list registration screen should be displayed")]
    public void ThenScreenStillDisplayed() =>
        _checks.Check(WaitingList.IsWaitingListVisible(10), "Waiting list screen not displayed after resume");

    [When("device orientation is changed")]
    public void WhenOrientationChanged() => _context["orientation"] = RotateToLandscape();

    [Then("waiting list registration screen should be displayed correctly")]
    public void ThenScreenDisplayedAfterRotation()
    {
        _checks.Check(WaitingList.IsWaitingListVisible(10), $"Waiting list screen not displayed in landscape ({_context["orientation"]})");
        RotateToPortrait();
        _checks.Check(WaitingList.IsWaitingListVisible(10), "Waiting list screen not displayed back in portrait");
        _checks.AssertAll();
    }

    // ---------- Referral code (registration while the waiting list is ON) ----------

    private FreshAccount? _referralAccount;

    [When("^user submits the waiting list form with a new email and referral code \"(.+)\"$")]
    public void WhenSubmitWithReferral(string code)
    {
        var email = AccountFlows.FreshEmail("wr");
        _context["referral_email"] = email;
        _context["referral_code"] = code;
        var page = WaitingList;
        page.FillValidForm(email, ValidUkPostcode);
        page.EnterReferralCode(code);
        page.SetConsent(true);
        AccountFlows.SubmitOutlastingWaitlistLimit(t => PageFactory.Registration().IsRegistrationScreenVisible(t), page.TapContinue);
    }

    [Then("^registration should open with that email and the referral code filled in$")]
    public void ThenRegistrationPrefilled()
    {
        var registration = PageFactory.Registration();
        Assert.That(registration.IsRegistrationScreenVisible(12), Is.True,
            $"The registration form did not open (evidence {WaitingList.SaveEvidence("referral_no_registration")})");
        var email = registration.GetEmailValue();
        var code = registration.GetReferralValue();
        _checks.Check(email == _context.Get<string>("referral_email"), () =>
            $"Registration shows the email '{email}' instead of '{_context.Get<string>("referral_email")}' (evidence {registration.SaveEvidence("referral_email")})");
        _checks.Check(string.Equals(code, _context.Get<string>("referral_code"), StringComparison.OrdinalIgnoreCase), () =>
            $"Registration shows the referral code '{code}' instead of '{_context.Get<string>("referral_code")}' (evidence {registration.SaveEvidence("referral_code")})");
    }

    [When("^user completes the registration with a valid password$")]
    public void WhenCompleteRegistration()
    {
        var registration = PageFactory.Registration();
        _referralAccount = new FreshAccount(_context.Get<string>("referral_email"), "Rewards*Pass1");
        registration.EnterCreatePassword(_referralAccount.Password);
        registration.EnterConfirmPassword(_referralAccount.Password);
        registration.SetAgeCheckboxState(true);
        registration.TapContinue();
    }

    [Then("^the new account should be created and reach the tutorial or home$")]
    public void ThenAccountCreated()
    {
        Assert.That(AccountFlows.WaitForHome(), Is.True,
            $"The new account did not reach the tutorial or home (evidence {PageFactory.Registration().SaveEvidence("referral_not_home")})");
        _checks.AssertAll();
    }

    [AfterScenario]
    public void DeleteReferralAccount()
    {
        if (_referralAccount is not { } account)
        {
            return;
        }

        _referralAccount = null;
        if (AccountFlows.DeleteAccount(account, out var detail))
        {
            Console.WriteLine($"New account deleted: {account.Email}");
        }
        else
        {
            Console.WriteLine($"WARNING: new account {account.Email} (password {account.Password}) could not be deleted: {detail}");
        }
    }
}
