using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>
/// Login screen steps. Checks are recorded instead of failing at once (a failed step skips the rest of the scenario), and
/// the last step of each scenario reports them all.
/// </summary>
[Binding]
[Scope(Feature = "Login screen")]
public sealed class LoginSteps
{
    private const string DummyPassword = "Toggle@123";
    private const string WrongPassword = "WrongPass@123";
    private const string UnregisteredEmail = "unknown.user@shoppix.test";

    private readonly List<string> _failures = new();
    private readonly List<(string Case, bool LoggedIn, string Detail)> _rejectedLogins = new();
    private string _orientation = "";

    private static LoginPage Login => PageFactory.Login();
    private static HomePage Home => PageFactory.Home();
    private static WelcomePage Welcome => PageFactory.Welcome();

    private void Check(bool passed, string failure)
    {
        if (!passed)
        {
            Console.WriteLine("CHECK FAILED: " + failure);
            _failures.Add(failure);
        }
    }

    private void AssertChecks() =>
        Assert.That(_failures, Is.Empty, "Checks failed:" + Environment.NewLine + string.Join(Environment.NewLine, _failures));

    private static bool OnLoginScreen(double timeout) => Login.IsLoginScreenShown(timeout);

    /// <summary>Back on the login screen; when not, records it with evidence and gets there so the next check can run.</summary>
    private void CheckBackOnLogin(string context)
    {
        if (OnLoginScreen(8))
        {
            return;
        }

        Check(false, $"{context}: the login screen was not displayed (evidence {Login.SaveEvidence("login_not_back")})");
        Assert.That(AccountFlows.TryReachLoginScreen(), Is.True, "Login screen could not be reached");
    }

    private static bool TogglePasswordUntil(LoginPage page, bool visible)
    {
        for (var i = 0; i < 2; i++)
        {
            page.TapPasswordToggle();
            if (visible ? page.WaitUntilPasswordVisibleAs(DummyPassword, 1.5) : page.WaitUntilPasswordHiddenFrom(DummyPassword, 1.5))
            {
                return true;
            }
        }

        return false;
    }

    [Given("user is on login screen")]
    public void GivenOnLoginScreen()
    {
        AccountFlows.EnsureLoginScreen();

        // iOS keeps validation messages until the next submit, and closing the keyboard with Done validates the empty
        // fields: a message left by an earlier scenario is cleared with one rejected login of an unregistered email.
        if (TestHost.Platform == MobilePlatform.Ios && Login.HasEmailFormatError())
        {
            AccountFlows.TryLogin(UnregisteredEmail, DummyPassword, out var detail, reactivate: false);
            Console.WriteLine($"Stale login validation message cleared by submitting {UnregisteredEmail}: {detail}");
            AccountFlows.EnsureLoginScreen();
        }

        Login.ResetForm();
    }

    // ---------- Content and on-device validation ----------

    [Then("login screen should display expected UI content")]
    public void ThenLoginContent()
    {
        var page = Login;
        // iOS: closing the keyboard ("Done") validates the empty fields, so this runs after the field checks.
        page.HideKeyboard();
        Check(page.IsLogoVisible(), "Login logo not visible");
        Check(page.IsHeadingVisible(), "Login heading not visible");
        Check(page.IsSubtitleVisible(), "Login subtitle not visible");
        Check(page.IsEmailLabelVisible(), "Email field label not visible");
        Check(page.IsEmailPlaceholderVisible(), "Email placeholder text not visible");
        Check(page.IsPasswordLabelVisible(), "Password field label not visible");
        Check(page.IsPasswordPlaceholderVisible(), "Password placeholder text not visible");
        Check(page.IsPasswordToggleVisible(), "Password visibility toggle icon not visible");
        Check(page.IsForgotPasswordVisible(), "Forgot password link not visible");
        Check(page.IsLoginButtonVisible(), "Login button not visible");
        Check(page.IsSocialLoginTextVisible(), "Social login section text not visible");
        Check(page.IsFacebookLoginButtonVisible(), "Facebook login button not visible");
        Check(page.IsSignUpLinkVisible(), "Sign up link not visible");
    }

    /// <summary>
    /// A valid email is kept without a format message; with a password filled, an invalid email must block the login:
    /// a disabled Login button (Android, probe 2026-12-06: no message is shown) or the format message, and a tap on Login
    /// keeps the user on the login screen.
    /// </summary>
    [Then("email field should keep a valid email and an invalid email should block login")]
    public void ThenEmailField()
    {
        var page = Login;
        page.EnterEmail(TestHost.Email);
        var shown = page.GetEmailValue();
        Check(string.Equals(shown.Trim(), TestHost.Email.Trim(), StringComparison.OrdinalIgnoreCase),
            $"Email field shows '{shown}' instead of '{TestHost.Email}'");
        page.EnterPassword(DummyPassword);
        if (page.HasEmailFormatError())
        {
            Check(false, $"A valid email shows the email format message (evidence {page.SaveEvidence("login_valid_email")})");
        }
        Check(page.IsLoginButtonEnabled(), "The Login button is not enabled with a valid email and a password");

        page.EnterEmail("invalid-email");
        var enabled = page.IsLoginButtonEnabled();
        page.TapLogin();
        var message = page.IsEmailFormatErrorVisible(enabled ? 3 : 0.5);
        Console.WriteLine($"Invalid email: Login button enabled={enabled}, format message={message}");
        Check(!enabled || message, "An invalid email neither disables the Login button nor shows the email format message");
        Check(OnLoginScreen(3) && !page.IsInvalidAlertVisible(1),
            "Login with an invalid email format left the login screen or reached the server");
        page.ResetForm();
    }

    [Then("password should be masked and the visibility toggle should show and hide it")]
    public void ThenPasswordToggle()
    {
        var page = Login;
        page.EnterPassword(DummyPassword);
        Check(page.IsPasswordMasked(), "The typed password is not masked");
        Check(TogglePasswordUntil(page, visible: true) && page.IsPasswordVisibleAs(DummyPassword),
            "The visibility toggle did not show the typed password");
        Check(TogglePasswordUntil(page, visible: false) && page.IsPasswordHiddenFrom(DummyPassword),
            "The visibility toggle did not mask the password again");
        page.ResetForm();
    }

    /// <summary>
    /// With an empty field the Login button must be disabled (or show the field's required message) and a tap must keep
    /// the user on the login screen; with both fields filled it must be enabled.
    /// </summary>
    [Then("login should be blocked while email or password is empty")]
    public void ThenLoginBlockedWhileEmpty()
    {
        var page = Login;
        foreach (var (context, email, password, required) in new (string, string, string, Func<bool>)[]
                 {
                     ("Both fields empty", "", "", () => false),
                     ("Empty password", TestHost.Email, "", page.IsPasswordRequiredErrorVisible),
                     ("Empty email", "", DummyPassword, page.IsEmailRequiredErrorVisible),
                 })
        {
            page.EnterEmail(email);
            page.EnterPassword(password);
            var enabled = page.IsLoginButtonEnabled();
            page.TapLogin();
            Check(!enabled || required(), $"{context}: the Login button is enabled and no required message is shown");
            Check(OnLoginScreen(3) && !page.IsInvalidAlertVisible(1), $"{context}: tapping Login left the login screen");
        }

        page.ResetForm();
    }

    // ---------- Resilience ----------

    [When("app is sent to background")]
    public void WhenAppBackground() => SendAppToBackground();

    [When("app is brought to foreground")]
    public void WhenAppForeground() => ResumeAppFromRecents();

    [When("device orientation is changed")]
    public void WhenOrientationChanged()
    {
        _orientation = RotateToLandscape();
        Console.WriteLine($"Orientation after rotating: {_orientation}");
    }

    private void CheckLoginContent(string context)
    {
        var page = Login;
        if (!OnLoginScreen(8))
        {
            Check(false, $"{context}: the login screen was not displayed (evidence {page.SaveEvidence("login_" + context.Replace(' ', '_'))})");
            return;
        }

        Check(page.IsLogoVisible(), $"{context}: login logo not visible");
        Check(page.AreFieldLabelsVisible(), $"{context}: email and password labels not visible");
        Check(page.IsLoginButtonVisible(), $"{context}: Login button not visible");
    }

    [Then("login screen should be displayed with its content")]
    public void ThenLoginAfterResume() => CheckLoginContent("after background and resume");

    [Then("login screen should be displayed with its content in landscape and back in portrait")]
    public void ThenLoginAfterRotation()
    {
        CheckLoginContent($"in landscape ({_orientation})");
        RotateToPortrait();
        CheckLoginContent("back in portrait");
        AssertChecks();
    }

    // ---------- Server answers ----------

    /// <summary>One failed login on the .env account per run: the stage backend locks an account after about three.</summary>
    [When("user logs in with a wrong password and with an unregistered email")]
    public void WhenWrongLogins()
    {
        foreach (var (name, email, password) in new[]
                 {
                     ("Wrong password", TestHost.Email, WrongPassword),
                     ("Unregistered email", UnregisteredEmail, TestHost.Password),
                 })
        {
            var loggedIn = AccountFlows.TryLogin(email, password, out var detail, reactivate: false);
            Console.WriteLine($"{name}: {email} -> loggedIn={loggedIn} {detail}");
            _rejectedLogins.Add((name, loggedIn, detail));
        }
    }

    [Then("each login should be rejected with the invalid credentials alert")]
    public void ThenEachLoginRejected()
    {
        var messages = TestHost.LoginData.ExpectedInvalidMessages;
        foreach (var (name, loggedIn, detail) in _rejectedLogins)
        {
            Check(!loggedIn, $"{name}: the login succeeded");
            Check(messages.Any(m => detail.Contains(m.TrimEnd('.', ' '), StringComparison.OrdinalIgnoreCase)),
                $"{name}: expected the invalid credentials alert ({string.Join(" / ", messages)}), got '{detail}'");
        }
    }

    [When("user logs in with valid credentials")]
    public void WhenValidLogin()
    {
        if (!AccountFlows.TryLogin(TestHost.Email, TestHost.Password, out var detail))
        {
            Check(false, $"Login with valid credentials failed: {detail}");
        }
    }

    [Then("home screen should be displayed")]
    public void ThenHome()
    {
        Assert.That(Home.IsHomeHeaderVisible(10), Is.True,
            "Home was not displayed after login with valid credentials:" + Environment.NewLine + string.Join(Environment.NewLine, _failures));
    }

    [When("user logs out from home menu")]
    public void WhenLogout() => Home.LogoutFromMenu();

    [Then("login screen should be displayed after logout")]
    public void ThenLoginAfterLogout()
    {
        if (!OnLoginScreen(20))
        {
            Check(false, $"Login screen was not displayed after logout (evidence {Login.SaveEvidence("login_after_logout")})");
        }
        AccountFlows.TryReachLoginScreen();
        AssertChecks();
    }

    // ---------- Navigation ----------

    [Then("forgot password link should open the forgot password screen and its back button should return to login")]
    public void ThenForgotPasswordLink()
    {
        var page = Login;
        page.TapForgotPassword();
        if (page.IsForgotPasswordScreenVisible())
        {
            PageFactory.ForgotPassword().TapBack();
            CheckBackOnLogin("Back from forgot password");
            return;
        }

        Check(false, $"Forgot password link did not open the forgot password screen (evidence {page.SaveEvidence("login_forgot")})");
        CheckBackOnLogin("Forgot password link");
    }

    /// <summary>
    /// The sign up link leads to the registration form (Android) or the welcome screen with the registration choices; both
    /// are polled together so neither wait delays the other.
    /// </summary>
    [Then("sign up link should leave the login screen for sign up and the user should get back to login")]
    public void ThenSignUpLink()
    {
        var page = Login;
        var registration = PageFactory.Registration();
        page.TapSignUp();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var screen = "";
        var waitingList = PageFactory.WaitingList();
        while (screen.Length == 0 && sw.Elapsed.TotalSeconds < 8)
        {
            // With the waiting list ON (permanent since 17/12/2026) Android 14.0.0 (1798614205) opens the waiting list form.
            screen = registration.IsRegistrationScreenVisible(0.5) ? "registration"
                : Welcome.IsWelcomeVisible(0.5) ? "welcome"
                : waitingList.IsWaitingListVisible(0.5) ? "waiting list" : "";
        }

        Console.WriteLine($"Sign up opened: {(screen.Length > 0 ? screen : "nothing known")}");
        if (screen == "waiting list")
        {
            SafeBack();
            CheckBackOnLogin("Back from the waiting list after sign up");
            return;
        }

        if (screen == "welcome")
        {
            Welcome.TapLoginAsExistingUser();
            CheckBackOnLogin("Login as existing user after sign up");
            return;
        }

        if (screen == "registration")
        {
            if (TestHost.Platform == MobilePlatform.Android)
            {
                SafeBack();
                CheckBackOnLogin("Android back from registration after sign up");
                return;
            }

            Assert.That(AccountFlows.TryReachLoginScreen(), Is.True, "Login screen could not be reached from registration");
            return;
        }

        Check(false, $"Sign up link opened neither the welcome nor the registration screen (evidence {page.SaveEvidence("login_signup")})");
        CheckBackOnLogin("Sign up link");
    }

    /// <summary>The Facebook login is the same flow as from settings, so the settings page helpers detect and cancel it.</summary>
    [Then("Facebook login should open and cancelling it should return to login")]
    public void ThenFacebookLogin()
    {
        var page = Login;
        var facebook = PageFactory.Settings();
        page.TapFacebookLogin();
        if (facebook.IsFacebookFlowShown())
        {
            facebook.CancelFacebook();
            CheckBackOnLogin("After cancelling the Facebook login");
            return;
        }

        Check(false, $"The Facebook login was not displayed (evidence {page.SaveEvidence("login_facebook")})");
        CheckBackOnLogin("Facebook login");
    }

    [Then("Android back should open the welcome screen and login as existing user should return to login")]
    public void ThenAndroidBack()
    {
        if (TestHost.Platform == MobilePlatform.Android)
        {
            if (Driver.IsKeyboardShown())
            {
                SafeBack();
            }

            SafeBack();
            if (Welcome.IsWelcomeVisible(6))
            {
                Welcome.TapLoginAsExistingUser();
                CheckBackOnLogin("Login as existing user after Android back");
            }
            else
            {
                Check(false, $"Android back from login did not open the welcome screen (evidence {Login.SaveEvidence("login_back")})");
                CheckBackOnLogin("Android back");
            }
        }

        AssertChecks();
    }
}
