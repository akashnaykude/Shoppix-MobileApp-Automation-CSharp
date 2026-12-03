using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Android;
using Shoppix.MobileApp.Automation.Core;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Page object for the "Forgot your password?" screen reached from Login.</summary>
public abstract class ForgotPasswordPage : BasePage
{
    protected ForgotPasswordPage(AppiumDriver driver) : base(driver)
    {
    }

    protected virtual By Heading => Pending(nameof(Heading));
    protected virtual By Description => Pending(nameof(Description));
    protected virtual By EmailLabel => Pending(nameof(EmailLabel));
    protected virtual By EmailInput => Pending(nameof(EmailInput));
    protected virtual By EmailPlaceholder => Pending(nameof(EmailPlaceholder));
    protected virtual By SendText => Pending(nameof(SendText));
    protected virtual By SendContainer => Pending(nameof(SendContainer));
    protected virtual By BackButton => Pending(nameof(BackButton));
    protected virtual By ConfirmationMessage => Pending(nameof(ConfirmationMessage));
    protected virtual By GoToLoginText => Pending(nameof(GoToLoginText));
    protected virtual By GoToLoginContainer => Pending(nameof(GoToLoginContainer));

    public bool IsForgotPasswordScreenVisible(double timeout = 8)
    {
        if (!IsVisible(Heading, timeout))
        {
            return false;
        }

        // Send/Back are stable screen markers; the placeholder only shows when the
        // email field is empty, so check it last to avoid an unnecessary wait.
        return IsVisible(SendText, 3) || IsVisible(BackButton, 3) || IsVisible(EmailPlaceholder, 3);
    }

    public bool IsHeadingVisible(double timeout = 6) => IsVisible(Heading, timeout);

    public bool IsDescriptionVisible(double timeout = 6) => IsVisible(Description, timeout);

    public bool IsEmailLabelVisible(double timeout = 6) => IsVisible(EmailLabel, timeout);

    public bool IsEmailPlaceholderVisible(double timeout = 6) => IsVisible(EmailPlaceholder, timeout);

    public bool IsSendButtonVisible(double timeout = 6) => IsVisible(SendText, timeout);

    public bool IsBackButtonVisible(double timeout = 6) => IsVisible(BackButton, timeout);

    public bool DisplaysExpectedUiContent() =>
        IsHeadingVisible() && IsDescriptionVisible() && IsEmailLabelVisible() && IsSendButtonVisible();

    public void EnterEmail(string email)
    {
        var element = Find(EmailInput, 15);
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            // XCUITest Clear() is unreliable on an unfocused field: focus first.
            try { element.Click(); } catch { /* best-effort */ }
        }

        element.Clear();
        if (!string.IsNullOrEmpty(email))
        {
            element.SendKeys(email);
        }
        else if (TestHost.Platform == MobilePlatform.Ios)
        {
            // Make sure the field is really empty (value falls back to the placeholder).
            var value = GetEmailValue();
            if (value.Length > 0 && value != "Enter your email")
            {
                element.SendKeys(new string('\b', value.Length + 2));
            }
        }
    }

    /// <summary>
    /// Invalid email must not be able to request a reset. Android keeps Send disabled.
    /// iOS overrides this: Send may be enabled, but tapping it must show an error.
    /// </summary>
    public virtual bool IsInvalidEmailRejected(out string detail)
    {
        detail = "Send button disabled";
        return !IsSendButtonEnabled();
    }

    public void ResetForm()
    {
        try
        {
            Find(EmailInput, 5).Clear();
        }
        catch
        {
            // best-effort
        }

        DismissKeyboardIfNeeded();
    }

    public virtual string GetEmailValue()
    {
        try
        {
            return (Attr(Find(EmailInput, 5), "text") ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }

    public bool IsSendButtonEnabled()
    {
        // When the button is disabled there is no clickable ancestor, so a one-shot
        // lookup avoids blocking for the full wait timeout on the negative path.
        var elements = FindAll(SendContainer);
        if (elements.Count == 0)
        {
            return false;
        }

        return AttrLower(elements[0], "enabled") == "true";
    }

    public bool WaitUntilSendEnabled(double timeout = 6)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (IsSendButtonEnabled())
            {
                return true;
            }

            Thread.Sleep(300);
        }

        return false;
    }

    public bool TapSend()
    {
        DismissKeyboardIfNeeded();

        try
        {
            var element = Find(SendContainer, 3);
            if (AttrLower(element, "enabled") != "true")
            {
                return false;
            }

            element.Click();
            return true;
        }
        catch
        {
            // fall through
        }

        try
        {
            FindClickable(SendText, 2).Click();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool IsConfirmationAlertVisible(double timeout = 15) => IsVisible(ConfirmationMessage, timeout);

    public void TapGoToLogin()
    {
        try
        {
            FindClickable(GoToLoginContainer, 5).Click();
            return;
        }
        catch
        {
            // fall through
        }

        FindClickable(GoToLoginText, 5).Click();
    }

    public void TapBack() => FindClickable(BackButton, 8).Click();
}
