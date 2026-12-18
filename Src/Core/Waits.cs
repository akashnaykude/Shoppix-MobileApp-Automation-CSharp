using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Support.UI;

namespace Shoppix.MobileApp.Automation.Core;

/// <summary>
/// Explicit-wait helpers equivalent to Selenium's expected_conditions used by
/// the Python page objects (presence_of, element_to_be_clickable, visibility_of).
/// </summary>
public static class Waits
{
    /// <summary>
    /// Set while Android includes elements not visible to the user (a WebView whose content the device marks invisible
    /// although it is on screen): their "displayed" is always false, so a found element counts as displayed.
    /// </summary>
    public static bool InvisibleElementsIncluded { get; set; }

    public static bool Displayed(IWebElement element) => InvisibleElementsIncluded || element.Displayed;

    private static WebDriverWait NewWait(AppiumDriver driver, double timeoutSeconds)
    {
        var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(timeoutSeconds))
        {
            // Default is 500 ms: an element shown a moment after the first lookup cost up to half a second more.
            PollingInterval = TimeSpan.FromMilliseconds(150),
        };
        // Elements go stale while a screen animates in (e.g. Android Settings); keep polling instead of failing fast.
        wait.IgnoreExceptionTypes(typeof(NotFoundException), typeof(StaleElementReferenceException));
        return wait;
    }

    /// <summary>presence_of_element_located</summary>
    public static AppiumElement Find(AppiumDriver driver, By locator, double timeout = 20)
    {
        IosSourceMode.Full(driver);
        return NewWait(driver, timeout).Until(d =>
        {
            var elements = d.FindElements(locator);
            return elements.Count > 0 ? (AppiumElement)elements[0] : null;
        })!;
    }

    /// <summary>element_to_be_clickable</summary>
    public static AppiumElement FindClickable(AppiumDriver driver, By locator, double timeout = 20)
    {
        IosSourceMode.Full(driver);
        return NewWait(driver, timeout).Until(d =>
        {
            var elements = d.FindElements(locator);
            if (elements.Count == 0)
            {
                return null;
            }

            var element = elements[0];
            try
            {
                return Displayed(element) && element.Enabled ? (AppiumElement)element : null;
            }
            catch
            {
                return null;
            }
        })!;
    }

    /// <summary>visibility_of_element_located wrapped to return a boolean.</summary>
    public static bool IsVisible(AppiumDriver driver, By locator, double timeout = 10)
    {
        IosSourceMode.Full(driver);
        try
        {
            NewWait(driver, timeout).Until(d =>
            {
                var elements = d.FindElements(locator);
                return elements.Count > 0 && Displayed(elements[0]);
            });
            return true;
        }
        catch
        {
            return false;
        }
    }
}
