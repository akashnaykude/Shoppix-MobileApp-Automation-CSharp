using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>
/// Settings -> Delete account steps that only exist for deleting. The password screen, confirmation page
/// and alert steps are shared with Deactivate (SettingsSteps.Deactivate.cs).
/// </summary>
public sealed partial class SettingsSteps
{
    private const string DeletedAccountKey = "settings_deleted_account";
    private const string DeletedLoginKey = "settings_deleted_login";
    private const string DeletedReRegisterKey = "settings_deleted_reregister";

    private (string Email, string Password) DeletedAccount => _context.Get<(string, string)>(DeletedAccountKey);

    [When("user deletes the account with the current password")]
    public void WhenDeleteWithCurrentPassword()
    {
        var password = CurrentAccount.Password;
        Check(password.Any(c => !char.IsLetterOrDigit(c)), $"The account password {Show(password)} has no special character");

        var (page, result) = SubmitCurrentPasswordWithControl("with the current password", AccountAction.Delete);
        Assert.That(result.Outcome, Is.EqualTo(DeactivateOutcome.ConfirmationPage),
            $"The current password {Show(CurrentAccount.Password)} did not open the delete confirmation page: {result.Outcome} {Show(result.Message)}");

        page.TapDeactivateMyAccount();
        Assert.That(page.IsAlertDisplayed(8), Is.True, $"\"Are you sure\" alert not displayed (shown: {Show(page.CurrentMessages())})");
        _context[DeletedAccountKey] = CurrentAccount;
        page.TapAlertDeactivate();
    }

    /// <summary>
    /// After a confirmed delete the shared fresh account no longer exists: it leaves the pool and the scenario
    /// (so it is not cleaned up again); the next steps use <see cref="DeletedAccount"/>.
    /// </summary>
    [Then("user should be logged out to the welcome screen")]
    public void ThenLoggedOutToWelcome()
    {
        var screen = AccountFlows.WaitForLoggedOutScreenName(25);
        Console.WriteLine($"After deleting the account: {screen ?? "still logged in"}");
        Assert.That(screen, Is.Not.Null, $"The app did not log out after deleting the account (shown: {Show(PageFactory.DeleteAccount().CurrentMessages())})");

        _sharedFresh = null;
        FreshAccountPool.Clear();
        _context.Remove(typeof(FreshAccount).FullName!);
        Check(screen == "Welcome", $"After deleting the account the {screen} screen is shown instead of the welcome screen");
    }

    [When("user logs in with the deleted account")]
    public void WhenLoginDeletedAccount()
    {
        var (email, password) = DeletedAccount;
        var ok = AccountFlows.TryLogin(email, password, out var detail, reactivate: false);
        _context[DeletedLoginKey] = (ok, AccountFlows.LastLoginShowedReactivate, detail);
        Console.WriteLine($"Login with the deleted account -> ok={ok} reactivate={AccountFlows.LastLoginShowedReactivate} {detail}");
    }

    [Then("login should be rejected as invalid credentials")]
    public void ThenDeletedLoginRejected()
    {
        var (ok, reactivate, detail) = _context.Get<(bool, bool, string)>(DeletedLoginKey);
        Check(!ok && !reactivate,
            $"Login with the deleted account must be rejected, got: {(reactivate ? "the reactivate screen (only deactivated?)" : ok ? "home" : detail)}");
        Check(detail.Contains("incorrect email or password", StringComparison.OrdinalIgnoreCase),
            $"Expected the invalid credentials alert, got: {Show(detail)}");
    }

    [When("user registers again with the deleted account email")]
    public void WhenReRegisterDeletedEmail()
    {
        // Same email and password: the new account can take over as the kept fresh account without a password change.
        var (email, password) = DeletedAccount;
        var (result, message) = AccountFlows.RegisterWaitingOutLimits(email, password, "the deleted email");
        _context[DeletedReRegisterKey] = (result, message);
        if (result == "home")
        {
            // Same email, new account: it becomes the shared fresh account and is kept for the next run.
            var account = new FreshAccount(email, password);
            _sharedFresh = account;
            _context.Set(account);
            FreshAccountPool.Save(account);
        }
    }

    [Then("the deleted email should be registered as a new account")]
    public void ThenDeletedEmailRegistered()
    {
        var (result, message) = _context.Get<(string, string)>(DeletedReRegisterKey);
        Check(result == "home",
            $"Registering the deleted account's email again should create a new account, got {result} {Show(message)}" +
            (result is "throttled" or "rate_limited" ? " (stage limit still active after waiting and retrying)" : ""));
        AssertDeferredChecks();
    }
}
