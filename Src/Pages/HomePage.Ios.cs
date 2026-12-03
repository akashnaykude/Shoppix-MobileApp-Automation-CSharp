using System;
using System.Collections.Generic;
using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS locators for the Home / post-login screens, authored from a post-login
/// discovery. The post-login tutorial ("We are Shoppix!") must be skipped first.
/// </summary>
public sealed class HomePageIos : HomePage
{
    public HomePageIos(AppiumDriver driver) : base(driver)
    {
    }

    // Native NSPredicate locators are evaluated inside XCUITest, whereas XPath serialises the whole
    // UI tree on every lookup, which is very slow on BrowserStack (especially at snapshotMaxDepth 60).
    private const string MenuButtonPredicate =
        "type == 'XCUIElementTypeButton' AND (name == 'Menu' OR label == 'Menu' OR name == 'line.3.horizontal')";

    protected override By HomeHeader => new ByIosNSPredicate(MenuButtonPredicate);

    protected override By MenuSettings => new ByIosNSPredicate(MenuButtonPredicate);

    protected override By TutorialSkip => AppiumBy.AccessibilityId("Skip");

    protected override By TutorialTitle => new ByIosNSPredicate(
        "type == 'XCUIElementTypeStaticText' AND name CONTAINS 'We are Shoppix'");

    protected override By SignOutRow => AppiumBy.XPath("//*[@name='Sign Out' or @label='Sign Out' or @name='Sign out' or @label='Sign out']");

    protected override By SignOutConfirmText => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[contains(@name,'sign out') or contains(@name,'sure')]");

    protected override By SignOutYes => AppiumBy.XPath("//XCUIElementTypeButton[@name='Yes']");

    // Delete-account cleanup flow (Menu -> Settings -> Delete Account). Authored from
    // the Android labels; iOS exposes them as name/label on buttons/cells.
    protected override By SettingsRow => new ByIosNSPredicate("name == 'Settings' OR label == 'Settings'");

    protected override By DeleteAccountPasswordInput => new ByIosNSPredicate(
        "type IN {'XCUIElementTypeSecureTextField', 'XCUIElementTypeTextField'}");

    // Confirmation page: the red "Delete my account" button.
    protected override By DeleteMyAccountCta => new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND (name == 'Delete my account' OR label == 'Delete my account')");

    // Final in-app confirmation dialog: the "Delete" button ("Cancel" is the other option).
    protected override By DeleteConfirmCta => new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND (name == 'Delete' OR label == 'Delete')");

    protected override By DeletePasswordContinueCta => new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND (name == 'Continue' OR label == 'Continue')");

    // The real red "Delete account" button (not exposed by the current build; see TapDeleteAccountRowUntilNavigated).
    private static readonly By RealDeleteAccountButton = new ByIosNSPredicate(
        "name == 'delete_account_button' OR label ==[c] 'Delete account' OR name ==[c] 'Delete account'");

    // Logged-out landing screen reached after the account is deleted.
    private static readonly By WelcomeMarker = new ByIosNSPredicate(
        "label CONTAINS[c] 'Login as existing user' OR name CONTAINS[c] 'Login as existing user' OR " +
        "label CONTAINS[c] 'Get started' OR name CONTAINS[c] 'Get started' OR " +
        "label CONTAINS[c] 'Welcome back' OR name CONTAINS[c] 'Welcome back'");

    // Taps the red "Delete account" button on the Settings page to open the delete flow.
    // Navigation is confirmed by the password page appearing (or the Settings "Change email" row vanishing).
    private bool TapDeleteAccountRowUntilNavigated()
    {
        var settingsMarker = new ByIosNSPredicate("name ==[c] 'Change email' OR label ==[c] 'Change email'");
        bool Navigated() => Present(DeleteAccountPasswordInput) || Present(DeletePasswordContinueCta) || !Present(settingsMarker);

        // The visible Settings screen (red "Delete account" button) is not exposed in the XCUITest
        // tree, even at snapshotMaxDepth 60: the tree only holds a hidden legacy table whose
        // "Delete My Account" cell lies below the real button, so tapping it hits empty space.
        // Use the real button if a future build exposes it; otherwise tap its fixed visual position
        // (centred, ~57% down the screen), which is what currently opens the delete flow.
        var realButton = RealDeleteAccountButton;
        if (Present(realButton))
        {
            try { Find(realButton, 2).Click(); } catch { /* best-effort */ }
            if (WaitFor(Navigated, 3)) { return true; }
        }

        try
        {
            var window = Driver.Manage().Window.Size;
            TapXy(window.Width / 2, (int)(window.Height * 0.5685));
        }
        catch { /* best-effort */ }
        if (WaitFor(Navigated, 4)) { return true; }

        return false;
    }

    private bool WaitFor(Func<bool> condition, double timeout)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            if (condition())
            {
                return true;
            }

            System.Threading.Thread.Sleep(300);
        }

        return false;
    }

    // Explicit iOS delete-account sequence (matches the 4-screen flow):
    // Settings "Delete account" (red button) -> password page: enter signup password + Continue ->
    // confirmation page: "Delete my account" (red button) -> in-app dialog "Are you sure..." ->
    // "Delete". Deletion logs the user out back to the welcome screen.
    public override bool DeleteAccountFromSettings(string password)
    {
        SetSnapshotMaxDepth(60);
        try
        {
            return DeleteAccountFromSettingsCore(password);
        }
        finally
        {
            SetSnapshotMaxDepth(30);
        }
    }

    private void SetSnapshotMaxDepth(int depth)
    {
        try
        {
            if (Driver is OpenQA.Selenium.Appium.iOS.Interfaces.IHasSettings settings)
            {
                settings.SetSetting("snapshotMaxDepth", depth);
            }
        }
        catch
        {
            // best-effort
        }
    }

    private bool DeleteAccountFromSettingsCore(string password)
    {
        if (!TapDeleteAccountRowUntilNavigated())
        {
            return false;
        }

        // Enter the password used at sign-up.
        AppiumElement field;
        try
        {
            field = Find(DeleteAccountPasswordInput, 12);
        }
        catch
        {
            return false;
        }

        // XCUITest text entry can silently drop; a secure field's value is one bullet per
        // character, so verify the length and retry.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                if (attempt > 0)
                {
                    field = Find(DeleteAccountPasswordInput, 3);
                }

                field.Click();
                field.Clear();
                field.SendKeys(password);
                var value = field.GetAttribute("value") ?? string.Empty;
                if (value.Length == password.Length)
                {
                    break;
                }
            }
            catch
            {
                // retry
            }
        }

        DismissKeyboardIfNeeded();
        try { if (Driver.IsKeyboardShown()) { TapXy(200, 150); } } catch { /* best-effort */ }

        // Continue. The password keyboard's "done" key (pressed by DismissKeyboardIfNeeded) already
        // submits this page, so only tap Continue while the confirmation page has not appeared.
        var sw = Stopwatch.StartNew();
        var lastContinueTap = -10.0;
        while (sw.Elapsed.TotalSeconds < 12 && !Present(DeleteMyAccountCta))
        {
            if (sw.Elapsed.TotalSeconds - lastContinueTap > 3)
            {
                try
                {
                    var continueButtons = Driver.FindElements(DeletePasswordContinueCta);
                    if (continueButtons.Count > 0)
                    {
                        continueButtons[0].Click();
                        lastContinueTap = sw.Elapsed.TotalSeconds;
                        continue;
                    }
                }
                catch
                {
                    // retry
                }
            }

            System.Threading.Thread.Sleep(300);
        }

        // Confirmation page "Delete my account" -> "Are you sure..." -> "Delete".
        IosTapButton(DeleteMyAccountCta, 5);
        IosAcceptDeleteAlert();

        // Deletion logs the user out back to Welcome.
        return WaitFor(() => Present(WelcomeMarker), 30);
    }

    private void IosTapButton(By locator, double timeout)
    {
        try
        {
            FindClickable(locator, timeout).Click();
        }
        catch
        {
            try
            {
                var element = Find(locator, 2);
                var loc = element.Location;
                var size = element.Size;
                TapXy(loc.X + (size.Width / 2), loc.Y + (size.Height / 2));
            }
            catch
            {
                // best-effort
            }
        }
    }

    private void IosAcceptDeleteAlert()
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 12)
        {
            // The "Are you sure..." dialog is an in-app view (the native alert API returns 404),
            // so tap its "Delete" button first and only fall back to the alert API.
            try
            {
                var buttons = Driver.FindElements(DeleteConfirmCta);
                if (buttons.Count > 0)
                {
                    buttons[0].Click();
                    return;
                }
            }
            catch
            {
                // retry
            }

            try
            {
                Driver.ExecuteScript("mobile: alert", new Dictionary<string, object>
                {
                    ["action"] = "accept",
                    ["buttonLabel"] = "Delete",
                });
                return;
            }
            catch
            {
                // not shown yet
            }

            System.Threading.Thread.Sleep(300);
        }
    }
}
