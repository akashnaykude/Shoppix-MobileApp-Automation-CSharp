using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Android;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <param name="Ran">The on-device validation ran (its age-confirmation message is shown).</param>
/// <param name="Kept">The create-password field holds every typed character (masked: same length).</param>
public sealed record PasswordValidation(bool Ran, bool RuleMessageShown, bool MismatchShown, bool Kept);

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

    private List<string> _lastAccessibilityMissing = new();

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

    public bool IsRegistrationScreenVisible(double timeout = 10) =>
        RVisible(Heading, timeout) && RVisible(EmailLabel, timeout);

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
        element.Clear();
        element.SendKeys(email);
    }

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
        element.Clear();
        element.SendKeys(referralCode);
    }

    /// <summary>Lower-case text of the screen used for the validation messages.</summary>
    protected virtual string ValidationTextLower() => PageSourceLower();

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
    /// Fills email, create and confirm password with the age checkbox unticked and taps Continue: only the on-device
    /// validation runs (nothing is sent, so no account and no stage registration limit). The age message proves the
    /// validation ran; the password rule message tells whether the password was rejected
    /// (Android: inline "Your password must consist of...", iOS: "Please check your password").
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
            TypeInto(AppiumBy.XPath("(//android.widget.EditText[@password='true'])[2]"), password);
        }
        else
        {
            EnterCreatePassword(password);
            kept = ValueMatches(CreatePasswordValue(), password);
            EnterConfirmPassword(password);
        }

        if (email is not null)
        {
            SetAgeCheckboxState(false);
        }

        TapContinue();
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

        return new PasswordValidation(
            Ran: src.Contains("please confirm"),
            RuleMessageShown: src.Contains("must consist of at least 8 characters") || src.Contains("please check your password"),
            MismatchShown: src.Contains("passwords do not match") || src.Contains("confirm password are different"),
            Kept: kept);
    }

    public virtual string GetEmailValue() => (Attr(RFind(EmailInput, 4), "text") ?? "").Trim();

    public virtual string GetReferralValue() => (Attr(RFind(ReferralInput, 4), "text") ?? "").Trim();

    private bool IsPasswordMasked(By locator)
    {
        try
        {
            var element = RFind(locator, 4);
            var attrPassword = AttrLower(element, "password") == "true";
            var textValue = Attr(element, "text") ?? "";
            return attrPassword || textValue.Contains('\u2022');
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
            var isVisibleAttr = AttrLower(element, "password") == "false";
            var value = (Attr(element, "text") ?? "").Trim();
            return isVisibleAttr && value == expected;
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
            var isMaskedAttr = AttrLower(element, "password") == "true";
            var value = (Attr(element, "text") ?? "").Trim();
            return isMaskedAttr || value != plain;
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

    public bool IsContinueButtonEnabled()
    {
        ScrollToText("Continue");
        try
        {
            var button = RFind(ContinueButton, 3);
            var buttonEnabled = AttrLower(button, "enabled") == "true";
            var buttonClickable = AttrLower(button, "clickable") == "true";
            if (buttonEnabled && buttonClickable)
            {
                return true;
            }
        }
        catch
        {
            // fall through
        }

        try
        {
            var cta = RFind(ContinueCta, 3);
            return AttrLower(cta, "enabled") == "true";
        }
        catch
        {
            return false;
        }
    }

    public void TapFacebookRegistration()
    {
        ScrollToText("or register with");
        RClickable(FacebookButton, 8).Click();
    }

    public bool IsEmailFormatErrorVisible()
    {
        RestoreRegistrationTop(3);
        if (RVisible(EmailInvalidError, 2))
        {
            return true;
        }

        var src = PageSourceLower();
        // Android: "...invalid...email..."; iOS: "Please enter a valid email address".
        return (src.Contains("invalid") && src.Contains("email")) || src.Contains("valid email address");
    }

    public bool IsEmailRequiredErrorVisible()
    {
        RestoreRegistrationTop(3);
        if (RVisible(EmailRequiredError, 2))
        {
            return true;
        }

        var src = PageSourceLower();
        // iOS surfaces the same "Please enter a valid email address" copy for an empty email.
        return src.Contains("please enter an email") || src.Contains("please enter email")
            || src.Contains("valid email address");
    }

    public bool IsPasswordStrengthErrorVisible()
    {
        if (RVisible(PasswordWeakError, 2) || RVisible(PasswordPolicyError, 2))
        {
            return true;
        }

        var src = PageSourceLower();
        return src.Contains("please check your password") || src.Contains("at least 8 characters");
    }

    public bool IsPasswordMismatchErrorVisible()
    {
        if (RVisible(PasswordMismatchError, 2))
        {
            return true;
        }

        var src = PageSourceLower();
        // Android: "...confirm password are different"; iOS: "Passwords do not match".
        return src.Contains("confirm password are different") || src.Contains("passwords do not match");
    }

    public bool IsCreatePasswordRequiredErrorVisible()
    {
        var src = PageSourceLower();
        if (src.Contains("please check your password"))
        {
            var val = (Attr(RFind(CreatePasswordInput, 3), "text") ?? "").Trim();
            return val == "";
        }

        return false;
    }

    public bool IsConfirmPasswordRequiredErrorVisible()
    {
        var src = PageSourceLower();
        if (src.Contains("confirm password") && src.Contains("different"))
        {
            return false;
        }

        try
        {
            var element = RFind(ConfirmPasswordInput, 3);
            var invalid = AttrLower(element, "contentInvalid") == "true";
            var val = (Attr(element, "text") ?? "").Trim();
            return invalid && val == "";
        }
        catch
        {
            return false;
        }
    }

    public bool IsReferralOptional()
    {
        var src = PageSourceLower();
        return src.Contains("referral") && !src.Contains("invalid referral") && !src.Contains("please enter referral");
    }

    public bool IsConsentRequiredErrorVisible()
    {
        if (RVisible(ConsentRequiredError, 2))
        {
            return true;
        }

        var src = PageSourceLower();
        // Android: "please confirm you are aged 18 or older";
        // iOS: "Please confirm that you are 18 years of age or older and agree to...".
        return src.Contains("please confirm you are aged 18 or older")
            || src.Contains("18 years of age or older");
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

    public virtual bool IsAlreadyRegisteredAlertVisible() =>
        RVisible(OopsTitle, 3) && RVisible(AlreadyRegisteredMessage, 3);

    public virtual void DismissAlreadyRegisteredAlert() => RClickable(OopsOkText, 5).Click();

    public bool IsFacebookAuthFlowDisplayed()
    {
        if (IsAlreadyRegisteredAlertVisible())
        {
            return true;
        }

        var src = PageSourceLower();
        if (src.Contains("facebook") && (src.Contains("continue") || src.Contains("log in")))
        {
            return true;
        }

        return !IsRegistrationScreenVisible(1);
    }

    public bool HasBasicAccessibilityLabels()
    {
        ScrollToText("Welcome to Shoppix");
        var checks = new List<(string Name, bool Ok)>
        {
            ("back_button", IsBackButtonVisible(3)),
            ("logo", IsLogoVisible(3)),
            ("heading", IsHeadingVisible(3)),
            ("email_label_or_placeholder", IsEmailLabelVisible(3) || IsEmailPlaceholderVisible(3)),
            ("create_password_label_or_placeholder", IsCreatePasswordLabelVisible(3) || IsCreatePasswordPlaceholderVisible(3)),
            ("confirm_password_label_or_placeholder", IsConfirmPasswordLabelVisible(3) || IsConfirmPasswordPlaceholderVisible(3)),
        };

        ScrollToText("Have a referral code");
        checks.Add(("referral_label", IsReferralLabelVisible(3)));
        checks.Add(("referral_placeholder", IsReferralPlaceholderVisible(3)));

        ScrollToText("Continue");
        checks.Add(("age_checkbox", IsAgeCheckboxVisible(3)));
        checks.Add(("terms_text", RVisible(ConsentText, 3) || IsTermsAndConditionsTextVisible()));
        checks.Add(("privacy_text", IsPrivacyPolicyTextVisible()));
        checks.Add(("continue_button", IsContinueButtonVisible(3)));
        checks.Add(("social_registration_text", IsSocialRegistrationTextVisible(3)));
        checks.Add(("facebook_registration", IsFacebookRegistrationVisible(3)));

        _lastAccessibilityMissing = checks.Where(c => !c.Ok).Select(c => c.Name).ToList();
        return _lastAccessibilityMissing.Count == 0;
    }

    public List<string> LastAccessibilityMissing() => new(_lastAccessibilityMissing);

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
