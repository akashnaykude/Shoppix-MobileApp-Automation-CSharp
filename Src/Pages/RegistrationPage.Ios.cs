using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS locators for the Registration screen, authored from
/// artifacts/ios-pagesource/04_registration.xml.
/// </summary>
public sealed class RegistrationPageIos : RegistrationPage
{
    private const string CreatePwName = "registration_edit_text_password";
    private const string ConfirmPwName = "registration_edit_text_confirm_password";

    public RegistrationPageIos(AppiumDriver driver) : base(driver)
    {
    }

    private static readonly System.Text.RegularExpressions.Regex VisibleStaticText =
        new("<XCUIElementTypeStaticText\\b[^>]*visible=\"true\"[^>]*>", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static readonly System.Text.RegularExpressions.Regex Label =
        new("\\blabel=\"([^\"]*)\"", System.Text.RegularExpressions.RegexOptions.Compiled);

    // iOS page sources keep hidden copies of earlier messages: only visible texts count.
    protected override string ValidationTextLower() => string.Join("\n", VisibleStaticText.Matches(PageSource())
        .Select(m => System.Net.WebUtility.HtmlDecode(Label.Match(m.Value).Groups[1].Value))).ToLowerInvariant();

    protected override By Logo => IosText("shoppix_logo_auth");

    protected override By Heading => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'Welcome to Shoppix') or contains(@label,'Welcome to Shoppix'))]");

    protected override By Subtitle => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'Start snapping receipts') or contains(@label,'Start snapping receipts')) and (contains(@name,'earning rewards') or contains(@label,'earning rewards'))]");

    protected override By BackButton => AppiumBy.XPath("//XCUIElementTypeButton[(@name='chevron.left' or @label='chevron.left') or @label='Back' or (@name='Back' or @label='Back')]");

    protected override By EmailLabel => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(@name='registration_edit_text_email' or @label='registration_edit_text_email') and @label='Email']");

    protected override By CreatePasswordLabel => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[@label='Create password']");

    protected override By ConfirmPasswordLabel => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[@label='Confirm password']");

    protected override By ReferralLabel => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[contains(@label,'Have a referral code')]");

    protected override By EmailInput => AppiumBy.XPath(
        "//XCUIElementTypeTextField[(@name='registration_edit_text_email' or @label='registration_edit_text_email')]");

    protected override By CreatePasswordInput => AppiumBy.XPath(
        "//XCUIElementTypeSecureTextField[(@name='registration_edit_text_password' or @label='registration_edit_text_password')] | //XCUIElementTypeTextField[(@name='registration_edit_text_password' or @label='registration_edit_text_password')]");

    protected override By ConfirmPasswordInput => AppiumBy.XPath(
        "//XCUIElementTypeSecureTextField[(@name='registration_edit_text_confirm_password' or @label='registration_edit_text_confirm_password')] | //XCUIElementTypeTextField[(@name='registration_edit_text_confirm_password' or @label='registration_edit_text_confirm_password')]");

    protected override By ReferralInput => AppiumBy.XPath(
        "//XCUIElementTypeTextField[(@name='registration_edit_text_referral_code' or @label='registration_edit_text_referral_code')]");

    protected override By EmailPlaceholder => AppiumBy.XPath(
        "//XCUIElementTypeTextField[@value='Enter your email']");

    protected override By CreatePasswordPlaceholder => AppiumBy.XPath(
        "//*[(@name='registration_edit_text_password' or @label='registration_edit_text_password') and @value='Create your password']");

    protected override By ConfirmPasswordPlaceholder => AppiumBy.XPath(
        "//*[(@name='registration_edit_text_confirm_password' or @label='registration_edit_text_confirm_password') and @value='Confirm your password']");

    protected override By ReferralPlaceholder => AppiumBy.XPath(
        "//XCUIElementTypeTextField[@value='Enter referral code']");

    protected override By CreatePasswordToggle => AppiumBy.XPath(
        "//XCUIElementTypeButton[(@name='registration_edit_text_password' or @label='registration_edit_text_password')]");

    protected override By ConfirmPasswordToggle => AppiumBy.XPath(
        "//XCUIElementTypeButton[(@name='registration_edit_text_confirm_password' or @label='registration_edit_text_confirm_password')]");

    protected override By AgeCheckbox => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='terms_accepted_checkbox' or @name='signup_checkbox_terms']");

    protected override By ConsentText => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'Terms') or contains(@label,'Terms')) and (contains(@name,'Privacy Policy') or contains(@label,'Privacy Policy'))]");

    protected override By ContinueText => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='registration_button_done' or @name='signup_button_continue']");

    protected override By ContinueCta => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='registration_button_done' or @name='signup_button_continue']");

    protected override By ContinueButton => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='registration_button_done' or @name='signup_button_continue']");

    protected override By SocialRegText => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'or register with') or contains(@label,'or register with'))]");

    protected override By FacebookButton => AppiumBy.XPath(
        "//XCUIElementTypeButton[(@name='Continue with Facebook' or @label='Continue with Facebook')]");

    protected override By TermsScreenTitle => AppiumBy.XPath(
        "//*[(@name='Terms and Conditions' or @label='Terms and Conditions') or (@name='Terms & Conditions' or @label='Terms & Conditions') or @label='Terms and Conditions' or @label='Terms & Conditions']");

    protected override By PrivacyScreenTitle => AppiumBy.XPath(
        "//*[@name='Privacy Policy' or @label='Privacy Policy']");

    protected override By LegalWebview => AppiumBy.XPath("//XCUIElementTypeWebView");

    protected override By OopsTitle => AppiumBy.XPath(
        "//*[(contains(@name,'Sorry') or contains(@label,'Sorry')) or contains(@label,'Sorry') or (contains(@name,'Oops') or contains(@label,'Oops')) or contains(@label,'Oops')]");

    protected override By AlreadyRegisteredMessage => AppiumBy.XPath(
        "//*[(contains(@name,'already in use') or contains(@label,'already in use')) or contains(@label,'already in use') or contains(@value,'already in use') or (contains(@name,'already registered') or contains(@label,'already registered'))]");

    protected override By OopsOkText => AppiumBy.XPath("//XCUIElementTypeButton[(@name='OK' or @label='OK')]");

    private static By SecureByName(string name) =>
        AppiumBy.XPath($"//XCUIElementTypeSecureTextField[@name='{name}']");

    private static By PlainByName(string name) =>
        AppiumBy.XPath($"//XCUIElementTypeTextField[@name='{name}']");

    private void IosSwipe(string direction)
    {
        try
        {
            Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = direction });
        }
        catch
        {
            // best-effort
        }
    }

    public override string GetEmailValue()
    {
        try
        {
            return (Attr(Find(EmailInput, 5), "value") ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }

    public override string GetReferralValue()
    {
        try
        {
            return (Attr(Find(ReferralInput, 5), "value") ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }

    // iOS text entry with Clear()+SendKeys alone is flaky: fields intermittently
    // revert to their placeholder. Click to focus first, then verify the committed
    // value and retry so the form state is reliable before validation/submit.
    // Returns the committed value ("" when empty). The secure-field keyboard has no dismiss key, so closing it is only
    // attempted when asked (~0.6s per field on BrowserStack, run reg_speed_ios_bs_run1).
    private string IosEnterText(By locator, string text, string placeholder, bool dismissKeyboard = true)
    {
        var value = "";
        for (var attempt = 0; attempt < 3; attempt++)
        {
            AppiumElement element;
            try
            {
                element = Find(locator, 8);
            }
            catch
            {
                continue;
            }

            try { element.Click(); } catch { /* focus best-effort */ }
            try { element.Clear(); } catch { /* clear best-effort */ }

            if (text.Length > 0)
            {
                try { element.SendKeys(text); } catch { /* retry on next pass */ }
            }

            try { value = Attr(Find(locator, 4), "value") ?? ""; } catch { value = ""; }
            if (value.Trim() == placeholder)
            {
                value = "";
            }

            var committed = text.Length == 0 ? value.Trim().Length == 0 : value.Trim().Length > 0;
            if (committed)
            {
                break;
            }
        }

        if (dismissKeyboard)
        {
            DismissKeyboardIfNeeded();
        }

        return value;
    }

    public override void EnterEmail(string email) =>
        IosEnterText(EmailInput, email, "Enter your email");

    public override void EnterCreatePassword(string password) =>
        IosEnterText(CreatePasswordInput, password, "Create your password");

    // One read-back and no keyboard dismissal: TapContinue's scroll closes the keyboard.
    protected override bool TypeCreatePasswordKept(string password) =>
        ValueMatches(IosEnterText(CreatePasswordInput, password, "Create your password", dismissKeyboard: false), password);

    public override void EnterConfirmPassword(string password) =>
        IosEnterText(ConfirmPasswordInput, password, "Confirm your password");

    public override void EnterReferralCode(string referralCode)
    {
        ScrollToText("Have a referral code");
        IosEnterText(ReferralInput, referralCode, "Enter referral code");
    }

    // iOS StaticText exposes name/label/value, not the Android "text" attribute.
    public override bool IsTermsAndConditionsTextVisible()
    {
        ScrollToText("agree to the");
        return IosConsentText().Contains("Terms & Conditions") || IosConsentText().Contains("Terms and Conditions");
    }

    public override bool IsPrivacyPolicyTextVisible()
    {
        ScrollToText("agree to the");
        return IosConsentText().Contains("Privacy Policy");
    }

    private string IosConsentText()
    {
        try
        {
            var consent = Find(ConsentText, 4);
            foreach (var attr in new[] { "name", "label", "value" })
            {
                var v = Attr(consent, attr) ?? "";
                if (v.Contains("Privacy Policy"))
                {
                    return v;
                }
            }

            return Attr(consent, "name") ?? "";
        }
        catch
        {
            return "";
        }
    }

    // iOS secure-field behaviour: a masked password is an XCUIElementTypeSecureTextField;
    // tapping "Show" swaps it for a plain XCUIElementTypeTextField holding the visible value.
    public override bool IsCreatePasswordMasked() => Present(SecureByName(CreatePwName));

    public override bool IsConfirmPasswordMasked() => Present(SecureByName(ConfirmPwName));

    private bool IosPasswordVisibleAs(string name, string expected)
    {
        if (Present(SecureByName(name)))
        {
            return false;
        }

        return FindAll(PlainByName(name)).Any(e => (Attr(e, "value") ?? "").Trim() == expected);
    }

    private bool IosPasswordHiddenFrom(string name, string plain)
    {
        if (Present(SecureByName(name)))
        {
            return true;
        }

        return !FindAll(PlainByName(name)).Any(e => (Attr(e, "value") ?? "").Trim() == plain);
    }

    public override bool WaitUntilCreatePasswordVisibleAs(string expected, double timeout = 2.5) =>
        PollUntil(() => IosPasswordVisibleAs(CreatePwName, expected), timeout);

    public override bool WaitUntilCreatePasswordHiddenFrom(string plain, double timeout = 2.5) =>
        PollUntil(() => IosPasswordHiddenFrom(CreatePwName, plain), timeout);

    public override bool WaitUntilConfirmPasswordVisibleAs(string expected, double timeout = 2.5) =>
        PollUntil(() => IosPasswordVisibleAs(ConfirmPwName, expected), timeout);

    public override bool WaitUntilConfirmPasswordHiddenFrom(string plain, double timeout = 2.5) =>
        PollUntil(() => IosPasswordHiddenFrom(ConfirmPwName, plain), timeout);

    public override bool IsAgeCheckboxVisible(double timeout = 5)
    {
        if (IsVisible(AgeCheckbox, timeout))
        {
            return true;
        }

        ScrollToText("agree to the");
        return IsVisible(AgeCheckbox, timeout);
    }

    public override void TapAgeCheckbox()
    {
        if (!IsVisible(AgeCheckbox, 2))
        {
            ScrollToText("agree to the");
        }

        try
        {
            FindClickable(AgeCheckbox, 6).Click();
        }
        catch
        {
            Find(AgeCheckbox, 4).Click();
        }
    }

    // The accessibility-button checkbox taps reliably on iOS, so the Android
    // relative-layout coordinate fallback is not needed.
    public override void TapAgeCheckboxByRelativeLayout()
    {
    }

    public override bool IsAgeCheckboxSelected()
    {
        try
        {
            var element = Find(AgeCheckbox, 5);
            var value = AttrLower(element, "value");
            if (value is "1" or "true")
            {
                return true;
            }

            if (value is "0" or "false")
            {
                return false;
            }

            var label = AttrLower(element, "label");
            if (label.Contains("check") || label.Contains("selected") || label.Contains("tick") || label.Contains("fill"))
            {
                return true;
            }

            // Unchecked state renders as the empty "Square" glyph.
            return label.Length > 0 && !label.Contains("square");
        }
        catch
        {
            return false;
        }
    }

    public override bool RestoreRegistrationTop(double timeout = 5)
    {
        if (IsHeadingVisible(1.2))
        {
            return true;
        }

        for (var i = 0; i < 8; i++)
        {
            IosSwipe("down");
            if (IsHeadingVisible(1.2))
            {
                return true;
            }
        }

        return IsHeadingVisible(timeout);
    }

    public override void TapContinue()
    {
        // The secure-field keyboard has no dismiss key (WDA cannot hide it); a swipe closes any keyboard. The button sits
        // at the bottom edge of the initial fold, so the form is only scrolled further when it is not fully on screen.
        if (KeyboardShown())
        {
            try
            {
                Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = "up" });
            }
            catch
            {
                // the scroll below still reveals the button
            }
        }

        if (!IsFullyOnScreen(ContinueButton))
        {
            ScrollToText("or register with");
        }

        var buttons = Driver.FindElements(ContinueButton);
        if (buttons.Count > 0)
        {
            buttons[0].Click();
            return;
        }

        FindClickable(ContinueButton, 8).Click();
    }

    private bool IsFullyOnScreen(By locator)
    {
        try
        {
            var buttons = Driver.FindElements(locator);
            if (buttons.Count == 0)
            {
                return false;
            }

            var rect = buttons[0].Rect;
            var height = Driver.Manage().Window.Size.Height;
            // Above the bottom area where the home indicator / keyboard edge sit.
            return rect.Y > 0 && rect.Bottom < height - 40;
        }
        catch
        {
            return false;
        }
    }

    public override void ScrollToTermsAndConditionsLink() => ScrollToText("agree to the");

    public override void ScrollToPrivacyPolicyLink() => ScrollToText("agree to the");

    public override bool IsTermsScreenVisible(double timeout = 8) =>
        IsVisible(TermsScreenTitle, timeout) || IosOnLegalScreen(timeout);

    public override bool IsPrivacyScreenVisible(double timeout = 8) =>
        IsVisible(PrivacyScreenTitle, timeout) || IosOnLegalScreen(timeout);

    // We have navigated off registration (no Continue button) onto a legal page
    // (webview, or the registration heading is gone).
    private bool IosOnLegalScreen(double timeout)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (!Present(ContinueButton) && (Present(LegalWebview) || !Present(Heading)))
            {
                return true;
            }

            System.Threading.Thread.Sleep(200);
        }

        return false;
    }

    public override bool TapTermsAndConditionsTextSimple() => IosTapConsentLink("terms");

    public override bool TapPrivacyPolicyTextSimple() => IosTapConsentLink("privacy");

    // The consent sentence is a single StaticText that ends with
    // "...Terms & Conditions and Privacy Policy". Tap the region of the element
    // where the relevant link words sit, then confirm the legal screen opened.
    private bool IosTapConsentLink(string which)
    {
        ScrollToText("agree to the");

        // Preferred: the consent sentence exposes dedicated tappable Link elements
        // (name="shoppixemail://terms" / "shoppixemail://privacy"). Tapping that element
        // directly is far more reliable than tapping coordinates inside the StaticText.
        var linkLocator = which == "terms"
            ? AppiumBy.XPath("//XCUIElementTypeLink[(@name='shoppixemail://terms' or @label='shoppixemail://terms') or @label='Terms & Conditions']")
            : AppiumBy.XPath("//XCUIElementTypeLink[(@name='shoppixemail://privacy' or @label='shoppixemail://privacy') or @label='Privacy Policy']");
        try
        {
            var links = FindAll(linkLocator);
            if (links.Count > 0)
            {
                TapElementCenter(links[0]);
                var hit = IosDetectLegalScreen(3);
                if (hit == which || hit == "legal")
                {
                    return true;
                }

                if (hit.Length > 0 && hit != which)
                {
                    IosCloseLegalScreen();
                    ScrollToText("agree to the");
                }
            }
        }
        catch
        {
            // fall through to the coordinate heuristic below
        }

        AppiumElement consent;
        try
        {
            consent = Find(ConsentText, 5);
        }
        catch
        {
            return false;
        }

        var loc = consent.Location;
        var size = consent.Size;

        // Per the live screen: the sentence wraps to 3 lines. "Terms & Conditions"
        // is on the middle line; "Privacy Policy" is alone on the LAST line, LEFT
        // side. (Earlier attempts tapped the last-line right = empty space.)
        (double XRatio, double YRatio)[] points = which == "terms"
            ? new[] { (0.55, 0.5), (0.45, 0.5), (0.65, 0.5), (0.50, 0.5), (0.35, 0.5) }
            : new[] { (0.18, 0.83), (0.14, 0.83), (0.22, 0.83), (0.18, 0.72), (0.12, 0.83), (0.25, 0.80) };

        foreach (var (xRatio, yRatio) in points)
        {
            var x = loc.X + (int)(size.Width * xRatio);
            var y = loc.Y + (int)(size.Height * yRatio);
            TapXy(x, y);

            var screen = IosDetectLegalScreen(2.5);
            if (screen == which || screen == "legal")
            {
                return true;
            }

            if (screen.Length > 0 && screen != which)
            {
                IosCloseLegalScreen();
                ScrollToText("agree to the");
            }
        }

        return false;
    }

    private string IosDetectLegalScreen(double timeout)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            // Legal screens open away from registration; the Continue button is gone.
            if (!Present(ContinueButton))
            {
                if (IsVisible(PrivacyScreenTitle, 0.4))
                {
                    return "privacy";
                }

                if (IsVisible(TermsScreenTitle, 0.4))
                {
                    return "terms";
                }

                // A legal page opened (e.g. webview) but without a matched title.
                if (Present(LegalWebview) || !Present(Heading))
                {
                    return "legal";
                }
            }

            Thread.Sleep(200);
        }

        return "";
    }

    private void IosCloseLegalScreen()
    {
        foreach (var name in new[] { "Back", "Done", "Close", "Cancel" })
        {
            var by = AppiumBy.XPath($"//XCUIElementTypeButton[@name='{name}']");
            if (Present(by))
            {
                try
                {
                    Find(by, 3).Click();
                    return;
                }
                catch
                {
                    // try next
                }
            }
        }
    }

    public override bool IsAlreadyRegisteredAlertVisible()
    {
        // The alert is a backend response that can lag a few seconds after Continue,
        // so poll rather than check once. iOS copy: title "Sorry", message
        // "That email is already in use by another Shoppix user".
        // Once a post-registration screen (tutorial "We are Shoppix!" / Skip, or the home Menu)
        // is showing, registration succeeded and the alert can no longer appear: stop waiting.
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 20)
        {
            var src = PageSourceLower();
            if (src.Contains("already in use") || src.Contains("already registered"))
            {
                return true;
            }

            if (src.Contains("we are shoppix") || src.Contains("name=\"skip\"") || src.Contains("line.3.horizontal")
                || IsNotificationPermissionAlertShown())
            {
                return false;
            }

            System.Threading.Thread.Sleep(400);
        }

        return false;
    }

    // The native "Would Like to Send You Notifications" prompt appears only after a successful
    // registration. Detect it without accepting it (HomePage.SkipTutorialIfPresent taps "Allow").
    private bool IsNotificationPermissionAlertShown()
    {
        try
        {
            var buttons = Driver.ExecuteScript("mobile: alert", new Dictionary<string, object>
            {
                ["action"] = "getButtons",
            });

            return buttons is System.Collections.IEnumerable list
                && list.Cast<object>().Any(b => string.Equals(b?.ToString(), "Allow", StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return false;
        }
    }

    public override void DismissAlreadyRegisteredAlert()
    {
        try
        {
            FindClickable(OopsOkText, 5).Click();
            return;
        }
        catch
        {
            // fall back to the native alert handler
        }

        try
        {
            Driver.ExecuteScript("mobile: alert", new Dictionary<string, object> { ["action"] = "accept" });
        }
        catch
        {
            // best-effort
        }
    }
}
