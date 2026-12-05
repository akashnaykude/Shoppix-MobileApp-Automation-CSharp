using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

public enum DeactivateOutcome
{
    /// <summary>Nothing happened: still on the password screen, no alert.</summary>
    None,
    /// <summary>The password was accepted: the "Deactivating your account will..." page is shown.</summary>
    ConfirmationPage,
    WrongPassword,
    OtherAlert,
    RateLimited,
    ForcedLogout,
}

/// <param name="Alert">True when the outcome is shown in an alert with OK.</param>
public sealed record DeactivateResult(DeactivateOutcome Outcome, string Message, bool Alert = false);

/// <summary>Settings options that share the password screen -> confirmation page -> "Are you sure" alert flow.</summary>
public enum AccountAction
{
    Deactivate,
    Delete,
}

/// <summary>
/// Settings -> Deactivate my account: password screen, confirmation page ("Cancel" / "Deactivate my account"),
/// "Are you sure" alert ("Cancel" / "Deactivate") and, after the next login, the "Welcome back!" reactivate screen
/// (artifacts/discovery/android/08_*, local/r07-r13, ios/08_*, ios2/i09-i13).
/// Settings -> Delete account has the same screens with other texts (<see cref="AccountAction.Delete"/>:
/// "Delete my account" / "Delete"; artifacts/discovery/android/09_*, local/r14-r17, ios/09_*, ios2/i15-i17).
/// </summary>
public abstract class DeactivateAccountPage : BasePage
{
    public const string Instruction = "To deactivate your account, please enter your password to confirm your identity.";
    public const string DeleteInstruction = "To delete your account, please enter your password to continue.";
    public const string ForgottenNote = "Note: If you've forgotten your password, sign out and use the Forgot Password link on the login screen.";
    public const string PasswordLabel = "Password";
    public const string PasswordPlaceholder = "Enter password";

    public static readonly string[] ConfirmationTexts =
    {
        "Deactivating your account will stop all communications from Shoppix, and you won't receive any new rewards.",
        "You can reactivate your account at any time by signing back in.",
    };

    public static readonly string[] AlertTexts = { "Are you sure you want to continue?", "Your account will be temporarily deactivated." };

    public static readonly string[] DeleteConfirmationTexts =
    {
        "Deleting your account will permanently remove your personal information and you'll lose access to:",
        "Rewards", "Tokens", "Vouchers", "Receipts",
    };

    public static readonly string[] DeleteAlertTexts = { "Are you sure you want to delete your Shoppix account?", "This action cannot be undone." };

    public static readonly string[] ReactivateTexts =
    {
        "Welcome back!",
        "Before you can snap receipts, complete surveys, and earn rewards, please review and accept the Terms & Conditions and Privacy Policy, as they may have changed since you deactivated your account.",
        "I confirm I am over 18, live in the UK, and agree to the Terms & Conditions and Privacy Policy",
    };

    // Lower case: Android "Sorry / Incorrect password. Please try again.", iOS "Sorry / Incorrect password entered. ...".
    private const string WrongPasswordText = "incorrect password";
    private const string ReactivateMarker = "please review and accept the terms";

    protected DeactivateAccountPage(AppiumDriver driver, AccountAction action) : base(driver)
    {
        Action = action;
    }

    public AccountAction Action { get; }

    private bool IsDelete => Action == AccountAction.Delete;

    public string ScreenTitle => IsDelete ? "Delete account" : "Deactivate account";

    protected string ConfirmButtonText => IsDelete ? "Delete my account" : "Deactivate my account";

    protected string AlertConfirmText => IsDelete ? "Delete" : "Deactivate";

    public string[] ExpectedConfirmationTexts => IsDelete ? DeleteConfirmationTexts : ConfirmationTexts;

    public string[] ExpectedAlertTexts => IsDelete ? DeleteAlertTexts : AlertTexts;

    private string ConfirmationMarker => IsDelete ? "deleting your account will permanently remove" : "deactivating your account will stop";

    // iOS breaks the delete alert title over two lines; Normalize turns the break into a space.
    private string AlertMarker => IsDelete ? "are you sure you want to delete your" : "are you sure you want to continue";

    protected abstract By Title { get; }
    protected abstract By BackButton { get; }
    protected abstract By PasswordField { get; }
    protected abstract By PasswordToggle { get; }
    protected abstract By ContinueButton { get; }
    protected abstract By CancelButton { get; }
    protected abstract By DeactivateMyAccountButton { get; }
    protected abstract By AlertDeactivateButton { get; }
    protected abstract By AlertOk { get; }
    protected abstract By TermsCheckbox { get; }
    protected abstract By ReactivateButton { get; }

    public abstract bool IsPasswordMasked();

    /// <summary>Hero image above the heading (iOS only exposes it; Android draws it without an element).</summary>
    public abstract bool? IsHeroImageVisible();

    public abstract bool IsTermsChecked();

    /// <summary>
    /// Lower-case, whitespace-normalised text the user can see. iOS sources keep hidden copies of earlier
    /// screens, so the iOS page only returns visible elements' labels.
    /// </summary>
    protected virtual string ShownText(string pageSource) => Normalize(System.Net.WebUtility.HtmlDecode(pageSource));

    protected static string Normalize(string text) => Regex.Replace(text, @"\s+", " ").Replace('\u2019', '\'').ToLowerInvariant();

    public string ShownText() => ShownText(PageSource());

    // ---------- Password screen ----------

    public bool IsDisplayed(double timeout = 10) => IsVisible(PasswordField, timeout) && IsVisible(Title, 2);

    public bool IsTitleVisible() => IsVisible(Title, 4);

    public bool IsBackButtonVisible() => IsVisible(BackButton, 4);

    public bool IsPasswordToggleVisible() => IsVisible(PasswordToggle, 4);

    public bool IsContinueVisible() => Present(ContinueButton);

    /// <summary>Continue's enabled state; null when the button is not found. Android drops it from the tree while the keyboard covers it.</summary>
    public bool? IsContinueEnabled()
    {
        if (TestHost.Platform == MobilePlatform.Android)
        {
            DismissKeyboardIfNeeded();
        }

        try
        {
            return (Attr(Find(ContinueButton, 3), "enabled") ?? "").Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Texts of <paramref name="expected"/> not shown on screen.</summary>
    public List<string> MissingTexts(IEnumerable<string> expected)
    {
        var shown = ShownText();
        return expected.Where(t => !shown.Contains(Normalize(t))).ToList();
    }

    public List<string> MissingPasswordScreenTexts() =>
        MissingTexts(new[] { ScreenTitle, IsDelete ? DeleteInstruction : Instruction, PasswordLabel, ForgottenNote })
            .Concat(PasswordValue().Length == 0 && !PageSource().Contains(PasswordPlaceholder) ? new[] { PasswordPlaceholder } : Array.Empty<string>())
            .ToList();

    public bool EnterPassword(string password) => TypeVerified(PasswordField, password);

    public string PasswordValue()
    {
        try
        {
            return FieldValue(Find(PasswordField, 4));
        }
        catch
        {
            return "";
        }
    }

    public void ClearPassword()
    {
        try
        {
            Find(PasswordField, 4).Clear();
        }
        catch
        {
            // best-effort
        }
    }

    public void TapPasswordToggle() => FindClickable(PasswordToggle, 6).Click();

    /// <summary>Taps Continue. iOS: the keyboard's "done" key already submits this screen, so Continue is only tapped when nothing happened.</summary>
    public void TapContinue()
    {
        if (TestHost.Platform == MobilePlatform.Ios && KeyboardShown())
        {
            if (IosButtonAboveKeyboard(ContinueButton, out var above))
            {
                above.Click();
                return;
            }

            DismissKeyboardIfNeeded();
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < 2)
            {
                if (CurrentOutcome(PageSource()) != DeactivateOutcome.None || !Present(PasswordField))
                {
                    return;
                }

                Thread.Sleep(300);
            }
        }
        else
        {
            DismissKeyboardIfNeeded();
        }

        try
        {
            Find(ContinueButton, 4).Click();
        }
        catch
        {
            // disabled/absent button: outcome detection reports None
        }
    }

    /// <summary>Taps Continue and waits for the result; a backend rate limit is waited out and Continue tapped again.</summary>
    public DeactivateResult SubmitPassword(double timeout = 20)
    {
        for (var attempt = 0; ; attempt++)
        {
            TapContinue();
            var result = WaitForOutcome(timeout);
            if (result.Outcome != DeactivateOutcome.RateLimited || attempt == 2)
            {
                return result;
            }

            DismissAlert(2);
            RateLimit.WaitOut(result.Message);
        }
    }

    /// <summary>
    /// Taps a disabled Continue directly and waits <paramref name="timeout"/> for any reaction: no keyboard handling
    /// first (iOS: hiding the keyboard + the 2s "done submitted?" wait made this step take ~15s).
    /// </summary>
    public DeactivateResult TapDisabledContinueAndWait(double timeout)
    {
        try
        {
            Find(ContinueButton, 2).Click();
        }
        catch
        {
            // a disabled / covered button may refuse the tap: the outcome check below is what matters
        }

        return WaitForOutcome(timeout);
    }

    private DeactivateOutcome CurrentOutcome(string source)
    {
        var shown = ShownText(source);
        if (shown.Contains(RateLimit.Marker.ToLowerInvariant()))
        {
            return DeactivateOutcome.RateLimited;
        }

        if (shown.Contains("you have been logged out"))
        {
            return DeactivateOutcome.ForcedLogout;
        }

        if (shown.Contains(ConfirmationMarker))
        {
            return DeactivateOutcome.ConfirmationPage;
        }

        if (shown.Contains(WrongPasswordText))
        {
            return DeactivateOutcome.WrongPassword;
        }

        return Present(AlertOk) ? DeactivateOutcome.OtherAlert : DeactivateOutcome.None;
    }

    private DeactivateResult WaitForOutcome(double timeout)
    {
        var sw = Stopwatch.StartNew();
        while (true)
        {
            var source = PageSource();
            var outcome = CurrentOutcome(source);
            // An unknown alert may still be filled in: give it until the timeout to show a known text.
            if (outcome is not (DeactivateOutcome.None or DeactivateOutcome.OtherAlert) || sw.Elapsed.TotalSeconds >= timeout)
            {
                return new DeactivateResult(outcome, Messages(source), Present(AlertOk));
            }

            Thread.Sleep(400);
        }
    }

    /// <summary>Visible message texts (not the password form's own copy).</summary>
    public string Messages(string pageSource) => MessageTexts(pageSource,
        new[] { ScreenTitle, Instruction, DeleteInstruction, PasswordLabel, PasswordPlaceholder, ForgottenNote, "Continue", "OK", "Back" });

    public string CurrentMessages() => Messages(PageSource());

    public bool DismissAlert(DeactivateResult result) => result.Alert && DismissAlert(2);

    public bool DismissAlert(double timeout = 3)
    {
        try
        {
            if (!IsVisible(AlertOk, timeout))
            {
                return false;
            }

            FindClickable(AlertOk, 4).Click();
            Thread.Sleep(500);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void TapBack() => FindClickable(BackButton, 6).Click();

    // ---------- Confirmation page and alert ----------

    public bool IsConfirmationPageDisplayed(double timeout = 8) =>
        WaitUntil(() => Present(DeactivateMyAccountButton) && ShownText().Contains(ConfirmationMarker), timeout);

    public bool AreConfirmationButtonsVisible() => IsVisible(CancelButton, 3) && IsVisible(DeactivateMyAccountButton, 3);

    public void TapConfirmationCancel() => FindClickable(CancelButton, 6).Click();

    public void TapDeactivateMyAccount() => FindClickable(DeactivateMyAccountButton, 6).Click();

    public bool IsAlertDisplayed(double timeout = 8) =>
        WaitUntil(() => Present(AlertDeactivateButton) && ShownText().Contains(AlertMarker), timeout);

    public bool AreAlertButtonsVisible() => IsVisible(CancelButton, 3) && IsVisible(AlertDeactivateButton, 3);

    // iOS keeps the confirmation page's Cancel under the alert (tree order does not tell them apart, run
    // da_ios_bs_run2): the alert's Cancel is the one on the same row as the alert's Deactivate button.
    public void TapAlertCancel()
    {
        var cancels = FindAll(CancelButton);
        var deactivate = FindAll(AlertDeactivateButton);
        if (cancels.Count > 1 && deactivate.Count > 0)
        {
            var rowY = deactivate[0].Location.Y;
            cancels.OrderBy(c => Math.Abs(c.Location.Y - rowY)).First().Click();
            return;
        }

        FindClickable(CancelButton, 6).Click();
    }

    public void TapAlertDeactivate() => FindClickable(AlertDeactivateButton, 6).Click();

    // ---------- Reactivate screen ("Welcome back!" after logging in to a deactivated account) ----------

    public bool IsReactivateScreenDisplayed(double timeout = 10) =>
        WaitUntil(() => Present(ReactivateButton) && ShownText().Contains(ReactivateMarker), timeout);

    public bool IsTermsCheckboxVisible() => IsVisible(TermsCheckbox, 3);

    public bool IsReactivateEnabled() => Enabled(ReactivateButton);

    public void TapTermsCheckbox() => FindClickable(TermsCheckbox, 6).Click();

    public void TapReactivate()
    {
        try
        {
            Find(ReactivateButton, 6).Click();
        }
        catch
        {
            // disabled: nothing happens
        }
    }

    // ---------- helpers ----------

    private bool Enabled(By locator)
    {
        try
        {
            return (Attr(Find(locator, 4), "enabled") ?? "").Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool WaitUntil(Func<bool> condition, double timeout)
    {
        var sw = Stopwatch.StartNew();
        while (true)
        {
            if (condition())
            {
                return true;
            }

            if (sw.Elapsed.TotalSeconds >= timeout)
            {
                return false;
            }

            Thread.Sleep(400);
        }
    }
}
