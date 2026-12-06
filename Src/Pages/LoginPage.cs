using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Android;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Port of src/pages/login_page.py.</summary>
public abstract class LoginPage : BasePage
{
    protected LoginPage(AppiumDriver driver) : base(driver)
    {
    }

    protected virtual By AppLogo => Pending(nameof(AppLogo));
    protected virtual By WelcomeTitle => Pending(nameof(WelcomeTitle));
    protected virtual By Subtitle => Pending(nameof(Subtitle));
    protected virtual By EmailInput => Pending(nameof(EmailInput));
    protected virtual By PasswordInput => Pending(nameof(PasswordInput));
    protected virtual By PasswordToggle => Pending(nameof(PasswordToggle));
    protected virtual By LoginText => Pending(nameof(LoginText));
    protected virtual By LoginContainer => Pending(nameof(LoginContainer));
    protected virtual By WelcomeLoginCta => Pending(nameof(WelcomeLoginCta));
    protected virtual By AlertTitle => Pending(nameof(AlertTitle));
    protected virtual By AlertOk => Pending(nameof(AlertOk));
    protected virtual By EmailPlaceholder => Pending(nameof(EmailPlaceholder));
    protected virtual By PasswordPlaceholder => Pending(nameof(PasswordPlaceholder));
    protected virtual By EmailLabel => Pending(nameof(EmailLabel));
    protected virtual By PasswordLabel => Pending(nameof(PasswordLabel));
    protected virtual By ForgotPassword => Pending(nameof(ForgotPassword));
    protected virtual By ForgotPasswordHeading => Pending(nameof(ForgotPasswordHeading));
    protected virtual By ForgotPasswordDescription => Pending(nameof(ForgotPasswordDescription));
    protected virtual By BackButton => Pending(nameof(BackButton));
    protected virtual By SocialLoginText => Pending(nameof(SocialLoginText));
    protected virtual By FacebookLogin => Pending(nameof(FacebookLogin));
    protected virtual By SignUpLink => Pending(nameof(SignUpLink));
    protected virtual By SignUpCta => Pending(nameof(SignUpCta));
    protected virtual By EmailRequiredError => Pending(nameof(EmailRequiredError));
    protected virtual By PasswordRequiredError => Pending(nameof(PasswordRequiredError));
    protected virtual By InvalidEmailError => Pending(nameof(InvalidEmailError));
    protected virtual By OopsOk => Pending(nameof(OopsOk));

    private AppiumElement FindPresence(By locator, double timeout = 20) => Find(locator, timeout);

    public void NavigateToLoginIfNeeded()
    {
        DismissOopsIfPresent();

        var src = PageSourceLower();

        if (src.Contains("welcome back!") || src.Contains("enter your email"))
        {
            return;
        }

        if (src.Contains("login as existing user") || src.Contains("let's get started") || src.Contains("lets get started"))
        {
            try
            {
                FindClickable(WelcomeLoginCta, 5).Click();
                FindPresence(WelcomeTitle, 10);
                return;
            }
            catch
            {
                // fall through
            }
        }

        if (IsVisible(WelcomeTitle, 2))
        {
            return;
        }

        if (IsVisible(WelcomeLoginCta, 3))
        {
            FindClickable(WelcomeLoginCta, 4).Click();
            FindPresence(WelcomeTitle, 10);
        }
    }

    public bool IsLoginScreenVisible(double timeout = 10) => IsVisible(WelcomeTitle, timeout);

    /// <summary>
    /// The login screen, with the iOS keyboard closed first: it scrolls the heading out of view (visible="false").
    /// Closing it again after the wait covers a keyboard that only comes up once the screen has settled (e.g. after logout).
    /// </summary>
    public bool IsLoginScreenShown(double timeout = 8)
    {
        HideKeyboard();
        if (IsLoginScreenVisible(timeout))
        {
            return true;
        }

        HideKeyboard();
        return IsLoginScreenVisible(2);
    }

    public bool AreFieldLabelsVisible() => IsVisible(EmailLabel, 6) && IsVisible(PasswordLabel, 6);

    public bool IsEmailFieldReady()
    {
        if (IsVisible(EmailPlaceholder, 2))
        {
            return true;
        }

        try
        {
            var text = (Attr(FindPresence(EmailInput, 5), "text") ?? "").Trim();
            return text.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public bool IsPasswordPlaceholderVisible() => IsVisible(PasswordPlaceholder, 6);

    public void EnterEmail(string email)
    {
        var element = FindPresence(EmailInput, 15);
        element.Clear();
        element.SendKeys(email);
    }

    public void EnterPassword(string password)
    {
        var element = FindPresence(PasswordInput, 15);
        element.Clear();
        element.SendKeys(password);
    }

    /// <summary>Types the password and verifies the field keeps it exactly (value read back: <see cref="BasePage.LastTypedValue"/>).</summary>
    public bool TypePasswordVerified(string password) => TypeVerified(PasswordInput, password);

    public void ResetForm()
    {
        try
        {
            FindPresence(EmailInput, 5).Clear();
        }
        catch
        {
            // best-effort
        }

        try
        {
            FindPresence(PasswordInput, 5).Clear();
        }
        catch
        {
            // best-effort
        }
    }

    public bool TapLogin()
    {
        DismissKeyboardIfNeeded();

        try
        {
            var element = FindPresence(LoginContainer, 2);
            if ((Attr(element, "enabled") ?? "").ToLowerInvariant() != "true")
            {
                return false;
            }

            try
            {
                element.Click();
                return true;
            }
            catch
            {
                FindClickable(LoginContainer, 2).Click();
                return true;
            }
        }
        catch
        {
            // fall through
        }

        try
        {
            FindClickable(LoginText, 2).Click();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool IsLoginButtonEnabled()
    {
        try
        {
            var element = FindPresence(LoginContainer, 6);
            return (Attr(element, "enabled") ?? "").ToLowerInvariant() == "true";
        }
        catch
        {
            return false;
        }
    }

    public void LoginWithCredentials(string email, string password)
    {
        EnterEmail(email);
        EnterPassword(password);
        TapLogin();
    }

    /// <summary>
    /// Logs in after verifying both fields hold exactly the typed values, so a field that silently
    /// drops characters is reported instead of surfacing as a server login error.
    /// Returns false when the password field did not keep the typed value.
    /// </summary>
    public bool LoginWithVerifiedCredentials(string email, string password)
    {
        TypeVerified(EmailInput, email);
        var passwordKept = TypeVerified(PasswordInput, password);
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            // The layout scrolls the Login button above the iOS keyboard; dismissing the keyboard first
            // presses "done", which already submits and makes the following button lookup wait in vain.
            try
            {
                FindClickable(LoginContainer, 3).Click();
            }
            catch
            {
                TapLogin();
            }
        }
        else
        {
            TapLogin();
        }

        return passwordKept;
    }

    public virtual (string Title, string Message) GetInvalidAlert(IReadOnlyList<string> allowedMessages, double timeout = 15)
    {
        FindPresence(AlertTitle, timeout);
        foreach (var message in allowedMessages)
        {
            var locator = AppiumBy.XPath($"//android.widget.TextView[@text=\"{message}\"]");
            if (IsVisible(locator, 3))
            {
                return ("Sorry", message);
            }
        }

        return ("Sorry", "");
    }

    public void DismissInvalidAlert() => FindPresence(AlertOk, 10).Click();

    public bool IsInvalidAlertVisible(double timeout = 5) => IsVisible(AlertTitle, timeout);

    public bool IsLogoVisible(double timeout = 6) => IsVisible(AppLogo, timeout);

    public bool IsHeadingVisible(double timeout = 6) => IsVisible(WelcomeTitle, timeout);

    public bool IsSubtitleVisible(double timeout = 6) => IsVisible(Subtitle, timeout);

    public bool IsEmailLabelVisible(double timeout = 6) => IsVisible(EmailLabel, timeout);

    public bool IsPasswordLabelVisible(double timeout = 6) => IsVisible(PasswordLabel, timeout);

    public bool IsEmailPlaceholderVisible(double timeout = 6) => IsVisible(EmailPlaceholder, timeout);

    public bool IsPasswordToggleVisible(double timeout = 6) => IsVisible(PasswordToggle, timeout);

    public bool IsForgotPasswordVisible(double timeout = 6) => IsVisible(ForgotPassword, timeout);

    public virtual bool IsLoginButtonVisible(double timeout = 6) => IsVisible(LoginText, timeout);

    public virtual bool IsSocialLoginTextVisible(double timeout = 6) => IsVisible(SocialLoginText, timeout);

    public virtual bool IsFacebookLoginButtonVisible(double timeout = 6) => IsVisible(FacebookLogin, timeout);

    public virtual bool IsSignUpLinkVisible(double timeout = 6) => IsVisible(SignUpLink, timeout);

    public virtual string GetEmailValue()
    {
        try
        {
            return (Attr(FindPresence(EmailInput, 5), "text") ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }

    public virtual bool IsPasswordMasked()
    {
        try
        {
            var element = FindPresence(PasswordInput, 5);
            var attrPassword = AttrLower(element, "password") == "true";
            var textValue = Attr(element, "text") ?? "";
            return attrPassword || textValue.Contains('\u2022');
        }
        catch
        {
            return false;
        }
    }

    public void TapPasswordToggle()
    {
        DismissKeyboardIfNeeded();

        try
        {
            FindClickable(PasswordToggle, 4).Click();
            return;
        }
        catch
        {
            // fall through
        }

        var elem = FindPresence(PasswordToggle, 4);
        try
        {
            elem.Click();
        }
        catch
        {
            // best-effort
        }
    }

    public virtual bool IsPasswordVisibleNow()
    {
        try
        {
            return AttrLower(FindPresence(PasswordInput, 5), "password") == "false";
        }
        catch
        {
            return false;
        }
    }

    public string GetPasswordValue()
    {
        try
        {
            return (Attr(FindPresence(PasswordInput, 4), "text") ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }

    public virtual bool IsPasswordVisibleAs(string expectedPassword)
    {
        try
        {
            var element = FindPresence(PasswordInput, 4);
            var isVisibleAttr = AttrLower(element, "password") == "false";
            var value = (Attr(element, "text") ?? "").Trim();
            return isVisibleAttr && value == expectedPassword;
        }
        catch
        {
            return false;
        }
    }

    public virtual bool IsPasswordHiddenFrom(string plainPassword)
    {
        try
        {
            var element = FindPresence(PasswordInput, 4);
            var isMaskedAttr = AttrLower(element, "password") == "true";
            var value = (Attr(element, "text") ?? "").Trim();
            return isMaskedAttr || value != plainPassword;
        }
        catch
        {
            return false;
        }
    }

    public bool WaitUntilPasswordVisibleAs(string expectedPassword, double timeout = 2.5)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (IsPasswordVisibleAs(expectedPassword))
            {
                return true;
            }

            Thread.Sleep(200);
        }

        return false;
    }

    public bool WaitUntilPasswordHiddenFrom(string plainPassword, double timeout = 2.5)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (IsPasswordHiddenFrom(plainPassword))
            {
                return true;
            }

            Thread.Sleep(200);
        }

        return false;
    }

    public void TapForgotPassword()
    {
        // iOS: the keyboard can cover the link (e.g. right after returning to login).
        HideKeyboard();
        FindClickable(ForgotPassword, 8).Click();
    }

    public virtual void TapFacebookLogin() => FindClickable(FacebookLogin, 8).Click();

    /// <summary>Leaves the login screen for the welcome screen (Android: back).</summary>
    public virtual void OpenWelcome() => SafeBack();

    /// <summary>iOS: closes the keyboard so the whole login screen is visible. Android: nothing to do.</summary>
    public virtual void HideKeyboard()
    {
    }

    public virtual void TapSignUp()
    {
        DismissKeyboardIfNeeded();

        // The sign-up link is the last element on the login screen and renders below the
        // viewport on shorter devices (e.g. BrowserStack handsets). Appium element click
        // and UiScrollable.scrollIntoView do not physically scroll here (the off-screen
        // node is already in the accessibility tree, so UiScrollable treats it as found),
        // and tapping an off-screen element silently hits nothing. So scroll the link into
        // the viewport with a coordinate gesture and verify its position before tapping.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var links = FindAll(SignUpLink);
            if (links.Count > 0 && IsWithinViewport(links[0]))
            {
                break;
            }

            ScrollDown();
        }

        try
        {
            FindClickable(SignUpLink, 3).Click();
            return;
        }
        catch
        {
            // fall through
        }

        try
        {
            FindClickable(SignUpCta, 2).Click();
            return;
        }
        catch
        {
            // fall through
        }

        FindPresence(SignUpLink, 2).Click();
    }

    private bool IsWithinViewport(AppiumElement element)
    {
        var bounds = ParseBounds(Attr(element, "bounds"));
        if (bounds is null)
        {
            return false;
        }

        var (_, _, _, height) = WindowRect(Driver);
        var centerY = (bounds.Value.Y1 + bounds.Value.Y2) / 2;
        return centerY > 0 && centerY <= height;
    }

    public bool IsForgotPasswordScreenVisible()
    {
        var headingVisible = IsVisible(ForgotPasswordHeading, 8);
        if (!headingVisible)
        {
            return false;
        }

        var descriptionVisible = IsVisible(ForgotPasswordDescription, 3);
        var backVisible = IsVisible(BackButton, 3);
        return descriptionVisible || backVisible;
    }

    /// <summary>The email format message (Android shows none: it disables the Login button instead).</summary>
    public bool IsEmailFormatErrorVisible(double timeout = 3) => IsVisible(InvalidEmailError, timeout);

    /// <summary>The email format message on screen right now (visible, not just in the tree: iOS keeps hidden copies).</summary>
    public bool HasEmailFormatError() => IsVisible(InvalidEmailError, 0.5);

    public bool IsEmailRequiredErrorVisible()
    {
        if (IsVisible(EmailRequiredError, 3))
        {
            return true;
        }

        var src = PageSourceLower();
        if (src.Contains("please enter an email") || src.Contains("please enter email"))
        {
            return true;
        }

        if (src.Contains("content-invalid=\"true\"") && src.Contains("enter your email"))
        {
            return string.IsNullOrEmpty(GetEmailValue());
        }

        return false;
    }

    public bool IsPasswordRequiredErrorVisible()
    {
        if (IsVisible(PasswordRequiredError, 3))
        {
            return true;
        }

        var src = PageSourceLower();
        if (src.Contains("please enter a password") || src.Contains("please enter password"))
        {
            return true;
        }

        if (src.Contains("content-invalid=\"true\"") && src.Contains("enter your password"))
        {
            try
            {
                var val = (Attr(FindPresence(PasswordInput, 2), "text") ?? "").Trim();
                return val == "";
            }
            catch
            {
                return true;
            }
        }

        return false;
    }

    public bool DismissOopsIfPresent()
    {
        var src = PageSourceLower();
        if (!src.Contains("oops") && !src.Contains("connection error"))
        {
            return false;
        }

        try
        {
            FindClickable(OopsOk, 3).Click();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
