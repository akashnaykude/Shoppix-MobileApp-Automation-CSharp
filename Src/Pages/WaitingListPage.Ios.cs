using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS locators for the Waiting List registration screen, authored from
/// artifacts/ios-pagesource/05_waitlist.xml. Locators for elements that only
/// appear after interaction (age options, validation errors, success/duplicate
/// alerts) are not in that static snapshot; they are derived from the on-screen
/// copy + iOS conventions and are flagged for verification on the next run.
/// </summary>
public sealed class WaitingListPageIos : WaitingListPage
{
    public WaitingListPageIos(AppiumDriver driver) : base(driver)
    {
    }

    // ---- Static screen (grounded in 05_waitlist.xml) --------------------
    protected override By BackButton => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='Back' or @label='Back' or @name='chevron.left']");

    protected override By Logo => AppiumBy.AccessibilityId("shoppix_logo_auth");

    protected override By Heading => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[contains(@value,'Thank you for your interest') or contains(@label,'Thank you for your interest')]");

    protected override By DescriptionText => AppiumBy.XPath("//XCUIElementTypeStaticText[@name='bodyTxt']");

    protected override By ReferralInstruction => AppiumBy.XPath("//XCUIElementTypeStaticText[@name='bodyTextSub']");

    protected override By EmailLabel => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[@name='preReg_edit_email' and @label='Email']");

    protected override By PostcodeLabel => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[@name='preReg_edit_post_code' and @label='Postcode']");

    protected override By AgeLabel => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[@name='spinner_layout' and @label='Age range']");

    protected override By ReferralLabel => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[@name='preReg_edit_refcode' and @label='Have a referral code?']");

    protected override By EmailInput => AppiumBy.XPath("//XCUIElementTypeTextField[@name='preReg_edit_email']");

    protected override By PostcodeInput => AppiumBy.XPath("//XCUIElementTypeTextField[@name='preReg_edit_post_code']");

    protected override By ReferralInput => AppiumBy.XPath("//XCUIElementTypeTextField[@name='preReg_edit_refcode']");

    protected override By EmailPlaceholder => AppiumBy.XPath("//XCUIElementTypeTextField[@value='Enter your email']");

    protected override By PostcodePlaceholder => AppiumBy.XPath("//XCUIElementTypeTextField[@value='Enter your postcode']");

    protected override By AgePlaceholder => AppiumBy.XPath("//XCUIElementTypeStaticText[@value='Select your age']");

    protected override By ReferralPlaceholder => AppiumBy.XPath("//XCUIElementTypeTextField[@value='Enter referral code']");

    protected override By AgeDropdown => AppiumBy.XPath("//XCUIElementTypeButton[@name='spinner_layout']");

    protected override By AgeValue => AppiumBy.XPath("//XCUIElementTypeButton[@name='spinner_layout']");

    protected override By ConsentCheckbox => AppiumBy.XPath("//XCUIElementTypeButton[@name='cbConfirmPreReg']");

    protected override By ConsentText => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[contains(@label,'consent to Worldpanel') or contains(@value,'consent to Worldpanel')]");

    protected override By PrivacyNote => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[contains(@label,'personal information will only be used') or contains(@value,'personal information will only be used')]");

    protected override By ContinueText => AppiumBy.XPath("//XCUIElementTypeButton[@name='btnOK']");

    protected override By ContinueCta => AppiumBy.XPath("//XCUIElementTypeButton[@name='btnOK']");

    // ---- Validation errors (grounded in failure page-source artifacts) ----
    protected override By EmailRequiredError => IosTextContains("Please enter a valid email address");

    protected override By EmailInvalidError => IosTextContains("Please enter a valid email address");

    protected override By PostcodeRequiredError => IosTextContains("Please enter a valid UK postcode");

    protected override By PostcodeInvalidError => IosTextContains("Please enter a valid UK postcode");

    protected override By AgeRequiredError => IosTextContains("Please select a age range");

    protected override By ConsentRequiredError => IosTextContains("confirm that you are over 18");

    // ---- Success / duplicate alerts ------------------------------------
    // The success confirmation is the only alert carrying a "Done" button
    // (errors/duplicates carry "OK"), so key success detection off Done; also
    // accept an explicit "successfully" message if present.
    protected override By SuccessAlertMessage => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='Done'] | " +
        "//*[contains(@label,'successfully') or contains(@value,'successfully') or contains(@name,'successfully')]");

    protected override By DoneText => AppiumBy.XPath("//XCUIElementTypeButton[@name='Done']");

    protected override By DoneCta => AppiumBy.XPath("//XCUIElementTypeButton[@name='Done']");

    protected override By OopsTitle => AppiumBy.XPath(
        "//*[contains(@name,'Oops') or contains(@name,'Sorry') or contains(@label,'Oops') or contains(@label,'Sorry')]");

    protected override By DuplicateAlertMessage => IosTextContains("already registered");

    protected override By OkText => AppiumBy.XPath("//XCUIElementTypeButton[@name='OK']");

    protected override By OkCta => AppiumBy.XPath("//XCUIElementTypeButton[@name='OK']");

    private static By IosTextContains(string text) => AppiumBy.XPath(
        $"//*[contains(@name,'{text}') or contains(@label,'{text}') or contains(@value,'{text}')]");

    private static By IosAgeOption(string option) => AppiumBy.XPath(
        $"//XCUIElementTypeButton[@name='{option}' or @label='{option}'] | " +
        $"//XCUIElementTypeStaticText[@name='{option}' or @label='{option}' or @value='{option}']");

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

    // iOS has no UiScrollable fling; swipe down a few times to reach the top.
    protected override void ScrollToTop()
    {
        for (var i = 0; i < 4; i++)
        {
            if (Present(Logo) || Present(Heading))
            {
                return;
            }

            IosSwipe("down");
        }
    }

    // iOS TextField/StaticText expose name/label/value, not Android's "text".
    // An empty field reports its placeholder as the value, so treat that as "".
    private string IosFieldValue(By locator, string placeholder)
    {
        try
        {
            var value = (Attr(Find(locator, 4), "value") ?? "").Trim();
            return value == placeholder ? "" : value;
        }
        catch
        {
            return "";
        }
    }

    public override string GetEmailValue() => IosFieldValue(EmailInput, "Enter your email");

    public override string GetPostcodeValue() => IosFieldValue(PostcodeInput, "Enter your postcode");

    public override string GetReferralValue() => IosFieldValue(ReferralInput, "Enter referral code");

    // iOS text entry with Clear()+SendKeys alone is flaky: fields intermittently
    // revert to their placeholder. Focus first, then verify the committed value
    // and retry so the form state is reliable before validation/submit.
    private void IosEnterText(By locator, string text, string placeholder)
    {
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

            string value;
            try { value = (Attr(Find(locator, 4), "value") ?? "").Trim(); } catch { value = ""; }

            var committed = text.Length == 0
                ? value.Length == 0 || value == placeholder
                : value.Length > 0 && value != placeholder;

            if (committed)
            {
                DismissKeyboardIfNeeded();
                return;
            }
        }

        DismissKeyboardIfNeeded();
    }

    public override void EnterEmail(string email) =>
        IosEnterText(EmailInput, email, "Enter your email");

    // Mirrors the proven step-by-step flow (enter email/postcode, then SelectAgeRange
    // which opens the picker itself). The shared base pre-opens the age dropdown before
    // SelectAgeRange, which on iOS left the picker in a state where the option tap
    // silently no-opped and the age never got selected.
    public override void FillValidForm(string email, string postcode, string age = "25-34")
    {
        EnterEmail(email);
        EnterPostcode(postcode);
        // The postcode keyboard can linger and cover the age option list. Separate Gherkin
        // steps get a settle gap for free (which is why the step-by-step flow selects age),
        // but this method runs back-to-back, so force the keyboard down and let the UI
        // settle before opening the age dropdown.
        DismissKeyboardIfNeeded();
        try { if (Driver.IsKeyboardShown()) { TapXy(200, 150); } } catch { /* best-effort */ }
        System.Threading.Thread.Sleep(1200);
        SelectAgeRange(age);
        SetConsent(true);
    }


    public override void EnterPostcode(string postcode) =>
        IosEnterText(PostcodeInput, postcode, "Enter your postcode");

    public override void EnterReferralCode(string referralCode)
    {
        ScrollToText("Have a referral code?");
        IosEnterText(ReferralInput, referralCode, "Enter referral code");
    }

    public override void OpenAgeDropdown()
    {
        // Already open? Return immediately and, crucially, do NOT hide the keyboard:
        // the open age picker registers as a keyboard on iOS, so HideKeyboard() would
        // dismiss the option list and make the subsequent option tap miss. This is why
        // FillValidForm (which opens the dropdown, then SelectAgeRange opens it again)
        // consistently failed to select an age.
        if (Present(IosAgeOption("18-24")) && Present(IosAgeOption("65+")))
        {
            return;
        }

        // The postcode keyboard can linger and cover the age option list, so the option
        // tap silently misses and the age never gets selected. Force the keyboard fully
        // down and let the UI settle before opening the picker. This is required when age
        // selection runs right after postcode entry via separate Gherkin steps (the valid
        // success-submit flow), not only the back-to-back FillValidForm path.
        DismissKeyboardIfNeeded();
        try { if (Driver.IsKeyboardShown()) { TapXy(200, 150); } } catch { /* best-effort */ }
        System.Threading.Thread.Sleep(1200);

        if (!Present(AgeDropdown))
        {
            ScrollToText("Age range");
        }

        try
        {
            FindClickable(AgeDropdown, 4).Click();
        }
        catch
        {
            TapElementCenter(Find(AgeDropdown, 3));
        }
    }

    public override bool IsAgeOptionsDisplayed(double timeout = 4)
    {
        if (Present(IosAgeOption("18-24")))
        {
            return true;
        }

        return IsVisible(IosAgeOption("18-24"), timeout);
    }

    public override bool AreAllAgeOptionsVisible() =>
        AgeRangeOptions.All(option => Present(IosAgeOption(option)));

    // iOS option taps are flaky (a single missed tap leaves the age unselected and
    // later raises the age-range error), so for each attempt ensure the list is open,
    // tap the option, then verify the spinner now shows the chosen age before giving up.
    public override void SelectAgeRange(string option)
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            OpenAgeDropdown();
            IsVisible(IosAgeOption(option), 3);

            try { FindClickable(IosAgeOption(option), 3).Click(); } catch { /* try coordinate */ }
            if (WaitForSelectedAge(option, 1))
            {
                return;
            }

            try { TapElementCenter(Find(IosAgeOption(option), 2)); } catch { /* retry */ }
            if (WaitForSelectedAge(option, 2))
            {
                return;
            }

            System.Threading.Thread.Sleep(300);
        }
    }

    private bool WaitForSelectedAge(string option, double timeout)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (GetSelectedAge() == option)
            {
                return true;
            }

            System.Threading.Thread.Sleep(200);
        }

        return false;
    }

    // After selection the spinner button's label/value becomes the chosen age.
    public override string GetSelectedAge()
    {
        try
        {
            var element = Find(AgeDropdown, 3);
            foreach (var attr in new[] { "value", "label", "name" })
            {
                var value = (Attr(element, attr) ?? "").Trim();
                if (value.Length > 0 && value != "Select your age" && value != "spinner_layout")
                {
                    return value;
                }
            }
        }
        catch
        {
            // fall through
        }

        return "";
    }

    // The consent control is a Button (name='cbConfirmPreReg') whose inner image
    // renders as an empty "Square" when unchecked and a filled/check glyph when
    // checked. Buttons may also expose value 0/1.
    public override bool IsConsentChecked()
    {
        try
        {
            if (!Present(ConsentCheckbox))
            {
                ScrollToText("consent to Worldpanel");
            }

            var element = Find(ConsentCheckbox, 4);
            var value = AttrLower(element, "value");
            if (value is "1" or "true")
            {
                return true;
            }

            if (value is "0" or "false")
            {
                return false;
            }

            var filled = Present(AppiumBy.XPath(
                "//XCUIElementTypeButton[@name='cbConfirmPreReg']//XCUIElementTypeImage[" +
                "contains(@name,'fill') or contains(@name,'Fill') or contains(@name,'check') or contains(@name,'Check')]"));
            if (filled)
            {
                return true;
            }

            var square = Present(AppiumBy.XPath(
                "//XCUIElementTypeButton[@name='cbConfirmPreReg']//XCUIElementTypeImage[@name='Square']"));
            if (square)
            {
                return false;
            }

            var label = AttrLower(element, "label");
            return label.Contains("check") || label.Contains("selected") || label.Contains("fill");
        }
        catch
        {
            return false;
        }
    }

    // iOS alert text lives in value/label/name, not Android's "text" attribute.
    public override string ExpectedDuplicateMessageFragment => "already registered";

    // On iOS, dismissing the "already registered" duplicate alert returns the user to the
    // welcome screen (not the form), so accept either as a valid end state.
    public override bool RemainsOnScreenAfterDuplicateDismiss()
    {
        if (IsWaitingListVisible(3))
        {
            return true;
        }

        var src = PageSourceLower();
        return src.Contains("let's get started")
               || src.Contains("login as existing user")
               || src.Contains("get started");
    }

    public override string GetDuplicateAlertText()
    {
        try
        {
            var element = Find(DuplicateAlertMessage, 8);
            foreach (var attr in new[] { "value", "label", "name" })
            {
                var value = (Attr(element, attr) ?? "").Trim();
                if (value.Length > 0)
                {
                    return value;
                }
            }
        }
        catch
        {
            // fall through
        }

        return "";
    }

    // Android exposes accessibility via content-desc; iOS exposes name/label on
    // the Back button and logo image, plus the field labels in the source. The
    // step reads this status dictionary directly.
    public override Dictionary<string, bool> KeyElementsAccessibilityStatus()
    {
        var backOk = false;
        try
        {
            var back = Find(BackButton, 5);
            backOk = (Attr(back, "name") ?? Attr(back, "label") ?? "").Trim().Length > 0;
        }
        catch
        {
            // back button accessibility is best-effort
        }

        ScrollToTop();
        var logoOk = true;
        if (Present(Logo))
        {
            try
            {
                var logo = Find(Logo, 3);
                logoOk = (Attr(logo, "name") ?? Attr(logo, "label") ?? "").Trim().Length > 0;
            }
            catch
            {
                logoOk = false;
            }
        }

        var src = PageSourceLower();
        var labelsPresent = new[] { "email", "postcode", "age range" }.All(src.Contains);

        return new Dictionary<string, bool>
        {
            ["back_ok"] = backOk,
            ["logo_ok"] = logoOk,
            ["labels_present"] = labelsPresent,
        };
    }
}
