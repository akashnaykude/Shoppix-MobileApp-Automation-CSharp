using System;
using System.Collections.Generic;
using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Interactions;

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

    protected override By HomeHeader => AppiumBy.XPath("//XCUIElementTypeButton[@name='Menu' or @label='Menu' or @name='line.3.horizontal']");

    protected override By MenuSettings => AppiumBy.XPath("//XCUIElementTypeButton[@name='Menu' or @label='Menu' or @name='line.3.horizontal']");

    protected override By TutorialSkip => AppiumBy.AccessibilityId("Skip");

    protected override By TutorialTitle => AppiumBy.XPath("//XCUIElementTypeStaticText[contains(@name,'We are Shoppix')]");

    protected override By SignOutRow => AppiumBy.XPath("//*[@name='Sign Out' or @label='Sign Out' or @name='Sign out' or @label='Sign out']");

    protected override By SignOutConfirmText => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[contains(@name,'sign out') or contains(@name,'sure')]");

    protected override By SignOutYes => AppiumBy.XPath("//XCUIElementTypeButton[@name='Yes']");

    // Delete-account cleanup flow (Menu -> Settings -> Delete Account). Authored from
    // the Android labels; iOS exposes them as name/label on buttons/cells.
    protected override By SettingsRow => AppiumBy.XPath(
        "//*[@name='Settings' or @label='Settings']");

    // Settings entry point: the red "Delete account" button. NOTE: on the current build its
    // accessibility name is actually "Delete My Account" (a StaticText), distinct from the
    // "Deactivate My Account" row above it. Also matches the accessible identifier the dev is
    // adding (delete_account_button) and a future "Delete account" button name.
    protected override By DeleteAccountRow => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='delete_account_button'] | " +
        "//*[@name='delete_account_button'] | " +
        "//XCUIElementTypeButton[@name='Delete account' or @label='Delete account'] | " +
        "//*[@name='Delete My Account' or @label='Delete My Account']");

    protected override By DeleteAccountPasswordInput => AppiumBy.XPath(
        "//XCUIElementTypeSecureTextField | //XCUIElementTypeTextField");

    // Confirmation page: the red "Delete my account" button.
    protected override By DeleteMyAccountCta => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='Delete my account' or @label='Delete my account']");

    // Final in-app confirmation dialog: the "Delete" button ("Cancel" is the other option).
    protected override By DeleteConfirmCta => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='Delete' or @label='Delete']");

    protected override By DeletePasswordContinueCta => AppiumBy.XPath(
        "//XCUIElementTypeButton[@name='Continue' or @label='Continue']");

    // iOS settings rows are StaticText inside a Cell and did not navigate via WebDriver
    // .Click() or 'mobile: tap'. A W3C touch pointer moved to the element's own centre
    // (down -> pause -> up) most faithfully simulates a real finger tap.
    protected override void TapSettingsRow(By locator)
    {
        var element = Find(locator, 8);
        W3cTapElement(element);
    }

    private void W3cTapElement(AppiumElement element, int holdMs = 120)
    {
        try
        {
            var finger = new PointerInputDevice(PointerKind.Touch, "finger");
            var seq = new ActionSequence(finger);
            seq.AddAction(finger.CreatePointerMove(element, 0, 0, TimeSpan.FromMilliseconds(50)));
            seq.AddAction(finger.CreatePointerDown(MouseButton.Left));
            seq.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(holdMs)));
            seq.AddAction(finger.CreatePointerUp(MouseButton.Left));
            Driver.PerformActions(new List<ActionSequence> { seq });
        }
        catch
        {
            try
            {
                var loc = element.Location;
                var size = element.Size;
                TapXy(loc.X + (size.Width / 2), loc.Y + (size.Height / 2));
            }
            catch
            {
                try { element.Click(); } catch { /* best-effort */ }
            }
        }
    }

    // Taps the red "Delete account" button on the Settings page to open the delete flow
    // (password page). Prefers the accessible identifier the dev added (delete_account_button /
    // .isButton); falls back to the button's text, its W3C centre and a coordinate tap. Navigation
    // is confirmed by the password field appearing (or the Settings "Change email" row vanishing).
    private bool TapDeleteAccountRowUntilNavigated()
    {
        var settingsMarker = AppiumBy.XPath(
            "//*[@name='Change email' or @label='Change email' or @name='Change Email' or @label='Change Email']");
        bool Navigated() => Present(DeleteAccountPasswordInput) || !Present(settingsMarker);

        var entryLocator = AppiumBy.XPath(
            "//XCUIElementTypeButton[@name='delete_account_button'] | " +
            "//*[@name='delete_account_button'] | " +
            "//XCUIElementTypeButton[@name='Delete account' or @label='Delete account'] | " +
            "//*[@name='Delete My Account' or @label='Delete My Account']");

        // The enclosing cell is the full-width visual red button; its centre is where a real
        // finger/mouse tap lands (the text element sits left-aligned in the tree).
        var cellLocator = AppiumBy.XPath(
            "//XCUIElementTypeCell[.//*[@name='Delete My Account' or @label='Delete My Account' " +
            "or @name='Delete account' or @label='Delete account' or @name='delete_account_button']]");

        // The full-width hittable XCUIElementTypeOther wrapper inside the delete cell. On some
        // builds this container (not the StaticText or the Cell) carries the SwiftUI tap handler,
        // so activating it directly can fire the row where other targets do not.
        var wrapperLocator = AppiumBy.XPath(
            "(//XCUIElementTypeCell[.//*[@name='Delete My Account' or @label='Delete My Account' " +
            "or @name='Delete account' or @label='Delete account' or @name='delete_account_button']]" +
            "//XCUIElementTypeOther)[1]");

        for (var round = 0; round < 2; round++)
        {
            // Activate the full-width Other wrapper directly (element tap + coordinate tap at its
            // own centre). This is the container the accessibility inspector reports as hittable.
            try { Find(wrapperLocator, 4).Click(); } catch { /* best-effort */ }
            if (WaitFor(Navigated, 2)) { return true; }

            try
            {
                var wrapper = Find(wrapperLocator, 3);
                var loc = wrapper.Location;
                var size = wrapper.Size;
                TapXy(loc.X + (size.Width / 2), loc.Y + (size.Height / 2));
            }
            catch { /* best-effort */ }
            if (WaitFor(Navigated, 2)) { return true; }

            // Direct accessibility activation on the enclosing table cell (XCUIElement.tap on the
            // cell, not a raw coordinate HID tap). On SwiftUI List rows this can fire the cell's
            // selection handler even when the inner StaticText ignores synthetic coordinate taps.
            try { Find(cellLocator, 4).Click(); } catch { /* best-effort */ }
            if (WaitFor(Navigated, 2)) { return true; }

            try { Find(entryLocator, 4).Click(); } catch { /* best-effort */ }
            if (WaitFor(Navigated, 2)) { return true; }

            try { W3cTapElement(Find(entryLocator, 3)); } catch { /* best-effort */ }
            if (WaitFor(Navigated, 2)) { return true; }

            // Coordinate tap at the text element's own centre.
            try
            {
                var el = Find(entryLocator, 3);
                var loc = el.Location;
                var size = el.Size;
                TapXy(loc.X + (size.Width / 2), loc.Y + (size.Height / 2));
            }
            catch { /* best-effort */ }
            if (WaitFor(Navigated, 2)) { return true; }

            // Coordinate tap at the full-width cell centre (the visual button centre).
            try
            {
                var cell = Find(cellLocator, 3);
                var loc = cell.Location;
                var size = cell.Size;
                TapXy(loc.X + (size.Width / 2), loc.Y + (size.Height / 2));
            }
            catch { /* best-effort */ }
            if (WaitFor(Navigated, 2)) { return true; }

            // W3C long-press at the cell centre (a longer, more deliberate touch).
            try
            {
                var cell = Find(cellLocator, 3);
                W3cTapElement(cell, holdMs: 220);
            }
            catch { /* best-effort */ }
            if (WaitFor(Navigated, 2)) { return true; }
        }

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
        ScrollToText("Delete");
        if (!TapDeleteAccountRowUntilNavigated())
        {
            return false;
        }

        // Enter the password used at sign-up.
        AppiumElement? field = null;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 12 && field is null)
        {
            if (Present(DeleteAccountPasswordInput))
            {
                try { field = Find(DeleteAccountPasswordInput, 3); } catch { field = null; }
            }
            else
            {
                System.Threading.Thread.Sleep(400);
            }
        }

        if (field is null)
        {
            return false;
        }

        try
        {
            field.Click();
            field.Clear();
            field.SendKeys(password);
        }
        catch
        {
            // best-effort entry
        }

        DismissKeyboardIfNeeded();

        // Continue.
        IosTapButton(DeletePasswordContinueCta, 8);

        // "Delete my account" button.
        var sw2 = Stopwatch.StartNew();
        while (sw2.Elapsed.TotalSeconds < 12)
        {
            if (Present(DeleteMyAccountCta))
            {
                IosTapButton(DeleteMyAccountCta, 5);
                break;
            }

            System.Threading.Thread.Sleep(400);
        }

        // Confirmation alert -> "Delete".
        IosAcceptDeleteAlert();

        // Deletion logs the user out back to Welcome.
        var sw3 = Stopwatch.StartNew();
        while (sw3.Elapsed.TotalSeconds < 30)
        {
            var src = PageSourceLower();
            if (src.Contains("login as existing user") || src.Contains("get started") || src.Contains("welcome back"))
            {
                return true;
            }

            System.Threading.Thread.Sleep(500);
        }

        return false;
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
        for (var i = 0; i < 4; i++)
        {
            var deleteBtn = AppiumBy.XPath("//XCUIElementTypeButton[@name='Delete' or @label='Delete']");
            if (Present(deleteBtn))
            {
                try
                {
                    Find(deleteBtn, 3).Click();
                    return;
                }
                catch
                {
                    // try alert API
                }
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
                // no alert yet
            }

            System.Threading.Thread.Sleep(500);
        }
    }

    // The dev has made the iOS "Delete account" row accessible (build 12.2.0 / 261127070348),
    // so cleanup now performs the real delete via the shared base flow (skip tutorial -> home ->
    // OpenSettingsFromHome -> DeleteAccountFromSettings, which dispatches to the iOS override
    // above). Sign-out is no longer used as a fallback so a genuine delete failure surfaces.
}
