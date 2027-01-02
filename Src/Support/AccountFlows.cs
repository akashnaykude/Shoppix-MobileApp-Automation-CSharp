using System.Diagnostics;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenQA.Selenium;
using Shoppix.MobileApp.Automation.Core;
using Shoppix.MobileApp.Automation.Pages;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>An account created by a scenario; <see cref="Password"/> tracks every successful change.</summary>
public sealed class FreshAccount
{
    public FreshAccount(string email, string password)
    {
        Email = email;
        Password = password;
    }

    public string Email { get; set; }

    public string Password { get; set; }
}

/// <summary>
/// Cross-screen account flows shared by settings scenarios: login/logout, fresh-account
/// registration and cleanup, and navigation from home into Settings screens.
/// </summary>
public static class AccountFlows
{
    /// <summary>Account the app is logged in with, as far as the suite knows (null = logged out / unknown).</summary>
    public static string? LoggedInEmail { get; private set; }

    // Set by WaitForHome when it waited out a backend rate-limit alert, so callers retry.
    private static bool _lastWaitWasRateLimited;

    // Set by WaitForHome when the login reached the reactivate screen (the account is deactivated).
    private static bool _lastWaitShowedReactivate;

    // True when the last WaitForHome relaunched the app from the "Device not supported" screen.
    private static bool _lastWaitWasRelaunched;

    /// <summary>True when the last login attempt stopped on the reactivate screen.</summary>
    public static bool LastLoginShowedReactivate => _lastWaitShowedReactivate;

    private static LoginPage Login => PageFactory.Login();
    private static HomePage Home => PageFactory.Home();
    private static WelcomePage Welcome => PageFactory.Welcome();
    private static SettingsPage Settings => PageFactory.Settings();

    /// <summary>
    /// Unique address for a fresh account. A Gmail "+alias" of GMAIL_ADDRESS so its emails
    /// (verify, password reset) reach the test inbox; tag must be alphanumeric.
    /// </summary>
    public static string FreshEmail(string tag)
    {
        var ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var gmail = TestHost.GmailAddress;
        var at = gmail.IndexOf('@');
        return at > 0 ? $"{gmail[..at]}+{tag}{ts}{gmail[at..]}" : $"autoreg_{tag}{ts}@test.com";
    }

    private enum AppScreen
    {
        Other,
        Alert,
        Tutorial,
        Welcome,
        Login,
        Home,
        Outside,
        LoggedOutNotice,
        /// <summary>"Welcome back!" terms + Reactivate screen shown when a deactivated account logs in.</summary>
        Reactivate,
        /// <summary>
        /// "Device not supported! ... can't run on rooted devices": shown intermittently on the (not rooted) local test
        /// device; relaunching the app clears it (tester-confirmed false positive, ignored on request).
        /// </summary>
        DeviceNotSupported,
    }

    /// <summary>
    /// Classifies the current screen from a single page-source read (one round trip instead of a
    /// lookup with its own timeout per candidate screen). Markers verified against the discovery
    /// captures of both platforms: an in-app alert is the only screen with an "OK" button.
    /// </summary>
    private static AppScreen Detect(out string source)
    {
        try
        {
            source = FullSource() ?? "";
        }
        catch (WebDriverException)
        {
            source = "";
            return AppScreen.Other;
        }

        // Android: another app (launcher after a Back too many, Teams PIN screen...) is in front.
        if (TestHost.Platform == MobilePlatform.Android && !string.IsNullOrEmpty(AppPackage) &&
            source.Length > 0 && !source.Contains($"package=\"{AppPackage}\""))
        {
            return AppScreen.Outside;
        }

        var lower = source.ToLowerInvariant();
        if (lower.Contains("device not supported"))
        {
            return AppScreen.DeviceNotSupported;
        }

        if (lower.Contains("you have been logged out"))
        {
            return AppScreen.LoggedOutNotice;
        }

        if (Regex.IsMatch(source, "(name|label|text)=\"OK\""))
        {
            return AppScreen.Alert;
        }

        if (lower.Contains("please review and accept the terms"))
        {
            return AppScreen.Reactivate;
        }

        if (lower.Contains("we are shoppix"))
        {
            return AppScreen.Tutorial;
        }

        if (lower.Contains("login as existing user"))
        {
            return AppScreen.Welcome;
        }

        if (lower.Contains("welcome back") && lower.Contains("forgot password"))
        {
            return AppScreen.Login;
        }

        if (lower.Contains("menu_action_setting") || source.Contains("name=\"line.3.horizontal\"") || source.Contains("label=\"Menu\""))
        {
            return AppScreen.Home;
        }

        // Android: the My Profile update reminder popup on Home is the only window in the tree while it shows (ut/t04).
        if (lower.Contains("have you updated your profile") && Regex.IsMatch(source, ":id/dialog_\\w+_trigger\""))
        {
            return AppScreen.Home;
        }

        return AppScreen.Other;
    }

    private static void DismissAppAlert() => PageFactory.ChangePassword().DismissAlert(2);

    private static void BringAppToFront()
    {
        Console.WriteLine("Shoppix was not in the foreground; activating it again");
        ActivateApp();
        Thread.Sleep(1500);

        // Another app started from Shoppix (e.g. the Facebook app's "Continue as ..." screen) sits in Shoppix's task, so
        // activating Shoppix shows it again: Back closes it without signing in.
        if (TestHost.Platform == MobilePlatform.Android && Detect(out _) == AppScreen.Outside)
        {
            Console.WriteLine("Another app is still on top of Shoppix; pressing Back to close it");
            SafeBack();
            Thread.Sleep(1000);
        }
    }

    private static void RelaunchFromDeviceNotSupported()
    {
        Console.WriteLine("WARNING: the app showed \"Device not supported! (rooted device)\" (known false positive on this device): relaunching it");
        SoftRelaunchApp();
        Thread.Sleep(3000);
    }

    /// <summary>"Something went wrong - you have been logged out" screen: its only action leads to login.</summary>
    private static void TapLogBackIn()
    {
        LoggedInEmail = null;
        var button = FullFindElements(OpenQA.Selenium.By.XPath(
            "//*[@text='Log back in' or @label='Log back in' or @name='Log back in']"));
        if (button.Count > 0)
        {
            button[0].Click();
            Thread.Sleep(1500);
        }
    }

    private static void StepBack()
    {
        // Unknown screens are often mid-transition (e.g. sign-out loading before login). Back there
        // closes the app on Android once login is the root screen, so only go back if it persists.
        Thread.Sleep(800);
        if (Detect(out _) != AppScreen.Other)
        {
            return;
        }

        if (TestHost.Platform == MobilePlatform.Ios)
        {
            // The forgot password "Check your email" overlay hides Back; only "Go to Login" leaves it (run fr_ios_rest).
            var forgot = PageFactory.ForgotPassword();
            if (forgot.IsConfirmationAlertVisible(0.5))
            {
                forgot.TapGoToLogin();
            }
            else
            {
                Settings.TapBack();
            }
        }
        else
        {
            // A first-visit tutorial (e.g. the Surveys one) ignores the system Back (run fx7_L_notifications): its own Back.
            var tutorialBack = Driver.FindElements(AppiumBy.AndroidUIAutomator(
                "new UiSelector().descriptionMatches(\"tutorial\\\\w*_button_back\")")).FirstOrDefault();
            if (tutorialBack is not null)
            {
                tutorialBack.Click();
            }
            else
            {
                SafeBack();
            }
        }

        Thread.Sleep(600);
    }

    /// <summary>
    /// After a relaunch: waits while the app still shows its splash (no known screen yet) instead of stepping back on it
    /// (run dm_and_yd4: ReturnToHome pressed Back on the splash, ~3 s a relaunch), then returns to home as usual.
    /// </summary>
    public static bool ReturnToHomeAfterRelaunch(double timeout = 20)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            var screen = Detect(out _);
            if (screen == AppScreen.Home)
            {
                return true;
            }

            // Right after the relaunch the launcher can still be on top for a moment (Redmi, run rr_L_your_details: the
            // first read showed com.miui.home): keep waiting instead of stepping back on the splash that follows.
            if (screen != AppScreen.Other && screen != AppScreen.Outside)
            {
                break;
            }

            Thread.Sleep(200);
        }

        return ReturnToHome();
    }

    private static bool s_relaunching;

    /// <summary>Navigates back until the home screen is shown. False when the app is logged out.</summary>
    public static bool ReturnToHome()
    {
        if (BackToHome())
        {
            return true;
        }

        return RelaunchWhenStuck(AppScreen.Home, () => ReturnToHomeAfterRelaunch());
    }

    /// <summary>
    /// Back cannot leave some screens (a survey: Back opens "Leave survey?", the next Back closes it again; run
    /// sanity_v14_1229bs cascaded 8 steps that way): relaunch the app once instead of failing every later step.
    /// </summary>
    private static bool RelaunchWhenStuck(AppScreen target, Func<bool> again)
    {
        var screen = Detect(out _);
        if (s_relaunching || screen == target || screen is AppScreen.Login or AppScreen.Welcome or AppScreen.Reactivate
                or AppScreen.LoggedOutNotice)
        {
            return screen == target;
        }

        s_relaunching = true;
        try
        {
            Console.WriteLine($"Stuck on a screen Back cannot leave ({screen}): relaunching the app");
            SoftRelaunchApp();
            return again();
        }
        finally
        {
            s_relaunching = false;
        }
    }

    private static bool BackToHome()
    {
        for (var i = 0; i < 6; i++)
        {
            switch (Detect(out _))
            {
                case AppScreen.Home:
                    return true;
                case AppScreen.Login:
                case AppScreen.Welcome:
                    LoggedInEmail = null;
                    return false;
                case AppScreen.Alert:
                    DismissAppAlert();
                    break;
                case AppScreen.Tutorial:
                    Home.SkipTutorialIfPresent(10);
                    break;
                case AppScreen.Outside:
                    BringAppToFront();
                    break;
                case AppScreen.DeviceNotSupported:
                    RelaunchFromDeviceNotSupported();
                    break;
                case AppScreen.LoggedOutNotice:
                    TapLogBackIn();
                    return false;
                case AppScreen.Reactivate:
                    LoggedInEmail = null;
                    return false;
                default:
                    StepBack();
                    break;
            }
        }

        return Detect(out _) == AppScreen.Home;
    }

    /// <summary>Gets to the login screen, logging out first when a session is active.</summary>
    public static void EnsureLoginScreen() =>
        Assert.That(TryReachLoginScreen(), Is.True, "Login screen could not be reached");

    public static bool TryReachLoginScreen() => TryReach(AppScreen.Login);

    public static void EnsureWelcomeScreen() =>
        Assert.That(TryReach(AppScreen.Welcome), Is.True, "Welcome screen could not be reached");

    /// <summary>
    /// Gets to the logged-out welcome or login screen. Home logs out; the other logged-out screen is
    /// left via "Login as existing user" (welcome -> login) or <see cref="LoginPage.OpenWelcome"/>.
    /// </summary>
    private static bool TryReach(AppScreen target)
    {
        if (TryReachOnce(target))
        {
            return true;
        }

        if (s_relaunching || Detect(out _) is AppScreen.Home or AppScreen.Login or AppScreen.Welcome)
        {
            return Detect(out _) == target;
        }

        s_relaunching = true;
        try
        {
            Console.WriteLine($"Could not reach {target} with Back: relaunching the app");
            SoftRelaunchApp();
            ReturnToHomeAfterRelaunch();
            return TryReachOnce(target);
        }
        finally
        {
            s_relaunching = false;
        }
    }

    private static bool TryReachOnce(AppScreen target)
    {
        for (var i = 0; i < 8; i++)
        {
            try
            {
                var screen = Detect(out _);
                if (screen == target)
                {
                    // Screens pass through others while animating (e.g. welcome right after sign-out): confirm.
                    Thread.Sleep(700);
                    if (Detect(out _) == target)
                    {
                        LoggedInEmail = null;
                        return true;
                    }

                    continue;
                }

                switch (screen)
                {
                    case AppScreen.Alert:
                        DismissAppAlert();
                        break;
                    case AppScreen.Home:
                        Home.LogoutFromMenu();
                        LoggedInEmail = null;
                        break;
                    case AppScreen.Tutorial:
                        Home.SkipTutorialIfPresent(10);
                        break;
                    case AppScreen.Welcome:
                        Login.NavigateToLoginIfNeeded();
                        break;
                    case AppScreen.Login:
                        Login.OpenWelcome();
                        break;
                    case AppScreen.Outside:
                        BringAppToFront();
                        break;
                    case AppScreen.DeviceNotSupported:
                        RelaunchFromDeviceNotSupported();
                        break;
                    case AppScreen.LoggedOutNotice:
                        TapLogBackIn();
                        break;
                    case AppScreen.Reactivate:
                        // Back leaves it to login without reactivating.
                        PageFactory.DeactivateAccount().TapBack();
                        Thread.Sleep(800);
                        break;
                    default:
                        StepBack();
                        break;
                }
            }
            catch (WebDriverException)
            {
                // screen changed mid-step; re-evaluate on the next pass
            }
        }

        return Detect(out _) == target;
    }

    /// <summary>
    /// <see cref="WaitForHome"/> stops on the onboarding tutorial instead of skipping it (a test that checks the tutorial of
    /// a new account sets it around <see cref="RegisterFreshAccount"/>).
    /// </summary>
    public static bool StopAtTutorial { get; set; }

    /// <summary>
    /// Waits for home after login/registration, accepting the iOS notification permission dialog and
    /// skipping the tutorial. False as soon as the app shows an alert (e.g. invalid credentials).
    /// </summary>
    public static bool WaitForHome(double timeout = 45)
    {
        _lastWaitWasRateLimited = false;
        _lastWaitShowedReactivate = false;
        _lastWaitWasRelaunched = false;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            try
            {
                AcceptSystemAlertsIfPresent(1);
                switch (Detect(out var source))
                {
                    case AppScreen.Home:
                        return true;
                    case AppScreen.Reactivate:
                        _lastWaitShowedReactivate = true;
                        return false;
                    case AppScreen.Tutorial:
                        if (StopAtTutorial)
                        {
                            return true;
                        }

                        Home.SkipTutorialIfPresent(10);
                        break;
                    case AppScreen.Outside:
                        BringAppToFront();
                        break;
                    case AppScreen.DeviceNotSupported:
                        // The login did not get through: the caller logs in again after the relaunch.
                        RelaunchFromDeviceNotSupported();
                        _lastWaitWasRelaunched = true;
                        return Detect(out _) == AppScreen.Home;
                    case AppScreen.LoggedOutNotice:
                        TapLogBackIn();
                        return false;
                    case AppScreen.Alert:
                        if (source.Contains("Oops"))
                        {
                            Home.DismissOopsIfPresent(1);
                            break;
                        }

                        if (RateLimit.IsShown(source))
                        {
                            DismissAppAlert();
                            RateLimit.WaitOut(source);
                            _lastWaitWasRateLimited = true;
                        }

                        return false;
                }
            }
            catch (WebDriverException)
            {
                // keep polling
            }

            // One page-source read is the poll (~0.2 s on the device): a short pause finds home sooner (was 500 ms).
            Thread.Sleep(200);
        }

        return Detect(out _) == AppScreen.Home;
    }

    /// <summary>
    /// Logs in from any screen. Returns false (with a reason) when the password field did not keep the
    /// typed value or the app rejected the credentials; an invalid-credentials alert is dismissed.
    /// A deactivated account is reactivated (terms ticked + Reactivate) unless <paramref name="reactivate"/> is false.
    /// </summary>
    public static bool TryLogin(string email, string password, out string detail, bool reactivate = true)
    {
        _lastWaitShowedReactivate = false;
        if (!TryReachLoginScreen())
        {
            detail = "login screen could not be reached";
            return false;
        }

        var login = Login;
        var kept = false;
        var typed = "";
        for (var attempt = 0; attempt < 3; attempt++)
        {
            login.ResetForm();
            kept = login.LoginWithVerifiedCredentials(email, password);
            typed = BasePage.LastTypedValue;

            if (WaitForHome())
            {
                LoggedInEmail = email;
                detail = kept ? "" : $"logged in although the password field showed {typed.Length} characters";
                return true;
            }

            if (_lastWaitShowedReactivate)
            {
                if (!reactivate)
                {
                    detail = "the account is deactivated: the reactivate screen is shown";
                    return false;
                }

                Console.WriteLine($"Account {email} was deactivated: reactivating it");
                if (Reactivate())
                {
                    LoggedInEmail = email;
                    detail = "";
                    return true;
                }

                detail = "the account is deactivated and could not be reactivated";
                return false;
            }

            // Backend rate limit was waited out (alert already dismissed) or the app was relaunched from the
            // "Device not supported" screen: log in again.
            if (_lastWaitWasRelaunched)
            {
                if (!TryReachLoginScreen())
                {
                    break;
                }

                login = Login;
                continue;
            }

            if (!_lastWaitWasRateLimited)
            {
                break;
            }
        }

        detail = kept
            ? "login was rejected"
            : $"the login password field did not keep every typed character (typed {password.Length} characters, field showed {typed.Length})";
        if (login.IsInvalidAlertVisible(1))
        {
            var (_, message) = login.GetInvalidAlert(new[] { "Incorrect email or password entered. Please try again." }, 3);
            if (message.Length == 0)
            {
                // Not the known invalid-credentials copy: report what the alert says and keep the page source as evidence.
                var source = FullSource() ?? "";
                message = "unexpected: " + PageFactory.ChangePassword().VisibleTexts(source);
                try
                {
                    var file = Path.Combine(Hooks.FindProjectRoot(), "artifacts", "screenshots", $"login_unexpected_alert_{DateTime.Now:HHmmss}.xml");
                    File.WriteAllText(file, source);
                    message += $" [{Path.GetFileName(file)}]";
                }
                catch
                {
                    // evidence is best-effort
                }
            }

            detail += $" (alert: '{message}')";
            login.DismissInvalidAlert();
        }
        else
        {
            // Neither home nor an alert (e.g. a login that never answers): report what the screen shows.
            var source = FullSource() ?? "";
            detail += $" (no alert; screen shows: '{PageFactory.ChangePassword().VisibleTexts(source)}')";
            try
            {
                File.WriteAllText(Path.Combine(Hooks.FindProjectRoot(), "artifacts", "screenshots", $"login_no_answer_{DateTime.Now:HHmmss}.xml"), source);
            }
            catch
            {
                // evidence is best-effort
            }
        }

        return false;
    }

    public static void LoginAs(string email, string password)
    {
        Assert.That(TryLogin(email, password, out var detail), Is.True, $"Login as {email} failed: {detail}");
    }

    /// <summary>
    /// Logs in with a deactivated account and stops on the reactivate screen. False (with a reason) when the
    /// login went straight to home or was rejected.
    /// </summary>
    public static bool TryLoginToReactivateScreen(string email, string password, out string detail)
    {
        if (TryLogin(email, password, out detail, reactivate: false))
        {
            detail = "the login opened home directly (no reactivate screen): the account is not deactivated";
            return false;
        }

        return _lastWaitShowedReactivate;
    }

    /// <summary>On the reactivate screen: ticks the terms checkbox, taps Reactivate and waits for home.</summary>
    private static bool Reactivate()
    {
        var page = PageFactory.DeactivateAccount();
        if (!page.IsTermsChecked())
        {
            page.TapTermsCheckbox();
        }

        page.TapReactivate();
        return WaitForHomeAfterReactivate();
    }

    /// <summary>After tapping Reactivate: waits for home while the reactivate screen is still shown.</summary>
    public static bool WaitForHomeAfterReactivate(double timeout = 30)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (WaitForHome(Math.Max(1, timeout - sw.Elapsed.TotalSeconds)))
            {
                return true;
            }

            if (!_lastWaitShowedReactivate)
            {
                return false;
            }

            Thread.Sleep(700);
        }

        return false;
    }

    /// <summary>True when the logged-out login or welcome screen is shown within <paramref name="timeout"/>.</summary>
    public static bool WaitForLoggedOutScreen(double timeout = 20) => WaitForLoggedOutScreenName(timeout) is not null;

    /// <summary>The logged-out login or welcome screen within <paramref name="timeout"/>, else null.</summary>
    public static string? WaitForLoggedOutScreenName(double timeout = 20)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            if (Detect(out _) is var screen and (AppScreen.Login or AppScreen.Welcome))
            {
                LoggedInEmail = null;
                return screen.ToString();
            }

            Thread.Sleep(200);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return null;
    }

    /// <summary>The app reached home with <paramref name="email"/> outside the login helpers (e.g. after Reactivate).</summary>
    public static void NoteLoggedIn(string email) => LoggedInEmail = email;

    public static void NoteLoggedOut() => LoggedInEmail = null;

    /// <summary>Ensures the app is logged in as <paramref name="email"/> and on the home screen.</summary>
    public static void EnsureLoggedInAs(string email, string password)
    {
        if (LoggedInEmail == email && ReturnToHome())
        {
            return;
        }

        if (AdoptSessionIfLoggedInAs(email))
        {
            return;
        }

        LoginAs(email, password);
    }

    private static bool _sessionAdoptionChecked;

    /// <summary>
    /// Once per test process: the app may still be logged in from the previous run, which the suite cannot know.
    /// The Change email screen tells which account it is, so that account can be kept (measured: a logout + login
    /// costs ~25-45s locally, this check ~6s). Returns the logged-in email, null when logged out or unknown.
    /// </summary>
    public static string? AdoptCurrentSession()
    {
        if (_sessionAdoptionChecked || LoggedInEmail is not null)
        {
            return LoggedInEmail;
        }

        _sessionAdoptionChecked = true;
        try
        {
            // ReturnToHome also leaves a settings / option screen the previous run ended on.
            if (!ReturnToHome())
            {
                return null;
            }

            var shown = OpenChangeEmail().CurrentEmail();
            ReturnToHome();
            Console.WriteLine($"App was still logged in from an earlier run as {shown}");
            LoggedInEmail = shown.Length > 0 ? shown : null;
            return LoggedInEmail;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Logged-in session check skipped: {ex.Message}");
            return null;
        }
    }

    public static bool AdoptSessionIfLoggedInAs(string email) =>
        AdoptCurrentSession()?.Equals(email, StringComparison.OrdinalIgnoreCase) == true;

    public static void OpenSettingsOption(SettingsOption option)
    {
        Assert.That(ReturnToHome(), Is.True, "Home screen could not be reached to open settings");
        Home.OpenSettingsFromHome();
        Assert.That(Settings.IsDisplayed(12), Is.True, "Settings screen was not displayed");
        Assert.That(Settings.TapOption(option), Is.True, $"Settings option {option} is not available on {TestHost.Platform}");
    }

    public static ChangePasswordPage OpenChangePassword()
    {
        OpenSettingsOption(SettingsOption.ChangePassword);
        var page = PageFactory.ChangePassword();
        Assert.That(page.IsDisplayed(12), Is.True, "Change password screen was not displayed");
        return page;
    }

    public static ChangeEmailPage OpenChangeEmail()
    {
        OpenSettingsOption(SettingsOption.ChangeEmail);
        var page = PageFactory.ChangeEmail();
        Assert.That(page.IsDisplayed(12), Is.True, "Change email screen was not displayed");
        return page;
    }

    public static DeactivateAccountPage OpenDeactivateAccount()
    {
        OpenSettingsOption(SettingsOption.Deactivate);
        var page = PageFactory.DeactivateAccount();
        Assert.That(page.IsDisplayed(12), Is.True, "Deactivate account screen was not displayed");
        return page;
    }

    public static DeactivateAccountPage OpenDeleteAccount()
    {
        OpenSettingsOption(SettingsOption.Delete);
        var page = PageFactory.DeleteAccount();
        Assert.That(page.IsDisplayed(12), Is.True, "Delete account screen was not displayed");
        return page;
    }

    /// <summary>The logged-in account's email was changed in the app.</summary>
    public static void NoteEmailChanged(string newEmail) => LoggedInEmail = newEmail;

    /// <summary>Taps "Log back in" on the forced-logout notice; returns false when it is not shown.</summary>
    public static bool AcknowledgeForcedLogout()
    {
        if (Detect(out _) != AppScreen.LoggedOutNotice)
        {
            return false;
        }

        TapLogBackIn();
        return true;
    }

    /// <summary>
    /// Registers a new account (Gmail alias) and leaves the app on home, logged in with it.
    /// <paramref name="onSubmitted"/> receives the account once it is confirmed to exist (home reached, directly or via
    /// <see cref="ConfirmCreatedByLogin"/>), before any further check can fail. Ignores the scenario when registration is unavailable
    /// (waiting list on); the stage registration limit is waited out (<see cref="RegistrationGate"/>).
    /// <paramref name="email"/> replaces the Gmail alias when the account needs no email of its own.
    /// </summary>
    public static FreshAccount RegisterFreshAccount(string tag, string password, Action<FreshAccount> onSubmitted, string? email = null)
    {
        var account = new FreshAccount(email ?? FreshEmail(tag), password);
        var (result, message) = RegisterWaitingOutLimits(account.Email, password, "a fresh account");
        result = ConfirmCreatedByLogin(account.Email, password, result);

        Assert.That(result, Is.EqualTo("home"), $"Registration of {account.Email} did not reach home: {result} {message}" +
            (result is "throttled" or "rate_limited" ? " (stage limit still active after waiting and retrying)" : ""));

        // The account exists from here on: hand it over for cleanup before any further check can fail.
        onSubmitted(account);

        Assert.That(WaitForHome(), Is.True, "Home was not displayed after registration");
        LoggedInEmail = account.Email;
        Console.WriteLine($"Fresh account registered: {account.Email}");
        return account;
    }

    /// <summary>
    /// For a registration with a new unique email whose outcome is unclear ("already registered" can only come from an
    /// earlier attempt of the same run made before a relaunch from the "Device not supported" screen; "unknown" /
    /// "relaunched" may have created it): logs in to find out. Returns "home" when the account exists (now logged in on
    /// home), else the original result.
    /// </summary>
    public static string ConfirmCreatedByLogin(string email, string password, string result)
    {
        if (result is not ("already_registered" or "unknown" or "relaunched"))
        {
            return result;
        }

        var exists = TryLogin(email, password, out var detail);
        Console.WriteLine($"Registration of {email} ended '{result}'; login with it: {(exists ? "home (account was created)" : detail)}");
        return exists ? "home" : result;
    }

    /// <summary>Opens the registration screen from wherever the app is (logging out when needed).</summary>
    private static void OpenRegistration(RegistrationPage registration, string email)
    {
        if (TryReach(AppScreen.Welcome))
        {
            Welcome.TapEmailRegistrationIcon();
        }
        else
        {
            EnsureLoginScreen();
            registration.NavigateToRegistrationIfNeeded();
        }

        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 12 && !registration.IsRegistrationScreenVisible(1))
        {
            var src = (FullSource() ?? "").ToLowerInvariant();
            if (src.Contains("enter your postcode") || src.Contains("thank you for your interest"))
            {
                Assert.That(PassWaitingListWithReferral(email), Is.True,
                    "The waiting list form with the referral code did not open the registration form");
                return;
            }
        }

        Assert.That(registration.IsRegistrationScreenVisible(2), Is.True, "Registration screen was not displayed");
    }

    /// <summary>
    /// Waiting list ON (kept ON since 17/12/2026): its form with a valid referral code (SHOPTEST) opens the registration
    /// form with the email and the code filled in (app fix of 17/12/2026; before it the form opened empty and submitting
    /// went back to the waiting list). False when the waiting list form is not shown or registration did not open.
    /// </summary>
    public static bool PassWaitingListWithReferral(string email, string? referral = null)
    {
        var waitingList = PageFactory.WaitingList();
        if (!waitingList.IsWaitingListVisible(2))
        {
            return false;
        }

        waitingList.FillValidForm(email, "SW1A 1AA");
        waitingList.EnterReferralCode(referral ?? TestHost.ReferralCode);
        waitingList.SetConsent(true);
        return SubmitOutlastingWaitlistLimit(t => PageFactory.Registration().IsRegistrationScreenVisible(t), waitingList.TapContinue);
    }

    public const string WaitlistLimitText = "Sorry, something went wrong";

    /// <summary>
    /// Submits the waiting list form (<paramref name="submit"/>; skipped the first time when <paramref name="submitted"/>)
    /// until <paramref name="answered"/> (seconds to wait) is true. The stage backend answers a busy moment with "429 Rate
    /// limit is exceeded" (run rg_I_auth) and ~8-10 submits from one device / IP in a short time with "Sorry, something
    /// went wrong, please try again later" under the form (a limit, not a defect; run fx1_L_auth 01/01/2027: the temporary
    /// email scenarios used it up): both are waited out (the latter 5 min, twice at most) and the form sent again.
    /// </summary>
    public static bool SubmitOutlastingWaitlistLimit(Func<double, bool> answered, Action submit, bool submitted = false, double waitSeconds = 12)
    {
        var limitWaits = 0;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (attempt > 0 || !submitted)
            {
                submit();
            }

            if (answered(waitSeconds))
            {
                return true;
            }

            var source = FullSource() ?? "";
            if (RateLimit.IsShown(source))
            {
                DismissAppAlert();
                RateLimit.WaitOut(source);
                continue;
            }

            if (limitWaits >= 2 || !source.Contains(WaitlistLimitText, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            limitWaits++;
            Console.WriteLine($"Waiting list says \"{WaitlistLimitText}\" (submit limit of this device / IP): waiting 5 min, then submitting again");
            RateLimit.KeepAliveSleep(TimeSpan.FromMinutes(5));
        }

        return false;
    }

    private static void FillRegistration(RegistrationPage registration, string email, string password, string referral)
    {
        registration.ResetForm();
        registration.EnterEmail(email);
        registration.EnterCreatePassword(password);
        registration.EnterConfirmPassword(password);
        if (referral.Length > 0)
        {
            registration.EnterReferralCode(referral);
        }

        registration.SetAgeCheckboxState(true);
    }

    /// <summary>
    /// Submits the registration form once for <paramref name="email"/> and returns the result of
    /// <see cref="WaitForRegistrationResult"/>; any alert is dismissed. "home" means an account was created and is logged in.
    /// <paramref name="referral"/>: null = <see cref="TestHost.ReferralCode"/> (direct registration needs it), "" = none.
    /// </summary>
    public static string TryRegister(string email, string password, out string message, string? referral = null)
    {
        var registration = PageFactory.Registration();
        var result = "";
        message = "";
        // A relaunch from the "Device not supported" screen loses the form: fill it in and submit again.
        for (var attempt = 0; attempt < 2 && (attempt == 0 || result == "relaunched"); attempt++)
        {
            OpenRegistration(registration, email);
            FillRegistration(registration, email, password, referral ?? TestHost.ReferralCode);
            registration.TapContinue();
            result = WaitForRegistrationResult(registration, out message);
        }

        RegistrationGate.NoteAnswered(result);
        if (result == "home")
        {
            WaitForHome();
            LoggedInEmail = email;
        }
        else if (result is not ("unknown" or "relaunched" or "referral_not_found" or "waiting_list"))
        {
            DismissAppAlert();
        }

        return result;
    }

    /// <summary>
    /// Registers <paramref name="email"/> once the stage limits allow it. The limits answer before the email is
    /// checked, so they are waited out instead of giving up: "429 ... Try again in N seconds" -> N seconds,
    /// "Too many requests" (no time given) -> 90s. Returns the last <see cref="TryRegister"/> result.
    /// </summary>
    public static (string Result, string Message) RegisterWaitingOutLimits(string email, string password, string what,
        string? referral = null)
    {
        var result = "";
        var message = "";
        RegistrationGate.WaitUntilOpen($"registering {what}");
        for (var attempt = 1; attempt <= 12; attempt++)
        {
            result = TryRegister(email, password, out message, referral);
            Console.WriteLine($"Registration with {what} {email} (attempt {attempt}) -> {result} '{message}'");
            if (result == "rate_limited")
            {
                RateLimit.WaitOut(message);
            }
            else if (result == "throttled")
            {
                RegistrationGate.WaitAfterThrottled();
            }
            else
            {
                break;
            }
        }

        return (result, message);
    }

    /// <summary>
    /// Waits after submitting registration: "home" (home or tutorial reached), "rate_limited" (429 alert),
    /// "throttled" (Too many requests), "already_registered", "invalid_registration" (no or no valid referral code, not
    /// invited), "referral_not_found" (inline "We couldn't find that referral code", nothing created),
    /// "waiting_list" (the app went back to the waiting list form), "alert" (any other alert) or "unknown".
    /// </summary>
    private static string WaitForRegistrationResult(RegistrationPage registration, out string message)
    {
        message = "";
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 45)
        {
            AcceptSystemAlertsIfPresent(1);
            switch (Detect(out var source))
            {
                case AppScreen.Home:
                case AppScreen.Tutorial:
                    return "home";
                case AppScreen.DeviceNotSupported:
                    RelaunchFromDeviceNotSupported();
                    // The account may already exist: a session that survived the relaunch shows home.
                    return Detect(out _) is AppScreen.Home or AppScreen.Tutorial ? "home" : "relaunched";
                case AppScreen.Alert:
                    message = PageFactory.ChangePassword().VisibleTexts(source);
                    if (RateLimit.IsShown(source))
                    {
                        return "rate_limited";
                    }

                    if (source.Contains("Too many requests", StringComparison.OrdinalIgnoreCase))
                    {
                        return "throttled";
                    }

                    if (source.Contains(InvalidRegistrationText, StringComparison.OrdinalIgnoreCase))
                    {
                        return "invalid_registration";
                    }

                    return registration.IsAlreadyRegisteredAlertVisible() ? "already_registered" : "alert";
                default:
                    if (ReferralNotFound(source))
                    {
                        message = ReferralNotFoundText;
                        return "referral_not_found";
                    }

                    if (IsWaitingListForm(source))
                    {
                        return "waiting_list";
                    }

                    break;
            }

            Thread.Sleep(500);
        }

        return "unknown";
    }

    public const string InvalidRegistrationText = "Invalid registration";

    public const string ReferralNotFoundText = "We couldn\u2019t find that referral code. Please check your code and try again.";

    /// <summary>The referral code message (the app uses a typographic apostrophe; matched without it).</summary>
    public static bool ReferralNotFound(string source) =>
        source.Contains("find that referral code", StringComparison.OrdinalIgnoreCase);

    public static bool IsWaitingListForm(string source) =>
        source.Contains("Enter your postcode", StringComparison.OrdinalIgnoreCase) ||
        source.Contains("currently operating a waiting list", StringComparison.OrdinalIgnoreCase);

    /// <summary>Requests a password reset from the login screen and returns the emailed temporary password.</summary>
    public static string? ResetPasswordViaEmail(string email) =>
        RequestPasswordReset(email) is { } requestedAt ? FetchTemporaryPassword(email, requestedAt) : null;

    /// <summary>
    /// Sends a password reset request from the login screen and returns to the login screen; returns the request time
    /// (for <see cref="FetchTemporaryPassword"/>) or null when the request could not be sent.
    /// </summary>
    public static DateTime? RequestPasswordReset(string email)
    {
        if (!TryReachLoginScreen())
        {
            return null;
        }

        Login.TapForgotPassword();
        var forgot = PageFactory.ForgotPassword();
        if (!forgot.IsForgotPasswordScreenVisible(8))
        {
            return null;
        }

        forgot.EnterEmail(email);
        var requestedAt = DateTime.UtcNow;
        if (!forgot.TapSend())
        {
            return null;
        }

        if (forgot.IsConfirmationAlertVisible())
        {
            forgot.TapGoToLogin();
        }

        return requestedAt;
    }

    /// <summary>The temporary password emailed to <paramref name="email"/> after <paramref name="requestedAt"/>, or null.</summary>
    public static string? FetchTemporaryPassword(string email, DateTime requestedAt)
    {
        if (string.IsNullOrWhiteSpace(TestHost.GmailAddress) || string.IsNullOrWhiteSpace(TestHost.GmailAppPassword))
        {
            return null;
        }

        return GmailReader.FetchTemporaryPassword(
            TestHost.GmailAddress, TestHost.GmailAppPassword, requestedAt, timeoutSeconds: 120, recipient: email);
    }

    /// <summary>
    /// Deletes a fresh account. Logs in with the tracked password; if that fails (e.g. the login field
    /// strips characters) falls back to a forgot-password temporary password.
    /// </summary>
    public static bool DeleteAccount(FreshAccount account, out string detail)
    {
        detail = "";
        try
        {
            if (LoggedInEmail != account.Email || !ReturnToHome())
            {
                if (!TryLogin(account.Email, account.Password, out var loginDetail))
                {
                    var temp = ResetPasswordViaEmail(account.Email);
                    if (temp is null || !TryLogin(account.Email, temp, out loginDetail))
                    {
                        detail = $"could not log in to delete it: {loginDetail}";
                        return false;
                    }

                    account.Password = temp;
                }
            }

            if (!ReturnToHome())
            {
                detail = "home screen could not be reached";
                return false;
            }

            Home.OpenSettingsFromHome();
            if (Home.DeleteAccountFromSettings(account.Password))
            {
                LoggedInEmail = null;
                return true;
            }

            // The delete screen may not accept a password the app accepted elsewhere (seen with leading/
            // trailing spaces): retry with a forgot-password temporary password.
            var temporary = ResetPasswordViaEmail(account.Email);
            if (temporary is null || !TryLogin(account.Email, temporary, out var tempDetail))
            {
                detail = $"delete account flow did not complete with the account password; temporary password fallback failed";
                return false;
            }

            account.Password = temporary;
            if (!ReturnToHome())
            {
                detail = "home screen could not be reached";
                return false;
            }

            Home.OpenSettingsFromHome();
            if (!Home.DeleteAccountFromSettings(temporary))
            {
                detail = "delete account flow did not complete, also not with a temporary password";
                return false;
            }

            Console.WriteLine($"Account {account.Email} deleted only with a temporary password (delete did not accept the account password)");
            LoggedInEmail = null;
            return true;
        }
        catch (Exception ex)
        {
            detail = ex.Message;
            return false;
        }
    }
}
