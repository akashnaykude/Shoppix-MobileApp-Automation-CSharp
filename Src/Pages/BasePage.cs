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

    /// <summary>Saves the page source and a screenshot as evidence for a failed check; returns the file name (.xml/.png).</summary>
    public string SaveEvidence(string name)
    {
        try
        {
            var file = Path.Combine(Hooks.FindProjectRoot(), "artifacts", "screenshots", $"{name}_{DateTime.Now:HHmmss}.xml");
            File.WriteAllText(file, PageSource());
            try
            {
                Driver.GetScreenshot().SaveAsFile(Path.ChangeExtension(file, ".png"));
            }
            catch
            {
                // the page source alone is still evidence
            }

            return Path.GetFileName(file);
        }
        catch
        {
            return "";
        }
    }

    protected bool KeyboardShown()
    {
        try
        {
            return Driver.IsKeyboardShown();
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// iOS: true (with the button) when the keyboard is up and the enabled button sits above it, so it can be
    /// tapped without hiding the keyboard first (hide_keyboard presses "done", which may submit the form).
    /// </summary>
    protected bool IosButtonAboveKeyboard(By locator, out IWebElement button)
    {
        button = null!;
        try
        {
            var keyboards = Driver.FindElements(new ByIosNSPredicate("type == 'XCUIElementTypeKeyboard'"));
            var buttons = Driver.FindElements(locator);
            if (keyboards.Count == 0 || buttons.Count == 0 || !buttons[0].Enabled)
            {
                return false;
            }

            button = buttons[0];
            var bottom = button.Location.Y + button.Size.Height;
            return button.Displayed && bottom > 0 && bottom <= keyboards[0].Location.Y;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Texts of the page (alert / validation copy) that are not in <paramref name="formTexts"/>, joined.</summary>
    protected static string MessageTexts(string pageSource, IEnumerable<string> formTexts)
    {
        var form = new HashSet<string>(formTexts);
        var texts = Regex
            .Matches(pageSource, "(?:StaticText|TextView)\"?[^>]*?\\b(?:label|text)=\"([^\"]+)\"")
            .Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Trim())
            .Where(t => t.Length > 0 && !form.Contains(t) && !t.All(c => c == '\u2022'))
            .Distinct();
        return string.Join(" | ", texts);
    }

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

                // Android: UiAutomator2 hideKeyboard takes ~3.7s (Appium log); with the IME shown, Back
                // only closes the keyboard and returns in ~0.2s.
                if (TestHost.Platform == MobilePlatform.Android)
                {
                    Driver.Navigate().Back();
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

        // UiScrollable takes ~4.4s on BrowserStack even when the text is already on screen ("Continue").
        if (Present(AppiumBy.AndroidUIAutomator($"new UiSelector().textContains(\"{text}\")")))
        {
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
            // BrowserStack Android runs Appium 1.22 without "mobile: clickGesture": W3C pointer tap works everywhere.
            try
            {
                var finger = new OpenQA.Selenium.Interactions.PointerInputDevice(
                    OpenQA.Selenium.Interactions.PointerKind.Touch, "finger");
                var tap = new OpenQA.Selenium.Interactions.ActionSequence(finger, 0);
                tap.AddAction(finger.CreatePointerMove(
                    OpenQA.Selenium.Interactions.CoordinateOrigin.Viewport, x, y, TimeSpan.Zero));
                tap.AddAction(finger.CreatePointerDown(OpenQA.Selenium.Interactions.MouseButton.Left));
                tap.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(60)));
                tap.AddAction(finger.CreatePointerUp(OpenQA.Selenium.Interactions.MouseButton.Left));
                Driver.PerformActions(new List<OpenQA.Selenium.Interactions.ActionSequence> { tap });
            }
            catch
            {
                // Tap is best-effort when gesture APIs are unavailable.
            }
        }
    }

    /// <summary>Raw field value: iOS "value" (placeholder when empty), Android "text".</summary>
    protected static string FieldValue(AppiumElement element)
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            var value = Attr(element, "value") ?? "";
            var placeholder = Attr(element, "placeholderValue") ?? "";
            return placeholder.Length > 0 && value == placeholder ? "" : value;
        }

        return Attr(element, "text") ?? "";
    }

    /// <summary>
    /// True when a field value holds exactly <paramref name="expected"/>: either the plain text, or a
    /// masked value with one bullet per character (Android may briefly show the last typed character).
    /// </summary>
    public static bool ValueMatches(string actual, string expected)
    {
        if (actual == expected)
        {
            return true;
        }

        if (actual.Length != expected.Length || !actual.Contains('\u2022'))
        {
            return false;
        }

        return actual.Where((c, i) => c != '\u2022' && expected[i] != c).Count() == 0;
    }

    /// <summary>Value the last <see cref="TypeVerified"/> call read back from its field.</summary>
    public static string LastTypedValue { get; private set; } = "";

    /// <summary>Focus, clear and type into a field, retrying until the committed value matches.</summary>
    protected bool TypeVerified(By locator, string text, int attempts = 3)
    {
        LastTypedValue = "";
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            try
            {
                var element = Find(locator, 8);
                try { element.Click(); } catch { /* focus best-effort */ }
                element.Clear();
                if (text.Length > 0)
                {
                    element.SendKeys(text);
                }

                var value = FieldValue(Find(locator, 4));
                LastTypedValue = value;
                if (text.Length == 0 ? value.Length == 0 : ValueMatches(value, text))
                {
                    return true;
                }
            }
            catch
            {
                // retry
            }
        }

        return false;
    }

    /// <summary>iOS navigation-bar back: the "chevron.left"/"Back" button, else its fixed top-left position.</summary>
    protected void IosTapNavBack()
    {
        var back = new ByIosNSPredicate(
            "type == 'XCUIElementTypeButton' AND (name == 'chevron.left' OR label == 'Back' OR name == 'Back')");
        try
        {
            var buttons = Driver.FindElements(back);
            if (buttons.Count > 0)
            {
                buttons[0].Click();
                return;
            }
        }
        catch
        {
            // fall back to coordinates
        }

        var size = Driver.Manage().Window.Size;
        TapXy(size.Width * 26 / 402, size.Height * 92 / 874);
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
