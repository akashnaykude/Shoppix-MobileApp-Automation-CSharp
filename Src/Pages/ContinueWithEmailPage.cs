using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Settings -> "Continue with email" of a Facebook-only (or Apple-only) account: adds an email and a password to it
/// (Docs/Settings/ContinueWithEmail_discovery.md). Android 14.0.0: Email / Password / Confirm password + Done, errors after
/// Done, result in an alert. iOS 13.1.0: "Continue with Email", Continue disabled while empty, live errors, server errors in
/// an alert whose OK closes the form, success returns to Settings.
/// </summary>
public abstract class ContinueWithEmailPage : BasePage
{
    protected ContinueWithEmailPage(AppiumDriver driver) : base(driver)
    {
    }

    /// <summary>Email, password and confirm password (in this order).</summary>
    public const int EmailField = 0, PasswordField = 1, ConfirmField = 2;

    public abstract bool IsDisplayed(double timeout = 8);

    /// <summary>Expected title, labels, placeholders, toggles and button that are not shown (one page-source read).</summary>
    public abstract List<string> MissingContent();

    /// <summary>Types the three fields (an empty value clears the field) and closes the keyboard.</summary>
    public abstract void Fill(string email, string password, string confirm);

    /// <summary>Retypes one field only (the others keep their values); iOS keeps the keyboard open when told so.</summary>
    public abstract void Type(int field, string text, bool closeKeyboard = true);

    /// <summary>Android: Done. iOS: Continue.</summary>
    public abstract void Submit();

    /// <summary>iOS: Continue is disabled until every field has a value. Android: Done is always enabled.</summary>
    public abstract bool IsSubmitEnabled();

    /// <summary>All texts on screen now (errors and alert texts included), from one page-source read.</summary>
    public List<string> Texts() => PageTexts();

    /// <summary>Waits until an alert (OK button) shows; returns its texts, empty when none showed.</summary>
    public abstract List<string> WaitForAlert(double timeout);

    /// <summary>Taps OK on the alert.</summary>
    public abstract void DismissAlert();

    public abstract void ToggleVisibility(int field);

    /// <summary>The field shows <paramref name="expected"/> as plain text.</summary>
    public abstract bool IsShowing(int field, string expected);

    public abstract bool IsMasked(int field);

    /// <summary>Current values (iOS: empty for a placeholder; masked values come as dots).</summary>
    public abstract List<string> Values();

    public abstract void TapBack();
}
