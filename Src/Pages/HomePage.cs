using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Android;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Port of src/pages/home_page.py.</summary>
public abstract class HomePage : BasePage
{
    protected HomePage(AppiumDriver driver) : base(driver)
    {
    }

    protected virtual By HomeHeader => Pending(nameof(HomeHeader));
    protected virtual By MenuSettings => Pending(nameof(MenuSettings));
    protected virtual By TutorialSkip => Pending(nameof(TutorialSkip));
    protected virtual By TutorialTitle => Pending(nameof(TutorialTitle));
    protected virtual By LoadingMessage => Pending(nameof(LoadingMessage));
    protected virtual By SettingsRow => Pending(nameof(SettingsRow));
    protected virtual By DeleteAccountRow => Pending(nameof(DeleteAccountRow));
    protected virtual By DeleteAccountPasswordInput => Pending(nameof(DeleteAccountPasswordInput));
    protected virtual By DeleteMyAccountCta => Pending(nameof(DeleteMyAccountCta));
    protected virtual By DeleteConfirmCta => Pending(nameof(DeleteConfirmCta));
    protected virtual By DeletePasswordContinueCta => Pending(nameof(DeletePasswordContinueCta));
    protected virtual By OopsTitle => Pending(nameof(OopsTitle));
    protected virtual By OopsOk => Pending(nameof(OopsOk));
    protected virtual By TooManyRequests => Pending(nameof(TooManyRequests));
    protected virtual By SignOutRow => Pending(nameof(SignOutRow));
    protected virtual By SignOutConfirmText => Pending(nameof(SignOutConfirmText));
    protected virtual By SignOutYes => Pending(nameof(SignOutYes));

    private void ScrollToSignOut(int maxSwipes = 8)
    {
        // The menu is open once its Settings row shows; Sign Out is usually below the fold, so it is not waited for
        // (was 2 s of lookups before every scroll, run fr_and_rw4).
        IsVisible(SettingsRow, 5);
        if (IsVisible(SignOutRow, 0.3))
        {
            return;
        }

        for (var i = 0; i < maxSwipes; i++)
        {
            try
            {
                if (TestHost.Platform == MobilePlatform.Ios)
                {
                    Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = "up" });
                }
                else
                {
                    var rect = WindowRect(Driver);
                    Driver.ExecuteScript("mobile: scrollGesture", new Dictionary<string, object>
                    {
                        ["left"] = (int)(rect.X + rect.Width * 0.08),
                        ["top"] = (int)(rect.Y + rect.Height * 0.25),
                        ["width"] = (int)(rect.Width * 0.84),
                        ["height"] = (int)(rect.Height * 0.55),
                        ["direction"] = "down",
                        ["percent"] = 0.85,
                    });
                }
            }
            catch
            {
                // Gesture APIs vary across platforms; keep scrolling best-effort.
            }

            if (IsVisible(SignOutRow, 2))
            {
                return;
            }
        }

        if (TestHost.Platform != MobilePlatform.Ios)
        {
            try
            {
                Driver.FindElement(AppiumBy.AndroidUIAutomator(
                    "new UiScrollable(new UiSelector().scrollable(true)).scrollIntoView(new UiSelector().text(\"Sign Out\"));"));
            }
            catch
            {
                // best-effort
            }
        }
    }

    public bool IsHomeHeaderVisible(double timeout = 20) => IsVisible(HomeHeader, timeout);

    /// <summary>Menu screen (opened from home): its Settings row plus the My Profile and Rewards rows.</summary>
    public bool IsMenuDisplayed(double timeout = 8)
    {
        if (!IsVisible(SettingsRow, timeout))
        {
            return false;
        }

        var source = PageSourceLower();
        return source.Contains("my profile") && source.Contains("rewards");
    }

    /// <summary>The menu's top-left back button.</summary>
    public void TapMenuBack()
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            IosTapNavBack();
            return;
        }

        // 14.0.0 (1798614205) names back buttons by test id (e.g. menu_button_back); older builds "Back".
        FindClickable(AppiumBy.XPath(
            "(//*[@content-desc='Back' or contains(@content-desc,'_button_back') or contains(@resource-id,'_button_back')])[1]"), 8).Click();
    }

    public bool IsTutorialVisible(double timeout = 2) => Present(TutorialSkip) || Present(TutorialTitle);

    public bool IsLoadingVisible(double timeout = 2)
    {
        if (IsVisible(LoadingMessage, timeout))
        {
            return true;
        }

        return PageSourceLower().Contains("loading...");
    }

    /// <summary>
    /// Token balance of the home "You've got N tokens" card (Android: three TextViews, iOS: one label);
    /// null when it is not shown within <paramref name="timeout"/>.
    /// </summary>
    public int? TokenBalance(double timeout = 8)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            var texts = System.Text.RegularExpressions.Regex.Matches(PageSource(), "\\b(?:text|label)=\"([^\"]*)\"")
                .Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Replace('\u2019', '\''));
            var match = System.Text.RegularExpressions.Regex.Match(string.Join(" ", texts), @"You've got\s+(\d[\d,]*)\s+tokens");
            if (match.Success)
            {
                return int.Parse(match.Groups[1].Value.Replace(",", ""));
            }

            Thread.Sleep(500);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return null;
    }

    public bool IsHomeLikeState()
    {
        var src = PageSourceLower();
        if (src.Contains("menu_action_setting") || src.Contains("img_header"))
        {
            return true;
        }

        if (src.Contains("my profile") && src.Contains("settings") && src.Contains("rewards"))
        {
            return true;
        }

        if (src.Contains("navigate to settings") && src.Contains("privacy policy"))
        {
            return true;
        }

        return false;
    }

    public bool IsHomeDashboardVisible(double timeout = 3)
    {
        if (IsVisible(HomeHeader, timeout) || Present(HomeHeader))
        {
            return true;
        }

        var src = PageSourceLower();
        string[] navTabs = { "home", "history", "receipt", "online", "surveys" };
        return navTabs.Count(tab => src.Contains(tab)) >= 3;
    }

    public bool DismissOopsIfPresent(double timeout = 2)
    {
        if (!IsVisible(OopsTitle, timeout))
        {
            return false;
        }

        try
        {
            FindClickable(OopsOk, 3).Click();
            return true;
        }
        catch
        {
            return false;
        }
    }

    // Fast, deterministic answer to the iOS notification permission dialog: taps "Allow" ("Don't Allow" while
    // StepHelpers.DenyIosNotificationPrompt is set). Returns immediately when no alert is present. No-op on Android.
    private void AcceptNotificationAllowFast()
    {
        if (TestHost.Platform != MobilePlatform.Ios)
        {
            return;
        }

        try
        {
            Driver.ExecuteScript("mobile: alert", StepHelpers.DenyIosNotificationPrompt
                ? new Dictionary<string, object> { ["action"] = "dismiss" }
                : new Dictionary<string, object> { ["action"] = "accept", ["buttonLabel"] = "Allow" });
        }
        catch
        {
            // No alert (or no "Allow" button) right now; nothing to do.
        }
    }

    public bool SkipTutorialIfPresent(double timeout = 25)
    {
        AcceptNotificationAllowFast();

        if (!IsTutorialVisible())
        {
            return IsHomeHeaderVisible(4);
        }

        FindClickable(TutorialSkip, 6).Click();
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            AcceptNotificationAllowFast();
            if (Present(HomeHeader))
            {
                return true;
            }

            Thread.Sleep(300);
        }

        return false;
    }

    public void OpenSettingsFromHome()
    {
        OpenMenuFromHome();
        FindClickable(SettingsRow, 12).Click();
    }

    /// <summary>Opens the hamburger menu from home (waits for its first row, <see cref="MenuOpenMarker"/>).</summary>
    public void OpenMenuFromHome()
    {
        // A tap right after returning home (screen still refreshing) can be swallowed and the menu never opens
        // (Android local run: 12s wait with no menu): tap the menu again instead of waiting it out. The menu can also just
        // open slowly (BrowserStack Android: >4s), so the menu button is only tapped again while it is still on screen;
        // waiting 20s for it on the opened menu timed out (run so_android_bs_run1).
        for (var attempt = 0; attempt < 3 && !Present(MenuOpenMarker); attempt++)
        {
            if (attempt == 0)
            {
                ClickFresh(MenuSettings, 20);
            }
            else if (Present(MenuSettings))
            {
                ClickFresh(MenuSettings, 4);
            }

            if (IsVisible(MenuOpenMarker, 6))
            {
                break;
            }
        }
    }

    /// <summary>Shown once the menu is open (the menu always opens at its top).</summary>
    protected virtual By MenuOpenMarker => SettingsRow;

    /// <summary>
    /// Taps a settings-list row. Overridden on iOS where rows are StaticText/Cell
    /// elements that do not navigate via WebDriver .Click(); a coordinate tap does.
    /// </summary>
    protected virtual void TapSettingsRow(By locator) => FindClickable(locator, 8).Click();

    public virtual bool DeleteAccountFromSettings(string password)
    {
        ScrollToText("Delete");
        try
        {
            TapSettingsRow(DeleteAccountRow);
        }
        catch
        {
            return false;
        }

        var passwordEntered = false;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 45)
        {
            var src = PageSourceLower();

            if (new[] { "get started", "login as existing user", "welcome back" }.Any(src.Contains))
            {
                return true;
            }

            if (src.Contains("are you sure") && Present(DeleteConfirmCta))
            {
                try
                {
                    FindClickable(DeleteConfirmCta, 3).Click();
                    continue;
                }
                catch
                {
                    // retry loop
                }
            }

            if (Present(DeleteAccountPasswordInput))
            {
                if (!passwordEntered)
                {
                    DismissKeyboardIfNeeded();
                    try
                    {
                        var field = Find(DeleteAccountPasswordInput, 3);
                        field.Clear();
                        field.SendKeys(password);
                        passwordEntered = true;
                    }
                    catch
                    {
                        // retry loop
                    }

                    DismissKeyboardIfNeeded();
                }

                // During the transition after Continue the field is still there but the button is not:
                // only wait for a button that is present (was a 4s wait on every cleanup).
                if (Present(DeletePasswordContinueCta))
                {
                    try
                    {
                        FindClickable(DeletePasswordContinueCta, 4).Click();
                        continue;
                    }
                    catch
                    {
                        // retry loop
                    }
                }
            }

            if (Present(DeleteMyAccountCta))
            {
                try
                {
                    FindClickable(DeleteMyAccountCta, 3).Click();
                    continue;
                }
                catch
                {
                    // retry loop
                }
            }

            Thread.Sleep(400);
        }

        return false;
    }

    public void LogoutFromMenu()
    {
        FindClickable(MenuSettings, 20).Click();

        ScrollToSignOut();
        FindClickable(SignOutRow, 12).Click();

        Find(SignOutConfirmText, 12);
        FindClickable(SignOutYes, 8).Click();
    }
}
