using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

public enum ChangeEmailOutcome
{
    /// <summary>Nothing happened: still on the form, no alert or new message.</summary>
    None,
    Success,
    SameEmail,
    InvalidEmail,
    EmptyEmail,
    AlreadyRegistered,
    WrongPassword,
    OtherAlert,
    RateLimited,
    /// <summary>Ticket 225314: "Temporary email domains are not allowed".</summary>
    TemporaryEmail,
    /// <summary>App ended the session ("you have been logged out") instead of showing a message.</summary>
    ForcedLogout,
}

/// <param name="Alert">True when the outcome is shown in an alert with OK (false: inline on the form / nothing).</param>
public sealed record ChangeEmailResult(ChangeEmailOutcome Outcome, string Message, bool Alert = false);

/// <summary>Settings -> Change email screen (current email, New email, Confirm password).</summary>
public abstract class ChangeEmailPage : BasePage
{
    // Message texts per outcome (lower case, matched against the page source). Known copies:
    // iOS same email "New and Existing email addresses are the same." | Android alert "The new email address is
    // the same as your current one. ..." | invalid "Please enter a valid email address(.)" (iOS inline while
    // typing, Android alert on submit) | empty Android alert "Email is required" | success Android
    // "Email Updated / Your email has been updated successfully.", iOS alert "Email changed / Please check your
    // email inbox, ..." | wrong password iOS "Something went wrong / Incorrect password entered..." / Android
    // forced logout | already registered Android "This email is already in use", iOS alert "Something went
    // wrong / User with such email already exists".
    private static readonly (ChangeEmailOutcome Outcome, string[] Texts)[] MessageTable =
    {
        (ChangeEmailOutcome.RateLimited, new[] { RateLimit.Marker.ToLowerInvariant() }),
        (ChangeEmailOutcome.ForcedLogout, new[] { "you have been logged out" }),
        (ChangeEmailOutcome.TemporaryEmail, new[] { "temporary email" }),
        (ChangeEmailOutcome.Success, new[] { "email updated", "updated successfully", "email changed" }),
        (ChangeEmailOutcome.SameEmail, new[] { "addresses are the same", "same as your current one" }),
        (ChangeEmailOutcome.WrongPassword, new[] { "incorrect password" }),
        (ChangeEmailOutcome.AlreadyRegistered, new[] { "already in use", "already registered", "already exists" }),
        (ChangeEmailOutcome.InvalidEmail, new[] { "valid email address" }),
        (ChangeEmailOutcome.EmptyEmail, new[] { "email is required" }),
    };

    public const string InvalidEmailMessage = "Please enter a valid email address";

    // Count of each message text in the page source just before the last submit.
    private Dictionary<string, int> _baseline = new();

    protected ChangeEmailPage(AppiumDriver driver) : base(driver)
    {
    }

    protected static readonly string[] Labels = { "Current email", "New email", "Confirm password" };

    protected abstract By Title { get; }
    protected abstract By BackButton { get; }
    protected abstract By SubmitButton { get; }
    protected abstract By NewEmailField { get; }
    protected abstract By PasswordField { get; }
    protected abstract By PasswordToggle { get; }
    protected abstract By AlertOk { get; }
    public abstract string[] PlaceholderTexts { get; }

    /// <summary>The current email the screen shows (read-only).</summary>
    public abstract string CurrentEmail();

    public abstract bool IsPasswordMasked();

    public bool IsDisplayed(double timeout = 10) => IsVisible(Title, timeout) && IsVisible(NewEmailField, 3);

    public bool IsTitleVisible() => IsVisible(Title, 4);

    public bool IsBackButtonVisible() => IsVisible(BackButton, 4);

    public bool IsSubmitButtonVisible() => IsVisible(SubmitButton, 4);

    public bool IsPasswordToggleVisible() => IsVisible(PasswordToggle, 4);

    public bool IsSubmitEnabled()
    {
        try
        {
            return (Attr(Find(SubmitButton, 4), "enabled") ?? "").Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public List<string> MissingTexts()
    {
        var src = PageSource();
        return Labels.Concat(PlaceholderTexts).Where(t => !src.Contains(t)).ToList();
    }

    public bool EnterNewEmail(string email) => TypeVerified(NewEmailField, email);

    public bool EnterPassword(string password) => TypeVerified(PasswordField, password);

    public string NewEmailValue() => Value(NewEmailField);

    public string PasswordValue() => Value(PasswordField);

    private string Value(By locator)
    {
        try
        {
            return FieldValue(Find(locator, 4));
        }
        catch
        {
            return "";
        }
    }

    public void TapPasswordToggle() => FindClickable(PasswordToggle, 6).Click();

    /// <summary>Clears both inputs (best effort).</summary>
    public void ClearForm()
    {
        foreach (var locator in new[] { NewEmailField, PasswordField })
        {
            try
            {
                Find(locator, 4).Clear();
            }
            catch
            {
                // best-effort
            }
        }
    }

    /// <summary>Types both values; returns a description of each field that did not keep its value.</summary>
    public List<string> FillForm(string newEmail, string password)
    {
        var problems = new List<string>();
        if (!EnterNewEmail(newEmail))
        {
            problems.Add($"New email field holds '{NewEmailValue()}' instead of '{newEmail}'");
        }

        if (!EnterPassword(password))
        {
            problems.Add($"Confirm password field holds {PasswordValue().Length} characters instead of the {password.Length} typed");
        }

        return problems;
    }

    /// <summary>
    /// Lower-case text the user can see in <paramref name="pageSource"/>. iOS sources keep hidden copies of
    /// earlier messages, so the iOS page only returns visible elements' labels.
    /// </summary>
    protected virtual string ShownText(string pageSource) => pageSource.ToLowerInvariant();

    public bool IsInvalidEmailMessageShown() => ShownText(PageSource()).Contains(InvalidEmailMessage.ToLowerInvariant());

    public void Submit()
    {
        var shownBefore = ShownText(PageSource());
        _baseline = MessageTable.SelectMany(m => m.Texts).Distinct().ToDictionary(t => t, t => Occurrences(shownBefore, t));

        // iOS: tap the button above the keyboard; hiding the keyboard presses "done", which may submit the form.
        if (TestHost.Platform == MobilePlatform.Ios && KeyboardShown() && IosButtonAboveKeyboard(SubmitButton, out var button))
        {
            button.Click();
            return;
        }

        DismissKeyboardIfNeeded();
        if (Present(AlertOk) || !Present(Title))
        {
            return;
        }

        try
        {
            FindClickable(SubmitButton, 4).Click();
        }
        catch
        {
            // disabled/absent button: outcome detection reports None
        }
    }

    /// <summary>
    /// Submits and waits for a message that was not on screen before the submit. A backend rate limit (429)
    /// is waited out and the unchanged form submitted again. None = nothing new within <paramref name="timeout"/>.
    /// </summary>
    public ChangeEmailResult SubmitAndWait(double timeout = 25)
    {
        for (var attempt = 0; ; attempt++)
        {
            Submit();
            var result = WaitForOutcome(timeout);
            if (result.Outcome != ChangeEmailOutcome.RateLimited || attempt == 2)
            {
                return result;
            }

            DismissAlert(2);
            RateLimit.WaitOut(result.Message);
        }
    }

    private ChangeEmailResult WaitForOutcome(double timeout)
    {
        var sw = Stopwatch.StartNew();
        while (true)
        {
            var src = PageSource();
            var shown = ShownText(src);
            foreach (var (outcome, texts) in MessageTable)
            {
                if (texts.Any(t => Occurrences(shown, t) > _baseline.GetValueOrDefault(t)))
                {
                    return new ChangeEmailResult(outcome, Messages(src), Present(AlertOk));
                }
            }

            if (sw.Elapsed.TotalSeconds >= timeout)
            {
                return Present(AlertOk)
                    ? new ChangeEmailResult(ChangeEmailOutcome.OtherAlert, Messages(src), true)
                    : new ChangeEmailResult(ChangeEmailOutcome.None, "");
            }

            Thread.Sleep(500);
        }
    }

    /// <summary>Message texts on screen (not the form's own labels/placeholders).</summary>
    public string Messages(string pageSource) =>
        MessageTexts(pageSource, Labels.Concat(PlaceholderTexts).Concat(new[] { "Change email", "OK", "Back" }));

    public string CurrentMessages() => Messages(PageSource());

    /// <summary>
    /// The outcome whose message is visible right now, also when it was already shown before the submit
    /// (iOS validates some input while typing, e.g. the same-email message).
    /// </summary>
    public ChangeEmailOutcome ShownOutcome()
    {
        var shown = ShownText(PageSource());
        return MessageTable.FirstOrDefault(m => m.Texts.Any(shown.Contains)).Outcome;
    }

    public bool DismissAlert(ChangeEmailResult result) => result.Alert && DismissAlert(2);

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

    private static int Occurrences(string haystack, string needle)
    {
        var count = 0;
        for (var i = haystack.IndexOf(needle, StringComparison.Ordinal); i >= 0; i = haystack.IndexOf(needle, i + needle.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
