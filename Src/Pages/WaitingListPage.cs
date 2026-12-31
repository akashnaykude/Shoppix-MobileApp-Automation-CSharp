using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Android;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Port of src/pages/waiting_list_page.py.</summary>
public abstract class WaitingListPage : BasePage
{
    protected static readonly string[] AgeRangeOptions = { "18-24", "25-34", "35-44", "45-54", "55-64", "65+" };

    protected virtual By BackButton => Pending(nameof(BackButton));
    protected virtual By Logo => Pending(nameof(Logo));
    protected virtual By Heading => Pending(nameof(Heading));
    protected virtual By DescriptionText => Pending(nameof(DescriptionText));
    protected virtual By ReferralInstruction => Pending(nameof(ReferralInstruction));
    protected virtual By EmailLabel => Pending(nameof(EmailLabel));
    protected virtual By PostcodeLabel => Pending(nameof(PostcodeLabel));
    protected virtual By AgeLabel => Pending(nameof(AgeLabel));
    protected virtual By ReferralLabel => Pending(nameof(ReferralLabel));
    protected virtual By EmailInput => Pending(nameof(EmailInput));
    protected virtual By PostcodeInput => Pending(nameof(PostcodeInput));
    protected virtual By ReferralInput => Pending(nameof(ReferralInput));
    protected virtual By EmailPlaceholder => Pending(nameof(EmailPlaceholder));
    protected virtual By PostcodePlaceholder => Pending(nameof(PostcodePlaceholder));
    protected virtual By AgePlaceholder => Pending(nameof(AgePlaceholder));
    protected virtual By ReferralPlaceholder => Pending(nameof(ReferralPlaceholder));
    protected virtual By AgeDropdown => Pending(nameof(AgeDropdown));
    protected virtual By AgeValue => Pending(nameof(AgeValue));
    protected virtual By ConsentCheckbox => Pending(nameof(ConsentCheckbox));
    protected virtual By ConsentText => Pending(nameof(ConsentText));
    protected virtual By PrivacyNote => Pending(nameof(PrivacyNote));
    protected virtual By ContinueText => Pending(nameof(ContinueText));
    protected virtual By ContinueCta => Pending(nameof(ContinueCta));
    protected virtual By EmailRequiredError => Pending(nameof(EmailRequiredError));
    protected virtual By EmailInvalidError => Pending(nameof(EmailInvalidError));
    protected virtual By PostcodeRequiredError => Pending(nameof(PostcodeRequiredError));
    protected virtual By PostcodeInvalidError => Pending(nameof(PostcodeInvalidError));
    protected virtual By AgeRequiredError => Pending(nameof(AgeRequiredError));
    protected virtual By ConsentRequiredError => Pending(nameof(ConsentRequiredError));
    protected virtual By SuccessAlertMessage => Pending(nameof(SuccessAlertMessage));
    protected virtual By DoneText => Pending(nameof(DoneText));
    protected virtual By DoneCta => Pending(nameof(DoneCta));
    protected virtual By OopsTitle => Pending(nameof(OopsTitle));
    protected virtual By DuplicateAlertMessage => Pending(nameof(DuplicateAlertMessage));
    protected virtual By OkText => Pending(nameof(OkText));
    protected virtual By OkCta => Pending(nameof(OkCta));

    protected WaitingListPage(AppiumDriver driver) : base(driver)
    {
    }

    private AppiumElement WFind(By locator, double timeout = 10) => Find(locator, timeout);

    private AppiumElement WClickable(By locator, double timeout = 15) => FindClickable(locator, timeout);

    protected virtual void ScrollToTop()
    {
        try
        {
            Driver.FindElement(AppiumBy.AndroidUIAutomator(
                "new UiScrollable(new UiSelector().scrollable(true)).flingToBeginning(8)"));
        }
        catch
        {
            // best-effort
        }
    }

    private bool Shown(By locator, string? scrollHint = null, double timeout = 4)
    {
        if (Present(locator))
        {
            return true;
        }

        if (scrollHint is not null)
        {
            ScrollToText(scrollHint);
            if (Present(locator))
            {
                return true;
            }
        }

        return IsVisible(locator, timeout);
    }

    public void NavigateFromWelcome()
    {
        var welcome = PageFactory.Welcome();
        if (welcome.IsWelcomeVisible(3))
        {
            welcome.TapEmailRegistrationIcon();
        }
    }

    public bool IsWaitingListVisible(double timeout = 6)
    {
        if (Present(PostcodeLabel))
        {
            return true;
        }

        return IsVisible(PostcodeLabel, timeout);
    }

    public void ResetForm()
    {
        foreach (var locator in new[] { EmailInput, PostcodeInput, ReferralInput })
        {
            try
            {
                WFind(locator, 2).Clear();
            }
            catch
            {
                // best-effort
            }
        }
    }

    public bool IsBackButtonVisible(double timeout = 4) => Shown(BackButton, null, timeout);

    /// <summary>The top-left back button.</summary>
    public void TapBack()
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            IosTapNavBack();
            return;
        }

        WClickable(BackButton, 6).Click();
    }

    public bool IsLogoVisible(double timeout = 4)
    {
        ScrollToTop();
        return Shown(Logo, "Thank you for your interest", timeout);
    }

    public bool IsHeadingVisible(double timeout = 4)
    {
        ScrollToTop();
        return Shown(Heading, "Thank you for your interest", timeout);
    }

    public bool IsDescriptionTextVisible(double timeout = 4)
    {
        ScrollToTop();
        if (Shown(DescriptionText, "high demand", timeout))
        {
            return true;
        }

        var src = PageSourceLower();
        return src.Contains("high demand")
               || src.Contains("waiting list for new shoppix sign-ups")
               || src.Contains("contact you when spaces become available");
    }

    public bool IsReferralInstructionVisible(double timeout = 4)
    {
        ScrollToTop();
        if (Shown(ReferralInstruction, "referral code", timeout))
        {
            return true;
        }

        var src = PageSourceLower();
        return src.Contains("have a valid referral code")
               || (src.Contains("referral code") && src.Contains("join shoppix today"));
    }

    public bool IsEmailLabelVisible(double timeout = 4) => Shown(EmailLabel, null, timeout);

    public bool IsEmailPlaceholderVisible(double timeout = 4) => Shown(EmailPlaceholder, null, timeout);

    public bool IsPostcodeLabelVisible(double timeout = 4) => Shown(PostcodeLabel, "Postcode", timeout);

    public bool IsPostcodePlaceholderVisible(double timeout = 4) => Shown(PostcodePlaceholder, "Enter your postcode", timeout);

    public bool IsAgeLabelVisible(double timeout = 4) => Shown(AgeLabel, "Age range", timeout);

    public bool IsAgeDropdownVisible(double timeout = 4)
    {
        if (Present(AgePlaceholder) || Present(AgeDropdown))
        {
            return true;
        }

        ScrollToText("Age range");
        return Present(AgePlaceholder) || Present(AgeDropdown);
    }

    public bool IsReferralLabelVisible(double timeout = 4) => Shown(ReferralLabel, "Have a referral code?", timeout);

    public bool IsReferralPlaceholderVisible(double timeout = 4) => Shown(ReferralPlaceholder, "Enter referral code", timeout);

    public bool IsConsentCheckboxVisible(double timeout = 4) => Shown(ConsentCheckbox, "consent to Worldpanel", timeout);

    public bool IsConsentTextVisible(double timeout = 4) => Shown(ConsentText, "consent to Worldpanel", timeout);

    public bool IsPrivacyNoteVisible(double timeout = 4) => Shown(PrivacyNote, "personal information", timeout);

    public bool IsContinueButtonVisible(double timeout = 4) => Shown(ContinueText, "Continue", timeout);

    public virtual void EnterEmail(string email)
    {
        var element = WFind(EmailInput, 8);
        element.Clear();
        element.SendKeys(email);
        DismissKeyboardIfNeeded();
    }

    public virtual void EnterPostcode(string postcode)
    {
        var element = WFind(PostcodeInput, 8);
        element.Clear();
        element.SendKeys(postcode);
        DismissKeyboardIfNeeded();
    }

    public virtual void EnterReferralCode(string referralCode)
    {
        ScrollToText("Have a referral code?");
        var element = WFind(ReferralInput, 8);
        element.Click();
        element.Clear();
        if (!string.IsNullOrEmpty(referralCode))
        {
            element.SendKeys(referralCode);
        }
        else
        {
            // Compose text fields sometimes ignore a single Clear() when the field
            // was just populated (seen only in full-suite runs, not in isolation),
            // leaving the previous value behind. Verify the field is actually empty
            // and retry the clear before moving on.
            for (var attempt = 0; attempt < 3 && !string.IsNullOrEmpty(GetReferralValue()); attempt++)
            {
                element.Click();
                element.Clear();
            }
        }
        DismissKeyboardIfNeeded();
    }

    public virtual string GetEmailValue() => (Attr(WFind(EmailInput, 4), "text") ?? "").Trim();

    public virtual string GetPostcodeValue() => (Attr(WFind(PostcodeInput, 4), "text") ?? "").Trim();

    public virtual string GetReferralValue() => (Attr(WFind(ReferralInput, 4), "text") ?? "").Trim();

    public virtual void OpenAgeDropdown()
    {
        DismissKeyboardIfNeeded();
        if (!Present(AgeDropdown) && !Present(AgePlaceholder))
        {
            ScrollToText("Age range");
        }

        try
        {
            WClickable(AgeDropdown, 3).Click();
            return;
        }
        catch
        {
            // fall through
        }

        try
        {
            TapElementCenter(WFind(AgeDropdown, 3));
        }
        catch
        {
            TapElementCenter(WFind(AgePlaceholder, 3));
        }
    }

    private static By AgeOptionLocator(string option) => AppiumBy.XPath($"//android.widget.TextView[@text='{option}']");

    public virtual bool IsAgeOptionsDisplayed(double timeout = 4)
    {
        if (Present(AgeOptionLocator("18-24")))
        {
            return true;
        }

        return IsVisible(AgeOptionLocator("18-24"), timeout);
    }

    public virtual bool AreAllAgeOptionsVisible() => AgeRangeOptions.All(option => Present(AgeOptionLocator(option)));

    public virtual void SelectAgeRange(string option)
    {
        var locator = AgeOptionLocator(option);
        // The popup draws a moment after the dropdown is tapped; reopening meanwhile looks for the field the popup
        // already covers (run and_reg_wl1: option looked up 90 ms after the tap, 3 s timeout).
        if (!Present(locator) && !IsVisible(locator, 2))
        {
            OpenAgeDropdown();
        }

        try
        {
            WClickable(locator, 3).Click();
        }
        catch
        {
            TapElementCenter(WFind(locator, 3));
        }
    }

    public virtual string GetSelectedAge()
    {
        string value;
        try
        {
            value = (Attr(WFind(AgeValue, 3), "text") ?? "").Trim();
        }
        catch
        {
            value = "";
        }

        if (value.Length > 0 && value != "Select your age")
        {
            return value;
        }

        return "";
    }

    public virtual bool IsConsentChecked()
    {
        try
        {
            if (!Present(ConsentCheckbox))
            {
                ScrollToText("consent to Worldpanel");
            }

            var element = WFind(ConsentCheckbox, 4);
            var checkedValue = AttrLower(element, "checked");
            if (checkedValue is "true" or "false")
            {
                return checkedValue == "true";
            }
        }
        catch
        {
            // fall through
        }

        var src = PageSource();
        var match = System.Text.RegularExpressions.Regex.Match(
            src, "class=\"android\\.widget\\.CheckBox\"[^>]*checked=\"(true|false)\"");
        return match.Success && match.Groups[1].Value == "true";
    }

    public void TapConsentCheckbox()
    {
        // A focused field's keyboard (e.g. referral, focused by the age option tap) hides the checkbox and Continue.
        DismissKeyboardIfNeeded();
        // UiScrollable costs 1.3-3 s (3 s and a 404 when the text is already in view, run sanity_v14_1229b): on Android only
        // when the checkbox is not in the tree (iOS keeps elements below the screen in the tree, so it always scrolls).
        if (TestHost.Platform == MobilePlatform.Ios || !Present(ConsentCheckbox))
        {
            ScrollToText("consent to Worldpanel");
        }

        if (!Present(ConsentCheckbox))
        {
            // Not in the tree yet (e.g. the age dropdown still closing, run wl_android_local_run3): scroll further down.
            ScrollToText("Continue");
        }

        try
        {
            WClickable(ConsentCheckbox, 5).Click();
        }
        catch
        {
            try
            {
                TapElementCenter(WFind(ConsentCheckbox, 4));
            }
            catch
            {
                // SetConsent checks the state and taps again
            }
        }
    }

    public void SetConsent(bool expectedChecked, double timeout = 5.0)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (IsConsentChecked() == expectedChecked)
            {
                return;
            }

            TapConsentCheckbox();
            Thread.Sleep(300);
        }
    }

    public void TapContinue()
    {
        DismissKeyboardIfNeeded();
        ScrollToText("Continue");
        try
        {
            WClickable(ContinueCta, 6).Click();
        }
        catch
        {
            // The click can throw after the app already left the form (run te_iosB2: registration opened, then the
            // fallback timed out looking for Continue). Callers check the next screen themselves.
            if (IsWaitingListVisible(1))
            {
                TapElementCenter(WFind(ContinueText, 5));
            }
        }
    }

    public void TapContinueTwice()
    {
        DismissKeyboardIfNeeded();
        ScrollToText("Continue");
        var element = WClickable(ContinueCta, 6);
        element.Click();
        try
        {
            element.Click();
        }
        catch
        {
            // second tap is best-effort
        }
    }

    public virtual void FillValidForm(string email, string postcode, string age = "25-34")
    {
        EnterEmail(email);
        EnterPostcode(postcode);
        OpenAgeDropdown();
        SelectAgeRange(age);
        SetConsent(true);
    }

    public bool IsEmailRequiredErrorVisible(double timeout = 4) => Shown(EmailRequiredError, "Please enter an email address", timeout);

    public bool IsEmailInvalidErrorVisible(double timeout = 4) => Shown(EmailInvalidError, "Please enter a valid email address", timeout);

    public bool IsPostcodeRequiredErrorVisible(double timeout = 4) => Shown(PostcodeRequiredError, "Please enter a postcode", timeout);

    public bool IsPostcodeInvalidErrorVisible(double timeout = 4) => Shown(PostcodeInvalidError, "Please enter a valid postcode", timeout);

    public bool IsPostcodeInvalidErrorPresent() => Present(PostcodeInvalidError);

    public bool IsAgeRequiredErrorVisible(double timeout = 4) => Shown(AgeRequiredError, "Please select age", timeout);

    public bool IsConsentRequiredErrorVisible(double timeout = 4) => Shown(ConsentRequiredError, "confirm that you are over 18", timeout);

    public bool IsAnyErrorOrOopsVisible(double timeout = 6)
    {
        if (IsVisible(OopsTitle, timeout))
        {
            return true;
        }

        foreach (var locator in new[] { EmailInvalidError, PostcodeInvalidError, EmailRequiredError, PostcodeRequiredError })
        {
            if (Present(locator))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsSuccessAlertVisible(double timeout = 25) => IsVisible(SuccessAlertMessage, timeout);

    public bool IsDoneButtonVisible(double timeout = 6) => IsVisible(DoneText, timeout);

    public void TapDone()
    {
        try
        {
            WClickable(DoneCta, 6).Click();
        }
        catch
        {
            TapElementCenter(WFind(DoneText, 5));
        }
    }

    public bool IsDuplicateAlertVisible(double timeout = 20) => IsVisible(DuplicateAlertMessage, timeout);

    // After dismissing the duplicate-waitlist alert, Android keeps the user on the form;
    // iOS returns them to the welcome screen. Each platform defines its valid end state.
    public virtual bool RemainsOnScreenAfterDuplicateDismiss() => IsWaitingListVisible(6);

    // The duplicate-waitlist alert wording differs per platform. Android: "This email
    // address is already on the waitlist."  iOS: "Your email is already registered with
    // us in the waiting list queue." Each platform asserts its own distinctive phrase.
    public virtual string ExpectedDuplicateMessageFragment => "already on the waitlist";

    public virtual string GetDuplicateAlertText()
    {
        try
        {
            return (Attr(WFind(DuplicateAlertMessage, 8), "text") ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }

    public int DuplicateAlertCount() => FindAll(DuplicateAlertMessage).Count;

    public bool IsOkButtonVisible(double timeout = 6) => IsVisible(OkText, timeout);

    public void TapOk()
    {
        try
        {
            WClickable(OkCta, 6).Click();
        }
        catch
        {
            TapElementCenter(WFind(OkText, 5));
        }
    }

    public bool IsAlertDismissed(double timeout = 6)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (!Present(DuplicateAlertMessage) && !Present(OopsTitle))
            {
                return true;
            }

            Thread.Sleep(300);
        }

        return false;
    }

    /// <summary>
    /// Fast, non-blocking dismissal of an unexpected app alert (e.g. the "Sorry"
    /// error alert a bad submit can raise). The alert overlays the form in a
    /// separate window while the form elements stay present-but-hidden, so a
    /// plain visibility check cannot detect it; tap OK (verifying it closes) so a
    /// stray alert never blocks the next interaction.
    /// </summary>
    public void DismissStrayAlert()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            // A success dialog ("Thank you for your interest" + Done) left by an earlier scenario blocks the next one
            // (run wlref_and1): Done leaves it for welcome.
            if (Present(DoneText))
            {
                TapDone();
                Thread.Sleep(600);
                continue;
            }

            if (!Present(OkText) && !Present(OopsTitle))
            {
                return;
            }

            try
            {
                FindClickable(OkCta, 2).Click();
            }
            catch
            {
                try
                {
                    TapElementCenter(Find(OkText, 1));
                }
                catch
                {
                    // best-effort; retry on next pass
                }
            }

            Thread.Sleep(400);
        }
    }
}
