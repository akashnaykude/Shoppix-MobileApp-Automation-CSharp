using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Android;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <param name="Ran">The on-device validation ran (its age-confirmation message is shown).</param>
/// <param name="Kept">The create-password field holds every typed character (masked: same length).</param>
public sealed record PasswordValidation(bool Ran, bool RuleMessageShown, bool Kept);

/// <summary>Port of src/pages/registration_page.py.</summary>
public abstract class RegistrationPage : BasePage
{
    protected virtual By Logo => Pending(nameof(Logo));
    protected virtual By Heading => Pending(nameof(Heading));
    protected virtual By Subtitle => Pending(nameof(Subtitle));
    protected virtual By BackButton => Pending(nameof(BackButton));
    protected virtual By EmailLabel => Pending(nameof(EmailLabel));
    protected virtual By CreatePasswordLabel => Pending(nameof(CreatePasswordLabel));
    protected virtual By ConfirmPasswordLabel => Pending(nameof(ConfirmPasswordLabel));
    protected virtual By ReferralLabel => Pending(nameof(ReferralLabel));
    protected virtual By EmailInput => Pending(nameof(EmailInput));
    protected virtual By CreatePasswordInput => Pending(nameof(CreatePasswordInput));
    protected virtual By ConfirmPasswordInput => Pending(nameof(ConfirmPasswordInput));
    protected virtual By ReferralInput => Pending(nameof(ReferralInput));
    protected virtual By EmailPlaceholder => Pending(nameof(EmailPlaceholder));
    protected virtual By CreatePasswordPlaceholder => Pending(nameof(CreatePasswordPlaceholder));
    protected virtual By ConfirmPasswordPlaceholder => Pending(nameof(ConfirmPasswordPlaceholder));
    protected virtual By ReferralPlaceholder => Pending(nameof(ReferralPlaceholder));
    protected virtual By CreatePasswordToggle => Pending(nameof(CreatePasswordToggle));
    protected virtual By ConfirmPasswordToggle => Pending(nameof(ConfirmPasswordToggle));
    protected virtual By AgeCheckbox => Pending(nameof(AgeCheckbox));
    protected virtual By ConsentText => Pending(nameof(ConsentText));
    protected virtual By ContinueText => Pending(nameof(ContinueText));
    protected virtual By ContinueCta => Pending(nameof(ContinueCta));
    protected virtual By ContinueButton => Pending(nameof(ContinueButton));
    protected virtual By SocialRegText => Pending(nameof(SocialRegText));
    protected virtual By FacebookButton => Pending(nameof(FacebookButton));
    protected virtual By TermsScreenTitle => Pending(nameof(TermsScreenTitle));
    protected virtual By PrivacyScreenTitle => Pending(nameof(PrivacyScreenTitle));
    protected virtual By LegalWebview => Pending(nameof(LegalWebview));
    protected virtual By PasswordWeakError => Pending(nameof(PasswordWeakError));
    protected virtual By PasswordPolicyError => Pending(nameof(PasswordPolicyError));
    protected virtual By PasswordMismatchError => Pending(nameof(PasswordMismatchError));
    protected virtual By EmailRequiredError => Pending(nameof(EmailRequiredError));
    protected virtual By EmailInvalidError => Pending(nameof(EmailInvalidError));
    protected virtual By ConsentRequiredError => Pending(nameof(ConsentRequiredError));
    protected virtual By OopsTitle => Pending(nameof(OopsTitle));
    protected virtual By AlreadyRegisteredMessage => Pending(nameof(AlreadyRegisteredMessage));
    protected virtual By OopsOkText => Pending(nameof(OopsOkText));

    protected RegistrationPage(AppiumDriver driver) : base(driver)
    {
    }

    private AppiumElement RFind(By locator, double timeout = 15) => Find(locator, timeout);

    private AppiumElement RClickable(By locator, double timeout = 15) => FindClickable(locator, timeout);

    private bool RVisible(By locator, double timeout = 6) => IsVisible(locator, timeout);

    public void NavigateToRegistrationIfNeeded()
    {
        if (IsRegistrationScreenVisible(3))
        {
            return;
        }

        var welcome = PageFactory.Welcome();
        if (welcome.IsWelcomeVisible(3))
        {
            welcome.TapEmailRegistrationIcon();
            return;
        }

        var login = PageFactory.Login();
        if (login.IsLoginScreenVisible(3))
        {
            login.TapSignUp();
            return;
        }

        SafeBack();

        if (welcome.IsWelcomeVisible(3))
        {
            welcome.TapEmailRegistrationIcon();
        }
    }

    // iOS sometimes reports the title visible="false" while it is on screen (run fx3_I_auth 01/01/2027: 10 s of
    // displayed=false at y=34): the title in the tree plus the visible Email label is the registration screen.
    public bool IsRegistrationScreenVisible(double timeout = 10) =>
        TestHost.Platform == MobilePlatform.Ios
            ? RVisible(EmailLabel, timeout) && Present(Heading)
            : RVisible(Heading, timeout) && RVisible(EmailLabel, timeout);

    /// <summary>The top-left back button.</summary>
    public void TapBack()
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            IosTapNavBack();
            return;
        }

        RClickable(BackButton, 6).Click();
    }

    /// <summary>
    /// Closes the keyboard so the whole form is visible: the keyboard's own dismiss key when it has one, else (iOS) a tap
    /// on the empty navigation bar centre, the way the change password screen closes it.
    /// </summary>
    public void HideKeyboard()
    {
        DismissKeyboardIfNeeded();
        if (TestHost.Platform != MobilePlatform.Ios || !KeyboardShown())
        {
            return;
        }

        var size = Driver.Manage().Window.Size;
        TapXy(size.Width / 2, size.Height * 92 / 874);
        var sw = Stopwatch.StartNew();
        while (KeyboardShown() && sw.Elapsed.TotalSeconds < 2)
        {
            Thread.Sleep(300);
        }
    }

    public void ResetForm()
    {
        foreach (var locator in new[] { EmailInput, CreatePasswordInput, ConfirmPasswordInput, ReferralInput })
        {
            try
            {
                RFind(locator, 3).Clear();
            }
            catch
            {
                // best-effort
            }
        }
    }

    /// <summary>
    /// While the waiting list is ON, registration is reached only from the waiting list form with a referral code: the
    /// email and the code come filled in and cannot be changed (Android 14.0.0 (1798614205): InvalidElementStateException
    /// on typing, iOS 13.1.0: typing changes nothing; runs rr2_L_auth, fx1_I_auth 01/01/2027).
    /// </summary>
    public bool IsEmailLocked()
    {
        try
        {
            var field = RFind(EmailInput, 3);
            if (!field.Enabled)
            {
                return true;
            }

            if (GetEmailValue().Length == 0)
            {
                return false;
            }

            try
            {
                field.Clear();
            }
            catch (InvalidElementStateException)
            {
                return true;
            }

            return GetEmailValue().Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public bool IsLogoVisible(double timeout = 5) => RVisible(Logo, timeout);

    public bool IsHeadingVisible(double timeout = 5) => RVisible(Heading, timeout);

    public bool IsSubtitleVisible(double timeout = 5) => RVisible(Subtitle, timeout);

    public bool IsBackButtonVisible(double timeout = 5) => RVisible(BackButton, timeout);

    public bool IsEmailLabelVisible(double timeout = 5) => RVisible(EmailLabel, timeout);

    public bool IsEmailPlaceholderVisible(double timeout = 5) => RVisible(EmailPlaceholder, timeout);

    public bool IsCreatePasswordLabelVisible(double timeout = 5) => RVisible(CreatePasswordLabel, timeout);

    public bool IsCreatePasswordPlaceholderVisible(double timeout = 5) => RVisible(CreatePasswordPlaceholder, timeout);

    public bool IsConfirmPasswordLabelVisible(double timeout = 5) => RVisible(ConfirmPasswordLabel, timeout);

    public bool IsConfirmPasswordPlaceholderVisible(double timeout = 5) => RVisible(ConfirmPasswordPlaceholder, timeout);

    public bool IsReferralLabelVisible(double timeout = 5)
    {
        ScrollToText("Have a referral code");
        return RVisible(ReferralLabel, timeout);
    }

    public bool IsReferralPlaceholderVisible(double timeout = 5)
    {
        ScrollToText("Have a referral code");
        return RVisible(ReferralPlaceholder, timeout);
    }

    public virtual bool IsAgeCheckboxVisible(double timeout = 5)
    {
        ScrollToText("I confirm that I am 18 years");
        return RVisible(AgeCheckbox, timeout);
    }

    public bool IsContinueButtonVisible(double timeout = 5)
    {
        ScrollToText("Continue");
        return RVisible(ContinueText, timeout);
    }

    public bool IsSocialRegistrationTextVisible(double timeout = 5)
    {
        ScrollToText("or register with");
        return RVisible(SocialRegText, timeout);
    }

    public bool IsFacebookRegistrationVisible(double timeout = 5)
    {
        ScrollToText("or register with");
        return RVisible(FacebookButton, timeout);
    }

    public virtual void EnterEmail(string email)
    {
        var element = RFind(EmailInput, 8);
        if (IsPrefilledAndLocked(element, email))
        {
            return;
        }

        try
        {
            element.Clear();
            element.SendKeys(email);
        }
        catch (OpenQA.Selenium.InvalidElementStateException) when (string.Equals((element.Text ?? "").Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            // locked with the right email already in it
        }
    }

    /// <summary>
    /// Waiting list form + referral code: the registration form opens with the email and the code filled in and locked
    /// (Android 14.0.0 (1797496376); typing into it fails, run rw_and_f2).
    /// </summary>
    private static bool IsPrefilledAndLocked(OpenQA.Selenium.IWebElement element, string value) =>
        !element.Enabled && string.Equals((element.Text ?? "").Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase);

    public virtual void EnterCreatePassword(string password)
    {
        var element = RFind(CreatePasswordInput, 8);
        element.Clear();
        element.SendKeys(password);
    }

    public virtual void EnterConfirmPassword(string password)
    {
        var element = RFind(ConfirmPasswordInput, 8);
        element.Clear();
        element.SendKeys(password);
    }

    public virtual void EnterReferralCode(string referralCode)
    {
        ScrollToText("Have a referral code");
        var element = RFind(ReferralInput, 8);
        if (IsPrefilledAndLocked(element, referralCode))
        {
            return;
        }

        try
        {
            element.Clear();
            element.SendKeys(referralCode);
        }
        catch (OpenQA.Selenium.InvalidElementStateException) when (string.Equals((element.Text ?? "").Trim(), referralCode.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            // locked with the right code already in it
        }
    }

    /// <summary>Lower-case text of the screen used for the validation messages.</summary>
    protected virtual string ValidationTextLower() => PageSourceLower();

    /// <summary>Types the create password and tells whether the field kept every character.</summary>
    protected virtual bool TypeCreatePasswordKept(string password)
    {
        EnterCreatePassword(password);
        return ValueMatches(CreatePasswordValue(), password);
    }

    /// <summary>Create-password value as the field reports it (masked fields: one bullet per character).</summary>
    public string CreatePasswordValue()
    {
        try
        {
            return FieldValue(RFind(CreatePasswordInput, 4));
        }
        catch
        {
            return "";
        }
    }

    /// <summary>
    /// Fills email and create password with the age checkbox unticked and taps Continue: only the on-device validation runs
    /// (nothing is sent, so no account and no stage registration limit). The age message proves the validation ran; the
    /// password rule message under the create field tells whether the password was rejected (Android: inline "Your
    /// password must consist of...", iOS: "Please check your password"). iOS leaves the confirm field alone: it only adds
    /// a mismatch message there and cost ~2.5s per check (run wfr_ios_bs_run4); the real registration scenario types
    /// special characters into it.
    /// </summary>
    /// <param name="email">Typed (and the age checkbox unticked) only when given: later checks keep the form's email
    /// and the unticked checkbox, so they need no scrolling.</param>
    public PasswordValidation ValidatePasswordWithoutSubmitting(string? email, string password)
    {
        if (email is not null)
        {
            EnterEmail(email);
        }

        bool kept;
        if (TestHost.Platform == MobilePlatform.Android)
        {
            // The index-based field locators count only on-screen EditTexts: after Continue the form stays scrolled
            // down with the email off screen, so the masked fields are located by their password attribute instead
            // (scrolling back up and down again cost ~5s per check).
            var create = AppiumBy.XPath("(//android.widget.EditText[@password='true'])[1]");
            TypeInto(create, password);
            kept = ValueMatches(FieldValue(RFind(create, 4)), password);
            // Android shows a password message for an empty or different confirm too (run reg_speed_android_bs_run1:
            // every valid password looked rejected), so the confirm field gets the same password.
            TypeInto(AppiumBy.XPath("(//android.widget.EditText[@password='true'])[2]"), password);
        }
        else
        {
            kept = TypeCreatePasswordKept(password);
        }

        if (email is not null)
        {
            SetAgeCheckboxState(false);
        }

        TapContinue();
        var src = WaitForValidationText();
        return new PasswordValidation(
            Ran: src.Contains("please confirm"),
            RuleMessageShown: src.Contains("must consist of at least 8 characters") || src.Contains("please check your password"),
            Kept: kept);
    }

    /// <summary>
    /// Fills email, create and confirm password with the age checkbox unticked and taps Continue: only the on-device
    /// validation runs (nothing is sent). Returns the visible validation text (lower case); it contains the age message
    /// ("please confirm ...") when the validation ran.
    /// </summary>
    public string SubmitWithoutAgeAndReadMessages(string? email, string createPassword, string confirmPassword)
    {
        RestoreRegistrationTop(4);
        if (email is not null)
        {
            EnterEmail(email);
        }

        if (TestHost.Platform == MobilePlatform.Android)
        {
            // By the password attribute: index locators shift once the form is scrolled (see ValidatePasswordWithoutSubmitting).
            TypeInto(AppiumBy.XPath("(//android.widget.EditText[@password='true'])[1]"), createPassword);
            TypeInto(AppiumBy.XPath("(//android.widget.EditText[@password='true'])[2]"), confirmPassword);
        }
        else
        {
            EnterCreatePassword(createPassword);
            EnterConfirmPassword(confirmPassword);
        }

        SetAgeCheckboxState(false);
        TapContinue();
        var bottom = WaitForValidationText();
        // The form stays scrolled down to Continue: the email message is off screen until it is scrolled back up.
        RestoreRegistrationTop(4);
        return bottom + "\n" + ValidationTextLower();
    }

    /// <summary>The visible validation text once the age message shows the on-device validation ran (at most 5s).</summary>
    private string WaitForValidationText()
    {
        // The messages of the previous attempt are still shown until the new validation has re-rendered the form.
        Thread.Sleep(400);
        var src = "";
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 5)
        {
            src = ValidationTextLower();
            if (src.Contains("please confirm"))
            {
                break;
            }

            Thread.Sleep(300);
        }

        return src;
    }

    public virtual string GetEmailValue() => (Attr(RFind(EmailInput, 4), "text") ?? "").Trim();

    public virtual string GetReferralValue() => (Attr(RFind(ReferralInput, 4), "text") ?? "").Trim();

    private bool IsPasswordMasked(By locator)
    {
        try
        {
            var element = RFind(locator, 4);
            return IsPasswordFieldMasked(element);
        }
        catch
        {
            return false;
        }
    }

    public virtual bool IsCreatePasswordMasked() => IsPasswordMasked(CreatePasswordInput);

    public virtual bool IsConfirmPasswordMasked() => IsPasswordMasked(ConfirmPasswordInput);

    private void TogglePassword(By locator)
    {
        DismissKeyboardIfNeeded();
        try
        {
            RClickable(locator, 4).Click();
        }
        catch
        {
            RFind(locator, 4).Click();
        }
    }

    public void TapCreatePasswordToggle() => TogglePassword(CreatePasswordToggle);

    public void TapConfirmPasswordToggle() => TogglePassword(ConfirmPasswordToggle);

    private bool IsPasswordVisibleAs(By locator, string expected)
    {
        try
        {
            var element = RFind(locator, 4);
            return IsPasswordFieldShowing(element, expected);
        }
        catch
        {
            return false;
        }
    }

    private bool IsPasswordHiddenFrom(By locator, string plain)
    {
        try
        {
            var element = RFind(locator, 4);
            var value = (Attr(element, "text") ?? "").Trim();
            return IsPasswordFieldMasked(element) || value != plain;
        }
        catch
        {
            return false;
        }
    }

    protected static bool PollUntil(Func<bool> condition, double timeout)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(200);
        }

        return false;
    }

    public virtual bool WaitUntilCreatePasswordVisibleAs(string expected, double timeout = 2.5) =>
        PollUntil(() => IsPasswordVisibleAs(CreatePasswordInput, expected), timeout);

    public virtual bool WaitUntilCreatePasswordHiddenFrom(string plain, double timeout = 2.5) =>
        PollUntil(() => IsPasswordHiddenFrom(CreatePasswordInput, plain), timeout);

    public virtual bool WaitUntilConfirmPasswordVisibleAs(string expected, double timeout = 2.5) =>
        PollUntil(() => IsPasswordVisibleAs(ConfirmPasswordInput, expected), timeout);

    public virtual bool WaitUntilConfirmPasswordHiddenFrom(string plain, double timeout = 2.5) =>
        PollUntil(() => IsPasswordHiddenFrom(ConfirmPasswordInput, plain), timeout);

    public virtual void TapAgeCheckbox()
    {
        ScrollToText("I confirm that I am 18 years");

        try
        {
            Driver.FindElement(AppiumBy.AndroidUIAutomator(
                "new UiSelector().className(\"android.widget.CheckBox\").instance(0)")).Click();
            return;
        }
        catch
        {
            // fall through
        }

        AppiumElement? elem = null;
        try
        {
            RClickable(AgeCheckbox, 5).Click();
            return;
        }
        catch
        {
            try
            {
                elem = RFind(AgeCheckbox, 3);
            }
            catch
            {
                elem = null;
            }
        }

        if (elem is not null)
        {
            var bounds = ParseBounds(Attr(elem, "bounds"));
            if (bounds is not null)
            {
                var (x1, y1, x2, y2) = bounds.Value;
                TapXy((x1 + x2) / 2, (y1 + y2) / 2);
                return;
            }
        }

        var consent = RFind(ConsentText, 5);
        var consentBounds = ParseBounds(Attr(consent, "bounds"));
        if (consentBounds is null)
        {
            throw new InvalidOperationException("Could not resolve consent bounds for checkbox fallback tap");
        }

        var (cx1, cy1, _, cy2) = consentBounds.Value;
        var x = Math.Max(20, cx1 - 80);
        var y = (cy1 + cy2) / 2;
        TapXy(x, y);
    }

    public virtual void TapAgeCheckboxByRelativeLayout()
    {
        ScrollToText("Continue");
        try
        {
            var continueElem = RFind(ContinueText, 4);
            var bounds = ParseBounds(Attr(continueElem, "bounds"));
            if (bounds is null)
            {
                return;
            }

            var (x1, y1, _, _) = bounds.Value;
            TapXy(Math.Max(40, x1 - 350), Math.Max(120, y1 - 170));
        }
        catch
        {
            // best-effort
        }
    }

    public virtual bool IsAgeCheckboxSelected()
    {
        try
        {
            ScrollToText("I confirm that I am 18 years");
            var element = RFind(AgeCheckbox, 5);
            var checkedValue = AttrLower(element, "checked");
            if (checkedValue is "true" or "false")
            {
                return checkedValue == "true";
            }
        }
        catch
        {
            // fall through to source scan
        }

        var src = PageSource();
        var match = System.Text.RegularExpressions.Regex.Match(
            src, "class=\"android\\.widget\\.CheckBox\"[^>]*checked=\"(true|false)\"");
        if (match.Success)
        {
            return match.Groups[1].Value == "true";
        }

        return false;
    }

    public bool WaitUntilAgeCheckboxState(bool expectedSelected, double timeout = 2.5) =>
        PollUntil(() => IsAgeCheckboxSelected() == expectedSelected, timeout);

    public void SetAgeCheckboxState(bool expectedSelected, double timeout = 6.0)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (IsAgeCheckboxSelected() == expectedSelected)
            {
                return;
            }

            TapAgeCheckbox();
            Thread.Sleep(300);

            if (IsAgeCheckboxSelected() == expectedSelected)
            {
                return;
            }

            TapAgeCheckboxByRelativeLayout();
            Thread.Sleep(300);
        }

        if (expectedSelected)
        {
            TapAgeCheckbox();
        }
    }

    private AppiumElement? FindConsentElement(double timeout = 6)
    {
        var locators = new[]
        {
            ConsentText,
            AppiumBy.XPath("//android.widget.TextView[contains(@text, 'agree to the')]"),
            AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Privacy Policy')]"),
            AppiumBy.XPath("//android.widget.TextView[contains(@text, 'Terms')]"),
        };

        foreach (var locator in locators)
        {
            try
            {
                return RFind(locator, timeout);
            }
            catch
            {
                // try next
            }
        }

        try
        {
            return (AppiumElement)Driver.FindElement(AppiumBy.AndroidUIAutomator(
                "new UiScrollable(new UiSelector().scrollable(true)).scrollIntoView(new UiSelector().textContains(\"Privacy Policy\"))"));
        }
        catch
        {
            // fall through
        }

        try
        {
            return (AppiumElement)Driver.FindElement(AppiumBy.AndroidUIAutomator(
                "new UiScrollable(new UiSelector().scrollable(true)).scrollIntoView(new UiSelector().textContains(\"agree to the\"))"));
        }
        catch
        {
            return null;
        }
    }

    public virtual void ScrollToTermsAndConditionsLink() => RevealConsentFully();

    public virtual void ScrollToPrivacyPolicyLink() => RevealConsentFully();

    private void RevealConsentFully()
    {
        if (ConsentFullyVisible())
        {
            return;
        }

        foreach (var target in new[] { "or register with", "Continue", "Privacy Policy" })
        {
            try
            {
                Driver.FindElement(AppiumBy.AndroidUIAutomator(
                    $"new UiScrollable(new UiSelector().scrollable(true)).scrollIntoView(new UiSelector().textContains(\"{target}\"))"));
                return;
            }
            catch
            {
                // try next target
            }
        }
    }

    private bool ConsentFullyVisible()
    {
        var elements = FindAll(ConsentText);
        if (elements.Count == 0)
        {
            return false;
        }

        var bounds = ParseBounds(Attr(elements[0], "bounds"));
        if (bounds is null)
        {
            return false;
        }

        var (_, y1, _, y2) = bounds.Value;
        return (y2 - y1) >= 60;
    }

    private string DetectLegalScreen(double timeout = 2.5)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (FindAll(TermsScreenTitle).Count > 0)
            {
                return "terms";
            }

            if (FindAll(PrivacyScreenTitle).Count > 0)
            {
                return "privacy";
            }

            Thread.Sleep(200);
        }

        return "";
    }

    private bool BackToRegistration(double timeout = 4)
    {
        if (!SafeBack())
        {
            return false;
        }

        return IsRegistrationScreenVisible(timeout);
    }

    public virtual bool TapTermsAndConditionsTextSimple()
    {
        RevealConsentFully();

        var consent = FindConsentElement(4);
        if (consent is null)
        {
            return false;
        }

        var textValue = (Attr(consent, "text") ?? "").Trim();
        var bounds = ParseBounds(Attr(consent, "bounds"));
        if (bounds is null || textValue.Length == 0 || !textValue.ToLowerInvariant().Contains("terms"))
        {
            return false;
        }

        var (x1, y1, x2, y2) = bounds.Value;
        var width = x2 - x1;
        var height = y2 - y1;

        var lineCount = Math.Max(1, (int)Math.Round(height / 66.0));
        (double XRatio, double YRatio)[] termsPoints;
        if (lineCount >= 3)
        {
            termsPoints = new[] { (0.17, 0.83), (0.27, 0.83), (0.82, 0.50), (0.72, 0.50) };
        }
        else if (lineCount == 2)
        {
            termsPoints = new[] { (0.12, 0.75), (0.80, 0.25), (0.70, 0.25) };
        }
        else
        {
            termsPoints = new[] { (0.62, 0.5), (0.70, 0.5) };
        }

        foreach (var (xRatio, yRatio) in termsPoints)
        {
            var x = x1 + (int)(width * xRatio);
            var y = y1 + (int)(height * yRatio);
            TapXy(x, y);
            var screen = DetectLegalScreen(2.0);
            if (screen == "terms")
            {
                return true;
            }

            if (screen == "privacy")
            {
                BackToRegistration(4);
                RevealConsentFully();
            }
        }

        return false;
    }

    public virtual bool TapPrivacyPolicyTextSimple()
    {
        RevealConsentFully();

        var consent = FindConsentElement(4);
        if (consent is null)
        {
            return false;
        }

        var textValue = (Attr(consent, "text") ?? "").Trim();
        var bounds = ParseBounds(Attr(consent, "bounds"));
        if (bounds is null || textValue.Length == 0 || !textValue.ToLowerInvariant().Contains("privacy policy"))
        {
            return false;
        }

        var (x1, y1, x2, y2) = bounds.Value;
        var width = x2 - x1;
        var height = y2 - y1;

        var lineCount = Math.Max(1, (int)Math.Round(height / 66.0));
        (double XRatio, double YRatio)[] privacyPoints;
        if (lineCount >= 3)
        {
            privacyPoints = new[] { (0.74, 0.83), (0.68, 0.83), (0.80, 0.83), (0.60, 0.83) };
        }
        else if (lineCount == 2)
        {
            privacyPoints = new[] { (0.74, 0.75), (0.68, 0.75), (0.82, 0.75) };
        }
        else
        {
            privacyPoints = new[] { (0.80, 0.5), (0.72, 0.5) };
        }

        foreach (var (xRatio, yRatio) in privacyPoints)
        {
            var x = x1 + (int)(width * xRatio);
            var y = y1 + (int)(height * yRatio);
            TapXy(x, y);
            var screen = DetectLegalScreen(2.0);
            if (screen == "privacy")
            {
                return true;
            }

            if (screen == "terms")
            {
                BackToRegistration(4);
                RevealConsentFully();
            }
        }

        return false;
    }

    // The legal screens render their body in a custom view on some builds/devices
    // (no android.webkit.WebView node, e.g. BrowserStack handsets), so confirm the
    // screen via its unique header title plus the legal-screen chrome (Back button),
    // falling back to the WebView when it is present. This keeps the "navigated to
    // the legal screen" assertion intact across devices rather than skipping it.
    public virtual bool IsTermsScreenVisible(double timeout = 8) =>
        RVisible(TermsScreenTitle, timeout) && (RVisible(BackButton, 2) || RVisible(LegalWebview, 2));

    public virtual bool IsPrivacyScreenVisible(double timeout = 8) =>
        RVisible(PrivacyScreenTitle, timeout) && (RVisible(BackButton, 2) || RVisible(LegalWebview, 2));

    public virtual void TapContinue()
    {
        DismissKeyboardIfNeeded();
        ScrollToText("Continue");
        try
        {
            RClickable(ContinueCta, 5).Click();
        }
        catch
        {
            RClickable(ContinueText, 5).Click();
        }
    }

    public void TapFacebookRegistration()
    {
        ScrollToText("or register with");
        RClickable(FacebookButton, 8).Click();
    }

    public virtual bool IsTermsAndConditionsTextVisible()
    {
        RevealConsentFully();
        var consent = FindConsentElement(4);
        var text = consent is not null ? Attr(consent, "text") ?? "" : "";
        return text.Contains("Terms & Conditions") || text.Contains("Terms and Conditions");
    }

    public virtual bool IsPrivacyPolicyTextVisible()
    {
        RevealConsentFully();
        var consent = FindConsentElement(4);
        if (consent is not null && (Attr(consent, "text") ?? "").Contains("Privacy Policy"))
        {
            return true;
        }

        return PageSource().Contains("Privacy Policy");
    }

    // A backend answer: on BrowserStack it can still be loading after several seconds (run reg_speed_android_bs_run2).
    public virtual bool IsAlreadyRegisteredAlertVisible() =>
        RVisible(AlreadyRegisteredMessage, 20) && RVisible(OopsTitle, 2);

    public virtual void DismissAlreadyRegisteredAlert() => RClickable(OopsOkText, 5).Click();

    private void TypeInto(By locator, string text)
    {
        var element = RFind(locator, 8);
        element.Clear();
        element.SendKeys(text);
    }

    public virtual bool RestoreRegistrationTop(double timeout = 5)
    {
        if (IsHeadingVisible(1.2))
        {
            return true;
        }

        try
        {
            Driver.FindElement(AppiumBy.AndroidUIAutomator(
                "new UiScrollable(new UiSelector().scrollable(true)).scrollToBeginning(10)"));
        }
        catch
        {
            // best-effort
        }

        if (IsHeadingVisible(1.8))
        {
            return true;
        }

        var rect = WindowRect(Driver);
        var left = (int)(rect.X + rect.Width * 0.08);
        var top = (int)(rect.Y + rect.Height * 0.24);
        var width = (int)(rect.Width * 0.84);
        var height = (int)(rect.Height * 0.56);

        for (var i = 0; i < 6; i++)
        {
            Driver.ExecuteScript("mobile: scrollGesture", new Dictionary<string, object>
            {
                ["left"] = left,
                ["top"] = top,
                ["width"] = width,
                ["height"] = height,
                ["direction"] = "down",
                ["percent"] = 0.9,
            });
            if (IsHeadingVisible(1.2))
            {
                return true;
            }
        }

        ScrollToText("Welcome to Shoppix");
        return IsHeadingVisible(timeout);
    }

    public bool IsCoreContentVisible()
    {
        var topOk = IsHeadingVisible(5) && IsEmailLabelVisible(5);
        var bottomOk = IsContinueButtonVisible(5);
        return topOk && bottomOk;
    }
}
