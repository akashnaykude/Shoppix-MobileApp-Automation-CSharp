using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Core;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Shared page-object behaviour (waits, keyboard, gestures, page-source checks)
/// that the Python pages duplicated across each class.
/// </summary>
public abstract class BasePage
{
    protected readonly AppiumDriver Driver;

    protected BasePage(AppiumDriver driver) => Driver = driver;

    /// <summary>
    /// Default for a platform-specific locator that the current platform subclass
    /// has not provided yet (e.g. an iOS locator still pending). Returns a locator
    /// that never matches so visibility checks degrade to false instead of throwing.
    /// </summary>
    protected static By Pending(string name) => AppiumBy.AccessibilityId($"__pending__{name}");

    protected AppiumElement Find(By locator, double timeout = 20) => Waits.Find(Driver, locator, timeout);

    protected AppiumElement FindClickable(By locator, double timeout = 20) => Waits.FindClickable(Driver, locator, timeout);

    protected bool IsVisible(By locator, double timeout = 10) => Waits.IsVisible(Driver, locator, timeout);

    protected bool Present(By locator)
    {
        try
        {
            return Driver.FindElements(locator).Count > 0;
        }
        catch
        {
            return false;
        }
    }

    protected IReadOnlyList<AppiumElement> FindAll(By locator)
    {
        try
        {
            return Driver.FindElements(locator).Cast<AppiumElement>().ToList();
        }
        catch
        {
            return new List<AppiumElement>();
        }
    }

    protected string PageSource()
    {
        try
        {
            return Driver.PageSource ?? "";
        }
        catch
        {
            return "";
        }
    }

    protected string PageSourceLower() => PageSource().ToLowerInvariant();

    protected static string? Attr(AppiumElement element, string name)
    {
        try
        {
            return element.GetAttribute(name);
        }
        catch
        {
            return null;
        }
    }

    protected static string AttrLower(AppiumElement element, string name) => (Attr(element, name) ?? "").ToLowerInvariant();

    protected void DismissKeyboardIfNeeded()
    {
        try
        {
            if (Driver.IsKeyboardShown())
            {
                // iOS: WDA can only dismiss a keyboard that has a "done"/hide key; otherwise it
                // fails with "Did not know how to dismiss the keyboard" after ~4s and the keyboard
                // stays up. Skip that guaranteed-failing call.
                if (TestHost.Platform == MobilePlatform.Ios && !IosKeyboardHasDismissKey())
                {
                    return;
                }

                Driver.HideKeyboard();
            }
        }
        catch
        {
            // Keyboard state is best-effort across devices.
        }
    }

    private bool IosKeyboardHasDismissKey()
    {
        try
        {
            var keyboards = Driver.FindElements(new ByIosNSPredicate("type == 'XCUIElementTypeKeyboard'"));
            if (keyboards.Count == 0)
            {
                // Keyboard element not exposed: let WDA try as before.
                return true;
            }

            return keyboards[0].FindElements(new ByIosNSPredicate(
                "label ==[c] 'done' OR name ==[c] 'done' OR label ==[c] 'Hide keyboard' OR name ==[c] 'Hide keyboard'")).Count > 0;
        }
        catch
        {
            return true;
        }
    }

    protected void ScrollToText(string text)
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            // iOS has no UiScrollable; swipe up until a *visible* element whose
            // name/label/value contains the text is on screen. Elements below the
            // fold are present in the source but marked visible='false', so a plain
            // presence check would stop too early.
            var probe = AppiumBy.XPath(
                $"//*[@visible='true' and (contains(@name,'{text}') or contains(@label,'{text}') or contains(@value,'{text}'))]");
            for (var i = 0; i < 8; i++)
            {
                if (Present(probe))
                {
                    return;
                }

                try
                {
                    Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = "up" });
                }
                catch
                {
                    break;
                }
            }

            return;
        }

        try
        {
            Driver.FindElement(AppiumBy.AndroidUIAutomator(
                $"new UiScrollable(new UiSelector().scrollable(true)).scrollIntoView(new UiSelector().textContains(\"{text}\"))"));
        }
        catch
        {
            // Scrolling is best-effort; target may already be on screen.
        }
    }

    protected void ScrollDown()
    {
        try
        {
            if (TestHost.Platform == MobilePlatform.Ios)
            {
                Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = "up" });
                return;
            }

            var rect = WindowRect(Driver);
            Driver.ExecuteScript("mobile: scrollGesture", new Dictionary<string, object>
            {
                ["left"] = rect.X + (rect.Width / 10),
                ["top"] = rect.Y + (rect.Height / 4),
                ["width"] = rect.Width * 8 / 10,
                ["height"] = rect.Height / 2,
                ["direction"] = "down",
                ["percent"] = 0.9,
            });
        }
        catch
        {
            // best-effort scroll
        }
    }

    protected void TapXy(int x, int y)
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            // iOS/XCUITest: 'mobile: clickGesture'/'longClickGesture' are Android-only
            // (UiAutomator2) and no-op here. Use 'mobile: tap' for coordinate taps.
            try
            {
                Driver.ExecuteScript("mobile: tap", new Dictionary<string, object>
                {
                    ["x"] = x,
                    ["y"] = y,
                });
            }
            catch
            {
                // Tap is best-effort when the gesture API is unavailable.
            }

            return;
        }

        try
        {
            Driver.ExecuteScript("mobile: clickGesture", new Dictionary<string, object>
            {
                ["x"] = x,
                ["y"] = y,
            });
        }
        catch
        {
            try
            {
                Driver.ExecuteScript("mobile: longClickGesture", new Dictionary<string, object>
                {
                    ["x"] = x,
                    ["y"] = y,
                    ["duration"] = 50,
                });
            }
            catch
            {
                // Tap is best-effort when gesture APIs are unavailable.
            }
        }
    }

    protected static (int X1, int Y1, int X2, int Y2)? ParseBounds(string? bounds)
    {
        var match = Regex.Match(bounds ?? "", @"\[(\d+),(\d+)\]\[(\d+),(\d+)\]");
        if (!match.Success)
        {
            return null;
        }

        return (
            int.Parse(match.Groups[1].Value),
            int.Parse(match.Groups[2].Value),
            int.Parse(match.Groups[3].Value),
            int.Parse(match.Groups[4].Value));
    }

    protected bool TapElementCenter(AppiumElement element)
    {
        var bounds = ParseBounds(Attr(element, "bounds"));
        if (bounds is null)
        {
            return false;
        }

        var (x1, y1, x2, y2) = bounds.Value;
        TapXy((x1 + x2) / 2, (y1 + y2) / 2);
        return true;
    }

    protected bool SafeBack()
    {
        try
        {
            Driver.Navigate().Back();
            return true;
        }
        catch
        {
            return false;
        }
    }

    protected static (int X, int Y, int Width, int Height) WindowRect(AppiumDriver driver)
    {
        var size = driver.Manage().Window.Size;
        try
        {
            var pos = driver.Manage().Window.Position;
            return (pos.X, pos.Y, size.Width, size.Height);
        }
        catch
        {
            return (0, 0, size.Width, size.Height);
        }
    }
}
