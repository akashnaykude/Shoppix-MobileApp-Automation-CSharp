using System.Diagnostics;
using NUnit.Framework;
using OpenQA.Selenium;
using Reqnroll;
using Shoppix.MobileApp.Automation.Core;
using Shoppix.MobileApp.Automation.ManageShoppix;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>
/// Steps for the Forgot password screen feature. Checks are recorded (<see cref="SoftChecks"/>) and the last step of the
/// scenario reports them.
/// </summary>
[Binding]
[Scope(Feature = "Forgot password screen")]
public sealed class ForgotPasswordSteps
{
    private const string TempPasswordKey = "forgot_temp_password";
    private const string ResetRequestedAtKey = "forgot_reset_requested_at";
    private const string UnregisteredResetEmail = "unknown.user@shoppix.test";

    private readonly ScenarioContext _context;
    private readonly SoftChecks _checks;

    public ForgotPasswordSteps(ScenarioContext context, SoftChecks checks)
    {
        _context = context;
        _checks = checks;
    }

    private static ForgotPasswordPage Forgot => PageFactory.ForgotPassword();
    private static LoginPage Login => PageFactory.Login();
    private static HomePage Home => PageFactory.Home();

    /// <summary>
    /// The reset scenario's own account per run target (Gmail alias, e.g. akashshoppix+fp_android_local@gmail.com): a reset
    /// leaves the account on a temporary password, so it must not be another feature's account (it left the Android Rewards
    /// account on a temporary password, 17/12/2026), and Android and iOS runs must not reset each other's password.
    /// </summary>
    private static string ResetEmail
    {
        get
        {
            var gmail = TestHost.GmailAddress;
            var at = gmail.IndexOf('@');
            if (at <= 0)
            {
                return "";
            }

            var profile = Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } p ? p.Trim() : "stage.android.local";
            var target = profile.StartsWith("stage.", StringComparison.OrdinalIgnoreCase) ? profile[6..] : profile;
            return $"{gmail[..at]}+fp_{target.Replace('.', '_')}{gmail[at..]}";
        }
    }

    /// <summary>
    /// Registers the reset account when it does not exist yet (first run on a target) and comes back to Forgot password.
    /// Its email stays unconfirmed: the reset mail is sent all the same (probe 17/12/2026).
    /// </summary>
    private static void EnsureResetAccount()
    {
        try
        {
            AppUserLookup.AppUserIdAsync(ResetEmail).GetAwaiter().GetResult();
            return;
        }
        catch (InvalidOperationException e) when (e.Message.StartsWith("No Shoppix app user", StringComparison.Ordinal))
        {
            Console.WriteLine($"Reset account {ResetEmail} does not exist yet: registering it");
        }
        catch (Exception e)
        {
            // The DB is only a shortcut (its firewall allows some networks only): the account most likely exists.
            Console.WriteLine($"Reset account lookup skipped ({e.Message.Split('\n')[0]}): assuming {ResetEmail} exists");
            return;
        }

        AccountFlows.RegisterFreshAccount("fp", "Reset*Pass1", _ => { }, ResetEmail);
        OpenForgotPassword();
    }

    private static void OpenForgotPassword()
    {
        AccountFlows.EnsureLoginScreen();
        Login.TapForgotPassword();
        Assert.That(Forgot.IsForgotPasswordScreenVisible(8), Is.True, "Forgot password screen was not displayed");
    }

    /// <summary>Back on login; when not, records it with evidence and gets there so the next check can run.</summary>
    private void CheckBackOnLogin(string context)
    {
        if (Login.IsLoginScreenShown(8))
        {
            return;
        }

        _checks.Fail($"{context}: the login screen was not displayed (evidence {Forgot.SaveEvidence("forgot_not_back")})");
        AccountFlows.EnsureLoginScreen();
    }

    [Given("user is on forgot password screen")]
    public void GivenUserOnForgotPasswordScreen()
    {
        var forgot = Forgot;
        if (!forgot.IsForgotPasswordScreenVisible(1))
        {
            if (forgot.IsConfirmationAlertVisible(1))
            {
                forgot.TapGoToLogin();
            }

            OpenForgotPassword();
        }

        forgot.ResetForm();
    }

    // ---------- Screen, validation and navigation ----------

    [Then("forgot password screen should display expected UI content")]
    public void ThenForgotDisplaysExpectedContent()
    {
        var page = Forgot;
        _checks.Check(page.IsHeadingVisible(), "Forgot password heading not visible");
        _checks.Check(page.IsDescriptionVisible(), "Forgot password description text not visible");
        _checks.Check(page.IsEmailLabelVisible(), "Forgot password email field label not visible");
        _checks.Check(page.IsEmailPlaceholderVisible(), "Forgot password email placeholder not visible");
        _checks.Check(page.IsSendButtonVisible(), "Forgot password Send button not visible");
        _checks.Check(page.IsBackButtonVisible(), "Forgot password back button not visible");
    }

    /// <summary>Android: Send stays disabled for an invalid email. iOS: Send is enabled and tapping it shows an error.</summary>
    [Then("an invalid or empty email should not request a password reset")]
    public void ThenInvalidOrEmptyEmailRejected()
    {
        var page = Forgot;
        page.EnterEmail("invalid-email");
        var rejected = page.IsInvalidEmailRejected(out var detail);
        Console.WriteLine($"Invalid reset email ({TestHost.Platform}): {detail}");
        _checks.Check(rejected, $"An invalid email was not rejected: {detail}");
        if (page.IsConfirmationAlertVisible(1))
        {
            page.TapGoToLogin();
            OpenForgotPassword();
        }

        page.EnterEmail("");
        _checks.Check(!page.IsSendButtonEnabled(), "Send button is enabled for an empty email");
    }

    [Then("a registered email should be kept and enable Send")]
    public void ThenRegisteredEmailEnablesSend()
    {
        Assert.That(string.IsNullOrWhiteSpace(ResetEmail), Is.False,
            "Missing GMAIL_ADDRESS in .env for the forgot password scenario");
        var page = Forgot;
        page.EnterEmail(ResetEmail);
        var shown = page.GetEmailValue();
        _checks.Check(string.Equals(shown, ResetEmail.Trim(), StringComparison.OrdinalIgnoreCase),
            $"Reset email field shows '{shown}' instead of '{ResetEmail}'");
        _checks.Check(page.WaitUntilSendEnabled(6), "Send button did not become enabled for a valid email");
    }

    [Then("back button and Android back should return to login")]
    public void ThenBackReturnsToLogin()
    {
        Forgot.TapBack();
        CheckBackOnLogin("Back button from forgot password");

        if (TestHost.Platform == MobilePlatform.Android)
        {
            OpenForgotPassword();
            if (Driver.IsKeyboardShown())
            {
                SafeBack();
            }

            SafeBack();
            CheckBackOnLogin("Android back from forgot password");
        }

        OpenForgotPassword();
    }

    /// <summary>The app must not reveal whether an email is registered: the same confirmation as for a registered one.</summary>
    [Then("an unregistered email should get the generic confirmation and Go to Login should open login")]
    public void ThenUnregisteredEmailConfirmation()
    {
        var page = Forgot;
        page.EnterEmail(UnregisteredResetEmail);
        _checks.Check(page.TapSend(), "Send could not be tapped for an unregistered email");
        if (page.IsConfirmationAlertVisible())
        {
            page.TapGoToLogin();
            CheckBackOnLogin("Go to Login after the reset confirmation");
        }
        else
        {
            _checks.Fail($"No generic confirmation for an unregistered email (evidence {page.SaveEvidence("forgot_unregistered")})");
            AccountFlows.EnsureLoginScreen();
        }

        _checks.AssertAll();
    }

    // ---------- Reset with the emailed temporary password ----------

    [When("user enters a registered email for reset")]
    public void WhenEnterRegisteredResetEmail()
    {
        Assert.That(string.IsNullOrWhiteSpace(ResetEmail), Is.False,
            "Missing GMAIL_ADDRESS in .env for the forgot password scenario");
        EnsureResetAccount();
        Forgot.EnterEmail(ResetEmail);
    }

    [When("user taps forgot password Send button")]
    public void WhenTapSendButton()
    {
        _context[ResetRequestedAtKey] = DateTime.UtcNow;
        Assert.That(Forgot.TapSend(), Is.True, "Unable to tap the Send button");
    }

    [Then("reset link confirmation message should be displayed")]
    public void ThenResetConfirmationDisplayed() =>
        Assert.That(Forgot.IsConfirmationAlertVisible(), Is.True, "Reset confirmation message was not displayed");

    [When("user retrieves the temporary password from email")]
    public void WhenRetrieveTemporaryPassword()
    {
        Assert.That(string.IsNullOrWhiteSpace(TestHost.GmailAddress), Is.False,
            "Missing GMAIL_ADDRESS in .env for the temporary password scenario");
        Assert.That(string.IsNullOrWhiteSpace(TestHost.GmailAppPassword), Is.False,
            "Missing GMAIL_APP_PASSWORD in .env for the temporary password scenario");

        var requestedAt = _context.TryGetValue(ResetRequestedAtKey, out DateTime value)
            ? value
            : DateTime.UtcNow.AddMinutes(-2);

        var tempPassword = GmailReader.FetchTemporaryPassword(
            TestHost.GmailAddress,
            TestHost.GmailAppPassword,
            requestedAt,
            recipient: ResetEmail);

        Assert.That(string.IsNullOrWhiteSpace(tempPassword), Is.False,
            "Temporary password email was not received or could not be parsed");
        _context[TempPasswordKey] = tempPassword!;
    }

    [When("user logs in with the temporary password")]
    public void WhenLoginWithTemporaryPassword()
    {
        Assert.That(_context.TryGetValue(TempPasswordKey, out string tempPassword) && tempPassword.Length > 0, Is.True,
            "Temporary password was not retrieved before login");

        var forgot = Forgot;
        if (forgot.IsConfirmationAlertVisible(1))
        {
            forgot.TapGoToLogin();
        }

        AccountFlows.EnsureLoginScreen();
        var login = Login;
        login.ResetForm();
        login.LoginWithCredentials(ResetEmail, tempPassword);
    }

    [Then("user should be logged in successfully")]
    public void ThenUserLoggedIn()
    {
        var home = Home;
        AcceptSystemAlertsIfPresent();
        home.SkipTutorialIfPresent(10);
        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed.TotalSeconds < 60)
        {
            try
            {
                AcceptSystemAlertsIfPresent(1);
                home.SkipTutorialIfPresent(2);
                if (home.IsHomeDashboardVisible(2) || home.IsHomeLikeState())
                {
                    return;
                }

                home.DismissOopsIfPresent(1);
            }
            catch (WebDriverException)
            {
                // keep polling
            }

            Thread.Sleep(1000);
        }

        Assert.That(home.IsHomeDashboardVisible(5), Is.True, "Home was not visible after login with temporary password");
    }

    [When("user logs out from home menu")]
    public void WhenUserLogsOut() => Home.LogoutFromMenu();

    [Then("user should be on login screen")]
    public void ThenUserShouldBeOnLoginScreen() =>
        Assert.That(Login.IsLoginScreenShown(20), Is.True, "Login screen was not visible after sign out");
}
