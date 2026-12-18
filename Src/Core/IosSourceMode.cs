using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.iOS;
using OpenQA.Selenium.Appium.iOS.Interfaces;

namespace Shoppix.MobileApp.Automation.Core;

/// <summary>
/// iOS page source without the attributes XCUITest computes per element (visible above all): a Home read took 1052 ms on
/// BrowserStack with them and 329 ms without (probe 18/12/2026). Only readers that do not need them switch it on
/// (Rewards, which tells on-screen nodes from their position); every other lookup and source read switches it back first,
/// since many of them match visible="true" or @visible. The setting is sent only when the mode changes.
/// </summary>
public static class IosSourceMode
{
    private const string LeanAttributes = "visible,accessible,enabled,index,traits";

    // Session id of the driver the lean setting is on (null: full source).
    private static string? _leanSession;

    public static bool IsLean(AppiumDriver driver) => _leanSession is not null && _leanSession == driver.SessionId?.ToString();

    public static void Lean(AppiumDriver driver)
    {
        if (driver is IOSDriver && !IsLean(driver) && Set(driver, LeanAttributes))
        {
            _leanSession = driver.SessionId?.ToString();
        }
    }

    public static void Full(AppiumDriver driver)
    {
        if (_leanSession is null)
        {
            return;
        }

        // A new session starts with the full source.
        if (!IsLean(driver) || Set(driver, ""))
        {
            _leanSession = null;
        }
    }

    private static bool Set(AppiumDriver driver, string excluded)
    {
        try
        {
            ((IHasSettings)driver).SetSetting("pageSourceExcludedAttributes", excluded);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
