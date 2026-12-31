using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Settings -> "Email for notifications" (shown once an account has two verified emails, e.g. Facebook + Shoppix email):
/// one radio row per email, Continue, then a confirmation (Android "Please confirm X as your email notification option."
/// Cancel / OK; iOS "Please confirm" / "X as your email notifications option" No / Yes). The choice is AppUser.Email.
/// </summary>
public abstract class EmailForNotificationsPage : BasePage
{
    protected EmailForNotificationsPage(AppiumDriver driver) : base(driver)
    {
    }

    public const string Description =
        "Please choose your email of preference to receive our email notifications and redeem your vouchers";

    public sealed record Option(string Email, bool Selected);

    public abstract bool IsDisplayed(double timeout = 8);

    /// <summary>Title, heading, description, Continue and back that are not shown.</summary>
    public abstract List<string> MissingContent();

    /// <summary>The emails offered in screen order with the selected one (iOS: read from the radio's colour).</summary>
    public abstract List<Option> Options();

    public abstract void Choose(string email);

    public abstract void TapContinue();

    /// <summary>The confirmation texts (empty when none showed within <paramref name="timeout"/>).</summary>
    public abstract List<string> WaitForConfirmation(double timeout = 6);

    /// <summary>OK / Yes (true) or Cancel / No (false).</summary>
    public abstract void Confirm(bool yes);

    public abstract void TapBack();
}
