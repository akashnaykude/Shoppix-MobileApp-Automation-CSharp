using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Core;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>Shared helpers used across the step binding classes.</summary>
public static class StepHelpers
{
    public static AppiumDriver Driver => TestHost.Driver;

    /// <summary>The page source with every attribute (iOS: leaves the Rewards lean source mode first).</summary>
    public static string? FullSource()
    {
        IosSourceMode.Full(Driver);
        return Driver.PageSource;
    }

    /// <summary>Element lookup (an XPath may test @visible) with the full iOS source mode.</summary>
    public static System.Collections.ObjectModel.ReadOnlyCollection<AppiumElement> FullFindElements(By locator)
    {
        IosSourceMode.Full(Driver);
        return Driver.FindElements(locator);
    }

    public static string AppPackage => TestHost.AppPackage;

    /// <summary>
    /// iOS: while true, the notification permission prompt of a login is refused ("Don't Allow") instead of allowed.
    /// The prompt only shows on the first login after the app is installed.
    /// </summary>
    public static bool DenyIosNotificationPrompt { get; set; }

    /// <summary>
    /// Accepts iOS system permission dialogs (e.g. the notification prompt shown
    /// right after login) that would otherwise block reaching the app's own UI
    /// (refuses them while <see cref="DenyIosNotificationPrompt"/> is set).
    /// No-op on Android. Only affects native system alerts, not app alerts.
    /// </summary>
    public static void AcceptSystemAlertsIfPresent(int rounds = 3)
    {
        if (TestHost.Platform != MobilePlatform.Ios)
        {
            return;
        }

        for (var i = 0; i < rounds; i++)
        {
            try
            {
                if (DenyIosNotificationPrompt)
                {
                    Driver.ExecuteScript("mobile: alert", new Dictionary<string, object> { ["action"] = "dismiss" });
                }
                else
                {
                    AcceptIosAlert();
                }
            }
            catch
            {
                break; // no system alert present
            }

            System.Threading.Thread.Sleep(500);
        }
    }

    /// <summary>
    /// Taps "Allow" by name; alerts without an "Allow" button get a plain accept. Throws when no alert is shown (without
    /// a second call: two ~0.35s 404s per check in menu_ios_bs_run2).
    /// </summary>
    private static void AcceptIosAlert()
    {
        try
        {
            Driver.ExecuteScript("mobile: alert", new Dictionary<string, object> { ["action"] = "accept", ["buttonLabel"] = "Allow" });
        }
        catch (Exception ex) when (!ex.Message.Contains("no such alert", StringComparison.OrdinalIgnoreCase) &&
                                   !ex.Message.Contains("modal dialog when one was not open", StringComparison.OrdinalIgnoreCase))
        {
            Driver.ExecuteScript("mobile: alert", new Dictionary<string, object> { ["action"] = "accept" });
        }
    }

    public static bool SafeBack()
    {
        try
        {
            Driver.Navigate().Back();
            return true;
        }
        catch (WebDriverException)
        {
            return false;
        }
    }

    public static void ActivateApp()
    {
        if (string.IsNullOrEmpty(AppPackage))
        {
            return;
        }

        try
        {
            Driver.ActivateApp(AppPackage);
        }
        catch
        {
            // best-effort
        }
    }

    public static void SoftRelaunchApp()
    {
        if (string.IsNullOrEmpty(AppPackage))
        {
            return;
        }

        try
        {
            Driver.TerminateApp(AppPackage);
        }
        catch
        {
            // best-effort
        }

        try
        {
            Driver.ActivateApp(AppPackage);
        }
        catch
        {
            // best-effort
        }
    }

    public static void BackgroundApp(int seconds)
    {
        try
        {
            Driver.BackgroundApp(TimeSpan.FromSeconds(seconds));
        }
        catch
        {
            // Keep non-blocking across device/appium variants.
        }
    }

    /// <summary>
    /// Sends the app to the background. Android: the Home key; resume it with <see cref="ResumeAppFromRecents"/>
    /// (Appium's background command reopens it through the launcher icon intent, which shows home instead of the open screen).
    /// </summary>
    public static void SendAppToBackground()
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            BackgroundApp(3);
            return;
        }

        ((OpenQA.Selenium.Appium.Android.AndroidDriver)Driver).PressKeyCode(3);
        Thread.Sleep(3000);
    }

    /// <summary>
    /// Android: resumes the app from Recents (app switcher), the way a user returns to a running app; the launcher icon
    /// reopens it on home instead (probe 2026-12-05). iOS: the app is already back after <see cref="SendAppToBackground"/>.
    /// </summary>
    public static void ResumeAppFromRecents()
    {
        if (TestHost.Platform == MobilePlatform.Android)
        {
            ((OpenQA.Selenium.Appium.Android.AndroidDriver)Driver).PressKeyCode(187);
            Thread.Sleep(1500);
            var card = FullFindElements(By.XPath(
                "//*[@clickable='true' and (@content-desc='Shoppix' or @text='Shoppix' or starts-with(@content-desc,'Shoppix'))]"));
            if (card.Count > 0)
            {
                card[0].Click();
                Thread.Sleep(1500);
                return;
            }

            Console.WriteLine("WARNING: the Shoppix card was not found in Recents; resuming through the launcher intent instead");
        }

        string source;
        try
        {
            source = FullSource() ?? "";
        }
        catch
        {
            source = "";
        }

        if (!source.Contains(AppPackage))
        {
            ActivateApp();
        }
    }

    /// <summary>Set by <see cref="RotateToLandscape"/>; Hooks puts the device back to portrait + auto-rotate OFF.</summary>
    public static bool RotatedInScenario { get; set; }

    /// <summary>Rotates to landscape; returns the resulting orientation, or why it did not change (the app may lock portrait).</summary>
    public static string RotateToLandscape()
    {
        RotatedInScenario = true;
        var rotatable = (IRotatable)Driver;
        try
        {
            rotatable.Orientation = ScreenOrientation.Landscape;
            return rotatable.Orientation.ToString();
        }
        catch (Exception ex)
        {
            return $"not changed ({ex.Message.Split('\n')[0]})";
        }
    }

    public static void RotateToPortrait()
    {
        try
        {
            ((IRotatable)Driver).Orientation = ScreenOrientation.Portrait;
        }
        catch
        {
            // already portrait / locked
        }
    }
}
