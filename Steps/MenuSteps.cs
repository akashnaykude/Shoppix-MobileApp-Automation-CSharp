using NUnit.Framework;
using OpenQA.Selenium;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>
/// Hamburger menu steps: menu screen and toggles (this file), FAQ / Tutorials / Terms / Privacy (MenuSteps.Pages.cs)
/// and known defects (MenuSteps.KnownDefects.cs). Checks are recorded (<see cref="SoftChecks"/>) and the last step of a
/// scenario reports them.
/// </summary>
[Binding]
[Scope(Feature = "Hamburger menu")]
public sealed partial class MenuSteps
{
    private static readonly MenuToggle[] Toggles = { MenuToggle.AppNotifications, MenuToggle.SendReceiptViaWifi };

    private readonly SoftChecks _checks;

    // Toggle states before the scenario switched them, and the states they were switched to.
    private readonly Dictionary<MenuToggle, bool> _originalToggles = new();
    private readonly Dictionary<MenuToggle, bool> _switchedToggles = new();
    private bool _togglesRestored;
    private string _toggleContext = "";
    private (string Email, string Password) _account;

    public MenuSteps(SoftChecks checks) => _checks = checks;

    /// <summary>The account the menu is opened with when a check has to reopen it (Sanity runs with its own accounts).</summary>
    internal void UseAccount(string email, string password) => _account = (email, password);

    private static MenuPage Menu => PageFactory.Menu();

    private static HomePage Home => PageFactory.Home();

    private static string Label(MenuToggle toggle) => MenuPage.ToggleLabel[toggle];

    private static string OnOff(bool? on) => on switch { true => "on", false => "off", null => "no toggle" };

    /// <summary>Stops the scenario when <paramref name="passed"/> is false; the message (with evidence) is only built then.</summary>
    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    /// <summary>
    /// The logged-in account: the kept fresh account while it is logged in (no account switch), else the .env account.
    /// </summary>
    /// <summary>
    /// The .env account: a newly registered account lists only 7 How-To guides (no Passive / Shoppix challenge), so the
    /// menu checks never reuse the fresh account a Settings scenario may have left logged in.
    /// </summary>
    private static (string Email, string Password) SessionAccount()
    {
        Assert.That(string.IsNullOrEmpty(TestHost.Email) || string.IsNullOrEmpty(TestHost.Password), Is.False,
            "Missing SHOPPIX_LOGIN_EMAIL / SHOPPIX_LOGIN_PASSWORD in .env");
        return (TestHost.Email, TestHost.Password);
    }

    private void OpenMenu()
    {
        AccountFlows.EnsureLoggedInAs(_account.Email, _account.Password);
        Assert.That(AccountFlows.ReturnToHome(), Is.True, "Home screen could not be reached to open the menu");
        Home.OpenMenuFromHome();
        Require(Menu.IsDisplayed(12), () => $"Menu was not displayed (evidence {Menu.SaveEvidence("menu")})");
    }

    /// <summary>Back on the menu; when not, records it with evidence and opens the menu so the next check can run.</summary>
    private void CheckBackOnMenu(string context)
    {
        if (Menu.IsDisplayed(8))
        {
            return;
        }

        _checks.Fail($"{context}: the menu was not displayed (evidence {Menu.SaveEvidence("menu_not_back")})");
        OpenMenu();
    }

    // ---------- Preconditions ----------

    [Given("user is logged in and on the menu")]
    public void GivenOnMenu()
    {
        _account = SessionAccount();
        if (string.Equals(AccountFlows.LoggedInEmail, _account.Email, StringComparison.OrdinalIgnoreCase) && Menu.IsDisplayed(1))
        {
            return;
        }

        OpenMenu();
    }

    // ---------- Menu screen ----------

    [Then("menu should show every option and toggle in order with their descriptions")]
    public void ThenMenuContent()
    {
        var page = Menu;
        var order = page.ItemOrder();
        _checks.Check(order.SequenceEqual(MenuPage.ExpectedItems), () =>
            $"Menu rows are not shown in order: expected '{string.Join(" | ", MenuPage.ExpectedItems)}', shown " +
            $"'{string.Join(" | ", order)}' (evidence {page.SaveEvidence("menu_rows")})");

        var missing = page.MissingToggleDescriptions();
        _checks.Check(missing.Count == 0, () => "Toggle descriptions not shown: " + string.Join(" | ", missing));
        foreach (var toggle in Toggles)
        {
            _checks.Check(page.IsOn(toggle) is not null, $"{Label(toggle)} toggle is not shown");
        }
    }

    [Then("app version should be shown below Sign Out")]
    public void ThenAppVersion()
    {
        var page = Menu;
        var version = page.VersionText();
        var match = MenuPage.VersionPattern.Match(version);
        _checks.Check(match.Success, () =>
            $"App version '{version}' does not read 'Shoppix: <version> (<build>) - <environment>' (evidence {page.SaveEvidence("menu_version")})");

        var profile = Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } p ? p : "stage";
        if (match.Success && profile.StartsWith("stage", StringComparison.OrdinalIgnoreCase))
        {
            _checks.Check(match.Groups[2].Value == "Stage", $"App version shows the environment '{match.Groups[2].Value}' instead of 'Stage'");
        }

        _checks.Check(page.IsVersionBelowSignOut(), () => $"App version is not shown below Sign Out (evidence {page.SaveEvidence("menu_version_position")})");
    }

    [Then("menu back should return to home and the menu should open again")]
    public void ThenMenuBackToHome()
    {
        Menu.TapBack();
        _checks.Check(Home.IsHomeHeaderVisible(10), () => $"Menu back did not return to home (evidence {Menu.SaveEvidence("menu_back")})");
        OpenMenu();
    }

    [Then("Android back from the menu should return to home")]
    public void ThenAndroidBackFromMenu()
    {
        if (TestHost.Platform == MobilePlatform.Android)
        {
            SafeBack();
            _checks.Check(Home.IsHomeHeaderVisible(10), () => $"Android back from the menu did not return to home (evidence {Menu.SaveEvidence("menu_android_back")})");
        }

        _checks.AssertAll();
    }

    [When("app is sent to background")]
    public void WhenAppBackground() => SendAppToBackground();

    [When("app is brought to foreground")]
    public void WhenAppForeground() => ResumeAppFromRecents();

    [Then("menu should be displayed")]
    public void ThenMenuDisplayed() => CheckBackOnMenu("After background and resume");

    /// <summary>A double tap opens FAQ once: one back returns to the menu.</summary>
    [Then("a double tap on FAQ should open it only once")]
    public void ThenDoubleTapOpensOnce()
    {
        Menu.DoubleTap("FAQ");
        var faq = PageFactory.Faq();
        if (!faq.IsDisplayed(10))
        {
            _checks.Fail($"A double tap on FAQ did not open FAQ (evidence {Menu.SaveEvidence("menu_double_tap")})");
            CheckBackOnMenu("Double tap on FAQ");
            _checks.AssertAll();
            return;
        }

        faq.TapBack();
        CheckBackOnMenu("One back after a double tap on FAQ (FAQ opened twice?)");
        _checks.AssertAll();
    }

    // ---------- Toggles ----------

    [When("user switches both menu toggles")]
    public void WhenSwitchToggles()
    {
        _toggleContext = "After switching";
        foreach (var toggle in Toggles)
        {
            ToggleSwitch result;
            bool before;
            try
            {
                (result, before) = Menu.Switch(toggle);
            }
            catch (NoSuchElementException)
            {
                Assert.Fail($"{Label(toggle)} toggle is not shown (evidence {Menu.SaveEvidence("menu_toggle")})");
                return;
            }

            _originalToggles[toggle] = before;
            if (result == ToggleSwitch.PermissionDialog)
            {
                // iOS with notifications refused: after the notifications_denied scenario, or on BrowserStack, whose
                // re-signing removes the app's push notification entitlement (App Notifications stays off after "Allow").
                // This toggle is checked manually on a real iPhone; the other toggle is still checked.
                Menu.CancelNotificationPermissionDialog();
                var message = $"{Label(toggle)}: Shoppix notifications are not available on this phone, so switching it on " +
                              "asks for the phone settings; this toggle is not checked further in this scenario";
                if (TestHost.Platform == MobilePlatform.Ios)
                {
                    Console.WriteLine("iOS: " + message);
                }
                else
                {
                    Assert.Warn(message);
                }

                continue;
            }

            _checks.Check(result == ToggleSwitch.Switched, () =>
                $"{Label(toggle)}: tapping it did not switch it (still {OnOff(before)}; evidence {Menu.SaveEvidence("menu_toggle_tap")})");
            if (toggle == MenuToggle.AppNotifications && !before && TestHost.Platform == MobilePlatform.Ios && ReceiptFiles.IsCloud)
            {
                // BrowserStack re-signs the iOS app without the push entitlement: App Notifications switched on falls back
                // to off once the menu is left (runs rg_I_menu, fx1_I_menu 01/01/2027). Its switch is checked above; its
                // kept state is checked on a real iPhone / Android.
                Console.WriteLine("iOS BrowserStack: App Notifications switched on; its kept state is not checked (no push entitlement)");
                continue;
            }

            _switchedToggles[toggle] = !before;
        }
    }

    [Then("both menu toggles should show the changed state")]
    public void ThenTogglesChanged() => CheckToggles(_switchedToggles, "changed");

    [Then("both menu toggles should show their original state")]
    public void ThenTogglesOriginal()
    {
        CheckToggles(_originalToggles.Where(t => _switchedToggles.ContainsKey(t.Key)).ToDictionary(t => t.Key, t => t.Value), "original");
        _checks.AssertAll();
    }

    private void CheckToggles(Dictionary<MenuToggle, bool> expected, string state)
    {
        foreach (var (toggle, on) in expected)
        {
            var shown = Menu.IsOn(toggle);
            _checks.Check(shown == on, () =>
                $"{_toggleContext}: {Label(toggle)} is {OnOff(shown)} instead of its {state} state {OnOff(on)} " +
                $"(evidence {Menu.SaveEvidence("menu_toggle_state")})");
        }
    }

    [When("user goes home and opens the menu again")]
    public void WhenHomeAndMenuAgain()
    {
        _toggleContext = "After going home and opening the menu again";
        Menu.TapBack();
        Assert.That(Home.IsHomeHeaderVisible(10), Is.True, "Menu back did not return to home");
        Home.OpenMenuFromHome();
        Assert.That(Menu.IsDisplayed(12), Is.True, "Menu was not displayed");
    }

    [When("app is relaunched and the menu is opened")]
    public void WhenRelaunchAndMenu()
    {
        _toggleContext = "After relaunching the app";
        SoftRelaunchApp();
        Assert.That(AccountFlows.ReturnToHome(), Is.True, "Home was not displayed after relaunching the app (logged out?)");
        Home.OpenMenuFromHome();
        Assert.That(Menu.IsDisplayed(12), Is.True, "Menu was not displayed");
    }

    [When("user signs out, logs in again and opens the menu")]
    public void WhenSignOutAndLogin()
    {
        _toggleContext = "After signing out and logging in again";
        Assert.That(AccountFlows.ReturnToHome(), Is.True, "Home screen could not be reached to sign out");
        Home.LogoutFromMenu();
        Assert.That(AccountFlows.WaitForLoggedOutScreen(20), Is.True, "Sign Out did not log out");
        AccountFlows.LoginAs(_account.Email, _account.Password);
        OpenMenu();
    }

    [When("user switches both menu toggles back")]
    public void WhenSwitchTogglesBack()
    {
        _toggleContext = "After switching back";
        RestoreToggles();
    }

    private void RestoreToggles()
    {
        foreach (var toggle in _switchedToggles.Keys)
        {
            if (Menu.IsOn(toggle) is { } on && on != _originalToggles[toggle] &&
                Menu.Switch(toggle).Result == ToggleSwitch.PermissionDialog)
            {
                Menu.CancelNotificationPermissionDialog();
            }
        }

        _togglesRestored = true;
    }

    /// <summary>A scenario that stopped after switching the toggles still puts them back.</summary>
    [AfterScenario]
    public void RestoreTogglesAfterFailure()
    {
        if (_switchedToggles.Count == 0 || _togglesRestored)
        {
            return;
        }

        try
        {
            if (!Menu.IsDisplayed(2))
            {
                OpenMenu();
            }

            RestoreToggles();
            Console.WriteLine("Menu toggles switched back to their original state after the scenario stopped");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"WARNING: menu toggles could not be switched back ({ex.Message.Split('\n')[0]}); " +
                              $"original: {string.Join(", ", _originalToggles.Select(t => $"{Label(t.Key)} {OnOff(t.Value)}"))}");
        }
    }

    // ---------- Notification permission refused by the phone ----------

    /// <summary>
    /// iOS asks for notifications only on the first login after the app is installed, and BrowserStack blocks the
    /// Settings app: a logged-out app is logged in with the prompt refused. Skipped when notifications are allowed.
    /// </summary>
    [Given("iOS notifications are refused for Shoppix and user is on the menu")]
    public void GivenIosNotificationsRefused()
    {
        if (TestHost.Platform != MobilePlatform.Ios)
        {
            Assert.Ignore("iOS only: refusing notifications is checked on iOS");
        }

        _account = SessionAccount();
        if (!AccountFlows.ReturnToHome())
        {
            DenyIosNotificationPrompt = true;
            try
            {
                AccountFlows.LoginAs(_account.Email, _account.Password);
            }
            finally
            {
                DenyIosNotificationPrompt = false;
            }
        }

        Home.OpenMenuFromHome();
        Assert.That(Menu.IsDisplayed(12), Is.True, "Menu was not displayed");

        // Notifications allowed by iOS: switching on works without the dialog (switched back, scenario skipped).
        var notifications = Menu.IsOn(MenuToggle.AppNotifications);
        Require(notifications is not null, () => $"App Notifications toggle is not shown (evidence {Menu.SaveEvidence("menu_toggle")})");
        if (notifications == false)
        {
            var result = Menu.Switch(MenuToggle.AppNotifications).Result;
            if (result == ToggleSwitch.PermissionDialog)
            {
                Menu.CancelNotificationPermissionDialog();
                return;
            }

            if (result == ToggleSwitch.Switched)
            {
                Menu.Switch(MenuToggle.AppNotifications);
            }
        }

        Assert.Ignore("iOS allows Shoppix notifications in this app install (its permission prompt was already answered): run " +
                      "this scenario alone on a new BrowserStack session: dotnet test --filter \"TestCategory=notifications_denied\"");
    }

    /// <summary>Android: needs Shoppix notifications blocked in the phone settings (skipped otherwise).</summary>
    [Given("Android notifications are blocked for Shoppix and user is on the menu")]
    public void GivenAndroidNotificationsBlocked()
    {
        if (TestHost.Platform != MobilePlatform.Android)
        {
            Assert.Ignore("Android only");
        }

        GivenOnMenu();
        var denied = Driver.ExecuteScript("mobile: getPermissions", new Dictionary<string, object>
        {
            ["type"] = "denied",
            ["appPackage"] = TestHost.AppPackage,
        }) as IEnumerable<object>;
        if (denied?.Any(p => p?.ToString() == "android.permission.POST_NOTIFICATIONS") != true)
        {
            Assert.Ignore("Shoppix notifications are allowed on this phone: block them in the phone settings and run again");
        }
    }

    [Then("App Notifications toggle should be off")]
    public void ThenAppNotificationsOff()
    {
        var shown = Menu.IsOn(MenuToggle.AppNotifications);
        _checks.Check(shown == false, () =>
            $"App Notifications is {OnOff(shown)} although the phone refuses Shoppix notifications (evidence {Menu.SaveEvidence("menu_notifications")})");
        _checks.AssertAll();
    }

    [When("user switches App Notifications on")]
    public void WhenSwitchAppNotificationsOn() => Menu.Tap(MenuToggle.AppNotifications);

    [Then("notification permission dialog should offer Open Settings and Cancel")]
    public void ThenIosPermissionDialog()
    {
        if (!Menu.IsNotificationPermissionDialogShown(6))
        {
            _checks.Fail($"Switching App Notifications on did not show 'Settings permissions needed' (evidence {Menu.SaveEvidence("menu_permission_dialog")})");
            return;
        }

        var missing = Menu.MissingNotificationDialogButtons();
        _checks.Check(missing.Count == 0, "The notification permission dialog has no " + string.Join(" / ", missing));
    }

    [Then("Android notification permission dialog should be shown")]
    public void ThenAndroidPermissionDialog() =>
        _checks.Check(Menu.IsNotificationPermissionDialogShown(6), () =>
            $"Switching App Notifications on did not ask for the notification permission (evidence {Menu.SaveEvidence("menu_permission_dialog")})");

    /// <summary>Cancels the dialog; without a dialog (Android defect) a toggle that went on is switched off again.</summary>
    [When("user cancels the notification permission dialog")]
    public void WhenCancelPermissionDialog()
    {
        if (Menu.IsNotificationPermissionDialogShown(1))
        {
            Menu.CancelNotificationPermissionDialog();
            return;
        }

        if (Menu.IsOn(MenuToggle.AppNotifications) == true)
        {
            Menu.Switch(MenuToggle.AppNotifications);
        }
    }
}
