using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

public enum MenuToggle
{
    AppNotifications,
    SendReceiptViaWifi,
}

/// <summary>What tapping a menu toggle did.</summary>
public enum ToggleSwitch
{
    Switched,
    PermissionDialog,
    NotChanged,
}

/// <summary>
/// Hamburger menu (opened from home): option rows, the App Notifications / Send receipt via Wi-Fi toggles, Sign Out
/// and the app version (artifacts/discovery/ma/m04-m05, mi/i07-i08).
/// </summary>
public abstract class MenuPage : BasePage
{
    /// <summary>Every row of the menu, top to bottom.</summary>
    public static readonly string[] ExpectedItems =
    {
        "My Profile", "Settings", "Rewards", "FAQ", "Tutorials", "Terms and Conditions", "Privacy Policy",
        "App Notifications", "Send receipt via Wi-Fi", "Sign Out",
    };

    public static readonly IReadOnlyDictionary<MenuToggle, string> ToggleLabel = new Dictionary<MenuToggle, string>
    {
        [MenuToggle.AppNotifications] = "App Notifications",
        [MenuToggle.SendReceiptViaWifi] = "Send receipt via Wi-Fi",
    };

    public static readonly IReadOnlyDictionary<MenuToggle, string> ToggleDescription = new Dictionary<MenuToggle, string>
    {
        [MenuToggle.AppNotifications] = "Stay updated with reminders, rewards, and important account updates.",
        [MenuToggle.SendReceiptViaWifi] = "Save your phone's data by sending receipts only over Wi-Fi.",
    };

    /// <summary>"Shoppix: 13.0.0 (1796366652) - Stage": version, build number, environment.</summary>
    public static readonly Regex VersionPattern = new(@"^Shoppix: \d+(\.\d+)+ \(\d+\) - (\w+)$");

    protected MenuPage(AppiumDriver driver) : base(driver)
    {
    }

    protected abstract By BackButton { get; }

    /// <summary>The "Settings permissions needed" / system dialog shown when notifications are refused by the phone.</summary>
    protected abstract By NotificationPermissionDialog { get; }

    protected abstract By NotificationDialogCancel { get; }

    public bool IsDisplayed(double timeout = 8)
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            // One predicate lookup (~0.27s) instead of a page source (~0.66s, menu_ios_bs_run2): the Wi-Fi row label is in
            // the iOS tree (also when scrolled off screen) only while the menu is shown (discovery mi/i06-i44).
            return WaitForCondition(() => Present(MenuOnlyLabel), timeout);
        }

        // The web pages the menu opens also show "Shoppix" and "Privacy Policy"; at least 3 menu rows only show on the menu.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            var texts = PageTexts();
            if (texts.Contains("Shoppix") && ExpectedItems.Count(texts.Contains) >= 3 && Present(BackButton))
            {
                return true;
            }

            Thread.Sleep(300);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return false;
    }

    /// <summary>iOS: a label only the menu has.</summary>
    protected virtual By MenuOnlyLabel => ByText(ToggleLabel[MenuToggle.SendReceiptViaWifi]);

    /// <summary>
    /// Brings <paramref name="text"/> on screen. Android: quick swipes first (~0.7s vs ~3s for UiScrollable), then the
    /// bidirectional UiScrollable for rows above the screen. iOS keeps off-screen rows in the tree, so the row itself is
    /// swiped into view in its direction.
    /// </summary>
    protected void Reveal(string text)
    {
        if (TestHost.Platform == MobilePlatform.Ios && ScrollIntoViewIos(ByText(text)))
        {
            return;
        }

        if (!SwipeUpUntilShown(ByText(text), 2))
        {
            ScrollToText(text);
        }
    }

    /// <summary>Opens a row of the menu (FAQ, Tutorials, Terms and Conditions, ...).</summary>
    public void Open(string row)
    {
        Reveal(row);
        FindClickable(ByText(row), 8).Click();
    }

    public void DoubleTap(string row)
    {
        Reveal(row);
        DoubleTapElement(ByText(row));
    }

    public void TapBack() => FindClickable(BackButton, 8).Click();

    /// <summary>The menu rows in the order they are shown, read from the top of the menu to its bottom.</summary>
    public List<string> ItemOrder()
    {
        if (!IsOnScreen(ByText(ExpectedItems[0])))
        {
            ScrollListToTop();
        }

        var seen = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            foreach (var text in PageTexts().Where(ExpectedItems.Contains))
            {
                if (!seen.Contains(text))
                {
                    seen.Add(text);
                }
            }

            if (seen.Contains("Sign Out"))
            {
                break;
            }

            FastSwipeUp();
            Thread.Sleep(500);
        }

        return seen;
    }

    /// <summary>Toggle descriptions that are not shown under their toggle.</summary>
    public List<string> MissingToggleDescriptions()
    {
        Reveal("Send receipt via Wi-Fi");
        var texts = PageTexts();
        return ToggleDescription.Values.Where(d => !texts.Contains(d)).ToList();
    }

    /// <summary>The toggle element (brought on screen first when <paramref name="reveal"/>); null when it is not found.</summary>
    protected abstract AppiumElement? ToggleElement(MenuToggle toggle, bool reveal = true);

    /// <summary>On / off state read from the toggle element itself (Android "checked", iOS value "1").</summary>
    protected abstract bool IsOnElement(AppiumElement toggle);

    /// <summary>
    /// On / off state of a toggle; null when the toggle is not found. iOS keeps off-screen switches (with their value)
    /// in the tree, so they are read without scrolling; Android only has on-screen rows.
    /// </summary>
    public bool? IsOn(MenuToggle toggle) =>
        ToggleElement(toggle, reveal: TestHost.Platform != MobilePlatform.Ios) is { } element ? IsOnElement(element) : null;

    public void Tap(MenuToggle toggle) =>
        (ToggleElement(toggle) ?? throw new NoSuchElementException($"{ToggleLabel[toggle]} toggle not found")).Click();

    /// <summary>
    /// Taps a toggle and returns its state before the tap and what happened. The toggle is found once and the same
    /// element is polled every 150ms (state change or permission dialog): run menu_android_local_run7 spent ~5s per
    /// toggle re-finding it 3-4 times and waiting 1s for a dialog Android never shows.
    /// </summary>
    public (ToggleSwitch Result, bool Before) Switch(MenuToggle toggle)
    {
        var element = ToggleElement(toggle) ?? throw new NoSuchElementException($"{ToggleLabel[toggle]} toggle not found");
        var before = IsOnElement(element);
        element.Click();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            // The dialog first: on iOS it covers the menu.
            if (Present(NotificationPermissionDialog))
            {
                return (ToggleSwitch.PermissionDialog, before);
            }

            bool now;
            try
            {
                now = IsOnElement(element);
            }
            catch (StaleElementReferenceException)
            {
                element = ToggleElement(toggle) ?? throw new NoSuchElementException($"{ToggleLabel[toggle]} toggle not found");
                now = IsOnElement(element);
            }

            if (now != before)
            {
                return (ToggleSwitch.Switched, before);
            }

            Thread.Sleep(150);
        }
        while (sw.Elapsed.TotalSeconds < 3);

        return (ToggleSwitch.NotChanged, before);
    }

    public bool IsNotificationPermissionDialogShown(double timeout = 4) =>
        WaitForCondition(() => Present(NotificationPermissionDialog), timeout);

    /// <summary>Buttons of the notification permission dialog that are missing (iOS: Open Settings and Cancel).</summary>
    public abstract List<string> MissingNotificationDialogButtons();

    public void CancelNotificationPermissionDialog()
    {
        FindClickable(NotificationDialogCancel, 6).Click();
        Thread.Sleep(800);
    }

    /// <summary>The version text under Sign Out (e.g. "Shoppix: 13.0.0 (1796366652) - Stage"); empty when not shown.</summary>
    public string VersionText()
    {
        if (!SwipeUpUntilShown(ByTextStarting("Shoppix: "), 2))
        {
            ScrollToText("Shoppix: ");
        }

        var version = FindAll(ByTextStarting("Shoppix: ")).FirstOrDefault();
        return version is null ? "" : (TestHost.Platform == MobilePlatform.Ios ? Attr(version, "label") : version.Text) ?? "";
    }

    /// <summary>True when the version text is shown below the Sign Out button.</summary>
    public bool IsVersionBelowSignOut()
    {
        var signOut = FindAll(ByText("Sign Out")).FirstOrDefault();
        var version = FindAll(ByTextStarting("Shoppix: ")).FirstOrDefault();
        return signOut is not null && version is not null &&
               version.Location.Y >= signOut.Location.Y + signOut.Size.Height - 2;
    }
}
