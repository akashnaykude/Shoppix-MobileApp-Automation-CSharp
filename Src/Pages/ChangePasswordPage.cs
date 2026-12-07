using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

public enum PasswordField
{
    Old = 0,
    New = 1,
    Confirm = 2,
}

public enum ChangePasswordOutcome
{
    /// <summary>Nothing happened: still on the form, no alert or validation message.</summary>
    None,
    Success,
    RuleRejected,
    Mismatch,
    SamePassword,
    WrongOldPassword,
    OtherAlert,
    RateLimited,
    /// <summary>App ended the session ("you have been logged out") instead of showing a message.</summary>
    ForcedLogout,
}

/// <param name="Alert">True when the outcome is shown in an alert with OK (false: inline on the form / nothing).</param>
public sealed record ChangePasswordResult(ChangePasswordOutcome Outcome, string Message, bool Alert = false);

/// <summary>Settings -> Change password screen (Old / New / Confirm password).</summary>
public abstract class ChangePasswordPage : BasePage
{
    public const string RuleMessage =
        "Your password must consist of at least 8 characters, one of which must be upper case, one lower case, " +
        "a number and a special character. Your user name must not be part of your password.";

    // Alert / message texts per outcome (lower case, matched against the page source).
    private static readonly (ChangePasswordOutcome Outcome, string[] Texts)[] AlertTexts =
    {
        (ChangePasswordOutcome.RateLimited, new[] { RateLimit.Marker.ToLowerInvariant() }),
        (ChangePasswordOutcome.ForcedLogout, new[] { "you have been logged out" }),
        (ChangePasswordOutcome.Success, new[] { "password changed", "password updated", "has been changed successfully" }),
        (ChangePasswordOutcome.SamePassword, new[]
        {
            "may not be equal to the old password", "must be different from your current password",
        }),
        // Android 1796633504: "Incorrect current password".
        (ChangePasswordOutcome.WrongOldPassword, new[] { "incorrect password", "incorrect current password" }),
        (ChangePasswordOutcome.RuleRejected, new[] { "does not meet requirements" }),
        (ChangePasswordOutcome.Mismatch, new[] { "do not match", "don't match", "does not match", "are different" }),
    };

    private const string InlineMismatchMessage = "Your password and confirm password are different";

    // iOS shows the same-password message inline under New password (BrowserStack video, session 17d8b5f5).
    private const string InlineSamePasswordMessage = "may not be equal to the old password";

    // Count of each outcome text in the page source just before the last submit.
    private static Dictionary<string, int> _baseline = new();

    protected ChangePasswordPage(AppiumDriver driver) : base(driver)
    {
    }

    private static int Occurrences(string haystack, string needle)
    {
        var count = 0;
        for (var i = haystack.IndexOf(needle, StringComparison.Ordinal); i >= 0; i = haystack.IndexOf(needle, i + needle.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    /// <summary>Whether a validation message containing <paramref name="text"/> is currently shown on the form.</summary>
    protected virtual bool IsInlineMessageVisible(string text) => PageSource().Contains(text);

    protected virtual By Title => Pending(nameof(Title));
    protected virtual By BackButton => Pending(nameof(BackButton));
    protected virtual By SubmitButton => Pending(nameof(SubmitButton));
    protected virtual By AlertOk => Pending(nameof(AlertOk));
    protected virtual By AnyAlert => Pending(nameof(AnyAlert));

    /// <summary>Input field locator; must keep matching after the field is toggled to visible.</summary>
    protected abstract By FieldLocator(PasswordField field);

    protected abstract By ToggleLocator(PasswordField field);

    public abstract bool IsMasked(PasswordField field);

    protected static readonly string[] Labels = { "Old password", "New password", "Confirm password" };

    public bool IsDisplayed(double timeout = 10) =>
        IsVisible(Title, timeout) && IsVisible(FieldLocator(PasswordField.Old), 3);

    public bool IsTitleVisible() => IsVisible(Title, 4);

    public bool IsBackButtonVisible() => IsVisible(BackButton, 4);

    public bool IsSubmitButtonVisible() => IsVisible(SubmitButton, 4);

    public virtual bool IsSubmitEnabled()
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

    public List<string> MissingLabels()
    {
        var src = PageSource();
        return Labels.Where(l => !src.Contains(l)).ToList();
    }

    public List<string> MissingPlaceholders()
    {
        var src = PageSource();
        return PlaceholderTexts.Where(p => !src.Contains(p)).ToList();
    }

    public int ToggleCount() => Enum.GetValues<PasswordField>().Count(f => Present(ToggleLocator(f)));

    public bool Enter(PasswordField field, string text) => TypeVerified(FieldLocator(field), text);

    public string GetValue(PasswordField field)
    {
        try
        {
            return FieldValue(Find(FieldLocator(field), 4));
        }
        catch
        {
            return "";
        }
    }

    public void ClearAll()
    {
        foreach (var field in Enum.GetValues<PasswordField>())
        {
            try
            {
                Find(FieldLocator(field), 4).Clear();
            }
            catch
            {
                // best-effort
            }
        }
    }

    public void TapToggle(PasswordField field) => FindClickable(ToggleLocator(field), 6).Click();

    /// <summary>Taps the field's visibility toggle until it is in the requested state.</summary>
    public bool SetVisible(PasswordField field, bool visible)
    {
        for (var i = 0; i < 3; i++)
        {
            if (IsMasked(field) != visible)
            {
                return true;
            }

            try
            {
                TapToggle(field);
            }
            catch
            {
                // retry
            }

            Thread.Sleep(400);
        }

        return IsMasked(field) != visible;
    }

    /// <summary>Types the three passwords (each field is cleared first); returns the fields that did not keep their value.</summary>
    public List<PasswordField> FillForm(string oldPassword, string newPassword, string confirmPassword)
    {
        var values = new[] { (PasswordField.Old, oldPassword), (PasswordField.New, newPassword), (PasswordField.Confirm, confirmPassword) };
        return values.Where(v => !Enter(v.Item1, v.Item2)).Select(v => v.Item1).ToList();
    }

    /// <summary>
    /// Dismisses the keyboard and taps the submit button. On iOS the keyboard "done" key may
    /// already submit the form, so the button is only tapped while no result has appeared.
    /// </summary>
    public void Submit()
    {
        var lowerBefore = PageSourceLower();
        _baseline = AlertTexts.SelectMany(a => a.Texts).Distinct().ToDictionary(t => t, t => Occurrences(lowerBefore, t));

        // iOS: the button sits above the keyboard; tapping it directly avoids hide_keyboard (1.3-3.5s, presses
        // "done") and the 3.5s wait below for a done-key submit (measured: ~6s per submit on BrowserStack).
        if (TestHost.Platform == MobilePlatform.Ios && KeyboardShown() && IosButtonAboveKeyboard(SubmitButton, out var button))
        {
            button.Click();
            return;
        }

        if (TestHost.Platform == MobilePlatform.Ios && KeyboardShown())
        {
            // A tap on the title area dismisses the keyboard without pressing "done".
            var size = Driver.Manage().Window.Size;
            TapXy(size.Width / 2, size.Height * 92 / 874);
            Thread.Sleep(500);
        }

        DismissKeyboardIfNeeded();

        // iOS only: the keyboard "done" key may already have submitted the form. Android's Back cannot.
        var sw = Stopwatch.StartNew();
        while (TestHost.Platform == MobilePlatform.Ios && sw.Elapsed.TotalSeconds < 3.5)
        {
            if (Present(AnyAlert) || !Present(Title))
            {
                return;
            }

            Thread.Sleep(300);
        }

        try
        {
            FindClickable(SubmitButton, 4).Click();
        }
        catch
        {
            try
            {
                Find(SubmitButton, 2).Click();
            }
            catch
            {
                // disabled/absent button: outcome detection reports None
            }
        }
    }

    /// <summary>
    /// Submits and waits for the outcome; when the backend rate limit (429) answers instead, dismisses it,
    /// waits the advertised time and submits the unchanged form again.
    /// </summary>
    public ChangePasswordResult SubmitAndWait(double timeout = 25)
    {
        for (var attempt = 0; ; attempt++)
        {
            Submit();
            var result = WaitForOutcome(timeout);
            if (result.Outcome != ChangePasswordOutcome.RateLimited || attempt == 2)
            {
                return result;
            }

            DismissAlert(2);
            RateLimit.WaitOut(result.Message);
        }
    }

    /// <summary>
    /// Waits for the result of the last <see cref="Submit"/>: a message that was not on screen before the
    /// submit (success, same password, wrong old password, rule failure, mismatch) or, after
    /// <paramref name="inlineSettle"/> seconds, inline validation still shown on the form (iOS) or any alert.
    /// </summary>
    public ChangePasswordResult WaitForOutcome(double timeout = 20, double inlineSettle = 4)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            var src = PageSource();
            var lower = src.ToLowerInvariant();
            foreach (var (outcome, texts) in AlertTexts)
            {
                // Only texts that appeared since the submit: iOS keeps hidden copies of earlier messages.
                var hit = texts.FirstOrDefault(t => Occurrences(lower, t) > _baseline.GetValueOrDefault(t));
                if (hit is null)
                {
                    continue;
                }

                // Mismatch/rule text can be inline on iOS; only treat them as final after the settle time.
                var inline = outcome is ChangePasswordOutcome.Mismatch or ChangePasswordOutcome.RuleRejected
                             && !Present(AnyAlert);
                if (!inline || sw.Elapsed.TotalSeconds >= inlineSettle)
                {
                    return new ChangePasswordResult(outcome, VisibleTexts(src), !inline && Present(AnyAlert));
                }
            }

            if (sw.Elapsed.TotalSeconds >= inlineSettle)
            {
                if (IsInlineMessageVisible(RuleMessage[..40]))
                {
                    return new ChangePasswordResult(ChangePasswordOutcome.RuleRejected, RuleMessage);
                }

                if (IsInlineMessageVisible(InlineMismatchMessage))
                {
                    return new ChangePasswordResult(ChangePasswordOutcome.Mismatch, InlineMismatchMessage);
                }

                if (IsInlineMessageVisible(InlineSamePasswordMessage))
                {
                    return new ChangePasswordResult(ChangePasswordOutcome.SamePassword, VisibleTexts(src));
                }

                if (Present(AnyAlert))
                {
                    return new ChangePasswordResult(ChangePasswordOutcome.OtherAlert, VisibleTexts(src), true);
                }

                if (sw.Elapsed.TotalSeconds >= inlineSettle + 2)
                {
                    return new ChangePasswordResult(ChangePasswordOutcome.None, "");
                }
            }

            Thread.Sleep(500);
        }

        return new ChangePasswordResult(ChangePasswordOutcome.None, "");
    }

    /// <summary>Texts on screen that are not part of the form itself (alert / validation copy), joined.</summary>
    public string VisibleTexts(string pageSource) =>
        MessageTexts(pageSource, Labels.Concat(PlaceholderTexts).Concat(new[] { "Change password", "OK", "Back" }));

    protected abstract string[] PlaceholderTexts { get; }

    public string PageSourceText() => PageSource();

    /// <summary>Taps OK only when the result was an alert: inline results have none to wait for.</summary>
    public bool DismissAlert(ChangePasswordResult result) => result.Alert && DismissAlert(2);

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

    public virtual void TapBack() => FindClickable(BackButton, 6).Click();
}
