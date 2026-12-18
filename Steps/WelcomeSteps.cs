using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>Welcome screen steps; checks are recorded (<see cref="SoftChecks"/>) and the last step reports them.</summary>
[Binding]
[Scope(Feature = "Welcome screen")]
public sealed class WelcomeSteps
{
    private readonly SoftChecks _checks;
    private string _orientation = "";

    public WelcomeSteps(SoftChecks checks) => _checks = checks;

    private static WelcomePage Welcome => PageFactory.Welcome();
    private static LoginPage Login => PageFactory.Login();
    private static RegistrationPage Registration => PageFactory.Registration();

    /// <summary>Back on welcome; when not, records it with evidence and gets there so the next check can run.</summary>
    private void CheckBackOnWelcome(string context)
    {
        if (Welcome.IsWelcomeVisible(8))
        {
            return;
        }

        _checks.Fail($"{context}: the welcome screen was not displayed (evidence {Welcome.SaveEvidence("welcome_not_back")})");
        AccountFlows.EnsureWelcomeScreen();
    }

    /// <summary>From login back to welcome: Android system back (the keyboard takes the first one), iOS the sign up link.</summary>
    private static void LeaveLoginForWelcome()
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            Login.OpenWelcome();
            return;
        }

        if (Driver.IsKeyboardShown())
        {
            SafeBack();
        }

        SafeBack();
    }

    [Given("user is on welcome screen")]
    public void GivenOnWelcome() => AccountFlows.EnsureWelcomeScreen();

    [Then("welcome screen should display expected UI content")]
    public void ThenWelcomeContent()
    {
        var page = Welcome;
        _checks.Check(page.IsLogoVisible(), "Kantar logo not visible");
        _checks.Check(page.IsHeadingVisible(), "Welcome heading not visible");
        _checks.Check(page.IsSubtitleVisible(), "Welcome subtitle not visible");
        _checks.Check(page.IsLoginCtaVisible(), "'Login as existing user' not visible");
        _checks.Check(page.IsOrRegisterTextVisible(), "'or register with' text not visible");
        _checks.Check(page.IsFacebookIconVisible(), "Facebook registration icon not visible");
        _checks.Check(page.IsEmailIconVisible(), "Email registration icon not visible");
        _checks.Check(page.IsFooterVersionVisible(), "Version text not visible");
        _checks.Check(page.IsFooterStageVisible(), "Environment label not visible");
        _checks.Check(page.HasAppleSignUp() == (TestHost.Platform == MobilePlatform.Ios),
            TestHost.Platform == MobilePlatform.Ios ? "iOS welcome has no 'Sign up with Apple'" : "Android welcome offers an Apple sign up");
    }

    [Then("login as existing user should open login and the user should get back to welcome")]
    public void ThenLoginAsExistingUser()
    {
        Welcome.TapLoginAsExistingUser();
        if (!Login.IsLoginScreenShown(12))
        {
            _checks.Fail($"'Login as existing user' did not open login (evidence {Welcome.SaveEvidence("welcome_login")})");
            AccountFlows.EnsureWelcomeScreen();
            return;
        }

        LeaveLoginForWelcome();
        CheckBackOnWelcome(TestHost.Platform == MobilePlatform.Ios ? "Sign up link from login" : "Android back from login");
    }

    /// <summary>
    /// Login must open once: on Android a single back must return to welcome (a second login screen on the stack would
    /// show login again).
    /// </summary>
    [Then("a quick double tap on login as existing user should open login only once")]
    public void ThenDoubleTapOpensLoginOnce()
    {
        Welcome.DoubleTapLoginAsExistingUser();
        if (!Login.IsLoginScreenShown(12))
        {
            _checks.Fail($"A double tap on 'Login as existing user' did not open login (evidence {Welcome.SaveEvidence("welcome_double_tap")})");
            AccountFlows.EnsureWelcomeScreen();
            return;
        }

        LeaveLoginForWelcome();
        if (TestHost.Platform == MobilePlatform.Android && Login.IsLoginScreenVisible(2))
        {
            _checks.Fail("A double tap on 'Login as existing user' opened login twice: one back still shows login");
        }

        CheckBackOnWelcome("After the double tap and back");
    }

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

    private void CheckWelcomeContent(string context)
    {
        var page = Welcome;
        if (!page.IsWelcomeVisible(8))
        {
            _checks.Fail($"{context}: the welcome screen was not displayed (evidence {page.SaveEvidence("welcome_" + context.Replace(' ', '_'))})");
            return;
        }

        _checks.Check(page.IsCoreWelcomeContentVisible(), $"{context}: welcome content (logo, heading, subtitle, login, register text) not displayed");
    }

    [Then("welcome screen should be displayed with its content")]
    public void ThenWelcomeAfterResume() => CheckWelcomeContent("after background and resume");

    [Then("welcome screen should be displayed with its content in landscape and back in portrait")]
    public void ThenWelcomeAfterRotation()
    {
        CheckWelcomeContent($"in landscape ({_orientation})");
        RotateToPortrait();
        CheckWelcomeContent("back in portrait");
    }

    /// <summary>Welcome is the root screen: Android back leaves the app (or stays on welcome), and the app reopens on welcome.</summary>
    [Then("Android back on welcome should leave the app and reopening it should show welcome or login")]
    public void ThenAndroidBackOnWelcome()
    {
        if (TestHost.Platform == MobilePlatform.Android)
        {
            SafeBack();
            Thread.Sleep(1500);
            string source;
            try
            {
                source = StepHelpers.FullSource() ?? "";
            }
            catch
            {
                source = "";
            }

            var stillInApp = source.Contains($"package=\"{AppPackage}\"");
            Console.WriteLine($"Android back on welcome: {(stillInApp ? "the app stayed in front" : "the app was left")}");
            _checks.Check(!stillInApp || Welcome.IsWelcomeVisible(2),
                () => $"Android back on welcome opened another app screen (evidence {Welcome.SaveEvidence("welcome_back")})");
            ActivateApp();
            // After a previous login the app may start on login with the last email filled in (run wfr_android_local_run1).
            var reopened = Welcome.IsWelcomeVisible(15) ? "welcome" : Login.IsLoginScreenShown(3) ? "login" : "";
            Console.WriteLine($"Reopened after Android back on: {(reopened.Length > 0 ? reopened : "an unknown screen")}");
            _checks.Check(reopened.Length > 0,
                () => $"Reopening the app after Android back showed neither welcome nor login (evidence {Welcome.SaveEvidence("welcome_reopen")})");
        }

        _checks.AssertAll();
    }

    /// <summary>The Facebook login is the same flow as from settings, so the settings page helpers detect and cancel it.</summary>
    [Then("Facebook registration should open and cancelling it should return to welcome")]
    public void ThenFacebookRegistration()
    {
        var facebook = PageFactory.Settings();
        Welcome.TapFacebookRegistrationIcon();
        if (facebook.IsFacebookFlowShown())
        {
            facebook.CancelFacebook();
            CheckBackOnWelcome("After cancelling the Facebook registration");
            return;
        }

        _checks.Fail($"The Facebook registration was not displayed (evidence {Welcome.SaveEvidence("welcome_facebook")})");
        CheckBackOnWelcome("Facebook registration");
    }

    /// <summary>The email icon opens the registration form, or the waiting list form when the environment has it enabled.</summary>
    [Then("email registration should open and its back button and Android back should return to welcome")]
    public void ThenEmailRegistration()
    {
        foreach (var useSystemBack in TestHost.Platform == MobilePlatform.Android ? new[] { false, true } : new[] { false })
        {
            Welcome.TapEmailRegistrationIcon();
            // Both screens polled together: waiting for registration alone cost 10s per pass when the waiting list opens.
            var registration = false;
            var waitingList = false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!registration && !waitingList && sw.Elapsed.TotalSeconds < 10)
            {
                registration = Registration.IsRegistrationScreenVisible(0.5);
                waitingList = !registration && PageFactory.WaitingList().IsWaitingListVisible(0.5);
            }

            if (!registration && !waitingList)
            {
                _checks.Fail($"The email icon opened neither registration nor the waiting list (evidence {Welcome.SaveEvidence("welcome_email")})");
                AccountFlows.EnsureWelcomeScreen();
                break;
            }

            if (useSystemBack)
            {
                if (Driver.IsKeyboardShown())
                {
                    SafeBack();
                }

                SafeBack();
            }
            else if (registration)
            {
                Registration.TapBack();
            }
            else
            {
                PageFactory.WaitingList().TapBack();
            }

            CheckBackOnWelcome($"{(useSystemBack ? "Android back" : "Back button")} from {(registration ? "registration" : "the waiting list")}");
        }

        _checks.AssertAll();
    }
}
