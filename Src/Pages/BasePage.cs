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
    /// Pause between two reads of a screen-reader WaitFor (a page source read itself takes ~240 ms on a local Android
    /// device, 150-650 ms on BrowserStack): 100 ms instead of 150-250 ms (sanity speed audit, run sanity_v14_1229b).
    /// </summary>
    protected const int PollMs = 100;

    /// <summary>
    /// Default for a platform-specific locator that the current platform subclass
    /// has not provided yet (e.g. an iOS locator still pending). Returns a locator
    /// that never matches so visibility checks degrade to false instead of throwing.
    /// </summary>
    protected static By Pending(string name) => AppiumBy.AccessibilityId($"__pending__{name}");

    protected AppiumElement Find(By locator, double timeout = 20) => Waits.Find(Driver, locator, timeout);

    protected AppiumElement FindClickable(By locator, double timeout = 20) => Waits.FindClickable(Driver, locator, timeout);

    /// <summary>
    /// Finds and clicks; a screen that re-renders between find and click (home right after it appeared, run
    /// menu_android_local_run6) makes the element stale, so it is found again (up to 3 times).
    /// </summary>
    protected void ClickFresh(By locator, double timeout = 20)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                FindClickable(locator, timeout).Click();
                return;
            }
            catch (StaleElementReferenceException) when (attempt < 3)
            {
                Thread.Sleep(300);
            }
        }
    }

    protected bool IsVisible(By locator, double timeout = 10) => Waits.IsVisible(Driver, locator, timeout);

    protected bool Present(By locator)
    {
        IosSourceMode.Full(Driver);
        try
        {
            return Driver.FindElements(locator).Count > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Polls <paramref name="condition"/> until it holds or <paramref name="timeout"/> seconds passed (checked at least once).
    /// Conditions read the device (~0.1-0.2 s a read), so a short pause between reads is enough (was 300 ms).
    /// </summary>
    protected static bool WaitForCondition(Func<bool> condition, double timeout)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(100);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return false;
    }

    protected IReadOnlyList<AppiumElement> FindAll(By locator)
    {
        IosSourceMode.Full(Driver);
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
        IosSourceMode.Full(Driver);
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

    /// <summary>
    /// Element showing exactly <paramref name="text"/> (Android text, iOS label / name), surrounding spaces ignored: iOS
    /// labels may end with a space ("Passive ", "Click here "). Android uses a UiSelector (~140ms on the device vs ~350ms
    /// for an XPath over the whole tree).
    /// </summary>
    protected static By ByText(string text)
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            return new ByIosNSPredicate(
                $"label == {PredicateLiteral(text)} OR label == {PredicateLiteral(text + " ")} OR name == {PredicateLiteral(text)}");
        }

        // UiSelector never finds elements not visible to the user (allowInvisibleElements only applies to XPath).
        if (Core.Waits.InvisibleElementsIncluded)
        {
            return AppiumBy.XPath($"//*[normalize-space(@text)={XPathLiteral(text.Trim())}]");
        }

        return AppiumBy.AndroidUIAutomator($"new UiSelector().textMatches(\"^\\s*\\Q{UiSelectorText(text)}\\E\\s*$\")");
    }

    private static string XPathLiteral(string text) =>
        !text.Contains('\'') ? $"'{text}'"
        : !text.Contains('"') ? $"\"{text}\""
        : "concat('" + text.Replace("'", "', \"'\", '") + "')";

    /// <summary>Element whose text (Android) / label (iOS) starts with <paramref name="prefix"/>.</summary>
    protected static By ByTextStarting(string prefix) => TestHost.Platform == MobilePlatform.Ios
        ? new ByIosNSPredicate($"label BEGINSWITH {PredicateLiteral(prefix)}")
        : AppiumBy.AndroidUIAutomator($"new UiSelector().textStartsWith(\"{UiSelectorText(prefix)}\")");

    private static string UiSelectorText(string text) => text.Replace("\"", "\\\"");

    protected static string PredicateLiteral(string text) => "'" + text.Replace("\\", "\\\\").Replace("'", "\\'") + "'";

    /// <summary>
    /// iOS element whose name or label is <paramref name="text"/>. App 13.1.0 gives auth-screen elements ids as names
    /// (login_button_login, ...) and keeps the text in the label; 13.0.0 had the text in both.
    /// </summary>
    protected static By IosText(string text) =>
        new ByIosNSPredicate($"name == {PredicateLiteral(text)} OR label == {PredicateLiteral(text)}");

    /// <summary>Visible texts of the page (Android text / content-desc, iOS label) in page order, HTML-decoded and trimmed.</summary>
    protected List<string> PageTexts(string? source = null)
    {
        // Values containing a double quote are written with single quotes (text='... ("').
        var pattern = TestHost.Platform == MobilePlatform.Ios
            ? "<XCUIElementType\\w+[^>]*?\\blabel=(?:\"([^\"]*)\"|'([^']*)')[^>]*?\\bvisible=\"true\""
            : "<[\\w.]+[^>]*?\\b(?:text|content-desc)=(?:\"([^\"]+)\"|'([^']+)')";
        return Regex.Matches(source ?? PageSource(), pattern)
            .Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim())
            .Where(t => t.Length > 0)
            .ToList();
    }

    /// <summary>
    /// Android: the screen shows <paramref name="title"/> but its page source has no WebView. Some devices mark the
    /// WebView content as not visible to the user although it is on screen, so UiAutomator2 leaves it out
    /// (BrowserStack Samsung Galaxy S23 / Android 13: with allowInvisibleElements the full page is exposed with correct
    /// bounds, artifacts/discovery/wd). Always false on iOS.
    /// </summary>
    public bool IsWebContentHiddenFromAutomation(string title)
    {
        if (TestHost.Platform != MobilePlatform.Android)
        {
            return false;
        }

        var source = PageSource();
        return !source.Contains("android.webkit.WebView") && PageTexts(source).Contains(title);
    }

    /// <summary>Android: includes (or again leaves out) elements not marked visible to the user. No-op on iOS.</summary>
    public void IncludeInvisibleElements(bool include)
    {
        if (TestHost.Platform == MobilePlatform.Android &&
            Driver is OpenQA.Selenium.Appium.Android.Interfaces.IHasSettings settings)
        {
            settings.SetSetting("allowInvisibleElements", include);
            Waits.InvisibleElementsIncluded = include;
        }
    }

    /// <summary>True while the app under test is the foreground app (not Safari / Chrome / the launcher).</summary>
    public bool IsAppInForeground()
    {
        try
        {
            return Driver.GetAppState(TestHost.AppPackage) == OpenQA.Selenium.Appium.Enums.AppState.RunningInForeground;
        }
        catch
        {
            return PageSource().Contains(TestHost.AppPackage);
        }
    }

    /// <summary>Scrolls the current list or page back to its top.</summary>
    protected void ScrollListToTop()
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            for (var i = 0; i < 3; i++)
            {
                try
                {
                    Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = "down" });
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
                "new UiScrollable(new UiSelector().scrollable(true)).scrollToBeginning(10)"));
        }
        catch
        {
            // scrollToBeginning finds no element by design; the scroll still happened
        }
    }

    /// <summary>Taps the centre of the element twice in quick succession.</summary>
    protected void DoubleTapElement(By locator)
    {
        var element = Find(locator, 8);
        var x = element.Location.X + element.Size.Width / 2;
        var y = element.Location.Y + element.Size.Height / 2;
        TapXy(x, y);
        TapXy(x, y);
    }

    /// <summary>The top bar title: the topmost text below the status bar (Android TextView, iOS StaticText).</summary>
    public string TopBarTitle()
    {
        var height = Driver.Manage().Window.Size.Height;
        var texts = TestHost.Platform == MobilePlatform.Ios
            ? FindAll(new ByIosNSPredicate("type == 'XCUIElementTypeStaticText' AND visible == 1"))
            : FindAll(By.ClassName("android.widget.TextView"));
        return texts
            .Select(t => (Y: t.Location.Y, Text: (TestHost.Platform == MobilePlatform.Ios ? Attr(t, "label") : t.Text) ?? ""))
            .Where(t => t.Y > height * 0.04 && t.Y < height * 0.14 && t.Text.Trim().Length > 0)
            .OrderBy(t => t.Y)
            .Select(t => t.Text.Trim())
            .FirstOrDefault() ?? "";
    }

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

    /// <summary>
    /// A password field shows dots instead of its text. Android judges by the text: app 14.0.0 keeps password="true" while the
    /// visibility toggle shows the plain text, and older builds always showed dots when masked (discovery a14/t1-t2).
    /// </summary>
    protected static bool IsPasswordFieldMasked(AppiumElement element)
    {
        if (TestHost.Platform != MobilePlatform.Android)
        {
            return AttrLower(element, "password") == "true";
        }

        var text = Attr(element, "text") ?? "";
        return text.Contains('\u2022') || (text.Length == 0 && AttrLower(element, "password") == "true");
    }

    /// <summary>The password field shows <paramref name="expected"/> as plain text (no dots).</summary>
    protected static bool IsPasswordFieldShowing(AppiumElement element, string expected)
    {
        var value = (Attr(element, "text") ?? "").Trim();
        var plain = TestHost.Platform == MobilePlatform.Android ? !value.Contains('\u2022') : AttrLower(element, "password") == "false";
        return plain && value == expected;
    }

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

    /// <summary>
    /// On screen: Android only has on-screen elements in its tree; iOS also keeps off-screen ones (visible=false).
    /// </summary>
    protected bool IsOnScreen(By locator) => TestHost.Platform == MobilePlatform.Ios
        ? FindAll(locator).Any(e => e.Displayed)
        : Present(locator);

    /// <summary>
    /// iOS: swipes the first element found by <paramref name="locator"/> (in the tree also when off screen) into view,
    /// checking only that element after each swipe; true when it is then displayed. "mobile: scroll" with toVisible
    /// answered 200 without scrolling (menu_ios_bs_run7).
    /// </summary>
    protected bool ScrollIntoViewIos(By locator, int maxSwipes = 4)
    {
        var element = FindAll(locator).FirstOrDefault();
        if (element is null)
        {
            return false;
        }

        try
        {
            for (var i = 0; i <= maxSwipes; i++)
            {
                if (element.Displayed)
                {
                    if (i > 0)
                    {
                        Thread.Sleep(300);
                    }

                    return true;
                }

                if (i == maxSwipes)
                {
                    break;
                }

                var direction = element.Location.Y < 0 ? "down" : "up";
                Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = direction });
            }
        }
        catch (WebDriverException)
        {
            // stale or gone: the caller falls back
        }

        return false;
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

    /// <summary>
    /// Swipes up (quick flings) until <paramref name="locator"/> is on screen; false when it never showed. Measured on
    /// Android: 1 swipe (~0.7s) reveals the menu toggles / the last How-To guide where UiScrollable.scrollIntoView takes
    /// ~3s. A short pause lets the fling settle before the element is tapped.
    /// </summary>
    protected bool SwipeUpUntilShown(By locator, int maxSwipes = 3)
    {
        for (var i = 0; i <= maxSwipes; i++)
        {
            if (FindAll(locator).Any(e => e.Displayed))
            {
                if (i > 0)
                {
                    Thread.Sleep(400);
                }

                return true;
            }

            if (i < maxSwipes)
            {
                FastSwipeUp();
            }
        }

        return false;
    }

    /// <summary>Like <see cref="SwipeUpUntilShown"/>, swiping back towards the top of the list.</summary>
    protected bool SwipeDownUntilShown(By locator, int maxSwipes = 3)
    {
        for (var i = 0; i <= maxSwipes; i++)
        {
            if (FindAll(locator).Any(e => e.Displayed))
            {
                if (i > 0)
                {
                    Thread.Sleep(400);
                }

                return true;
            }

            if (i < maxSwipes)
            {
                FastSwipeDown();
            }
        }

        return false;
    }

    /// <summary>Quick finger swipe down (content moves down, towards the top of the list).</summary>
    protected void FastSwipeDown()
    {
        try
        {
            if (TestHost.Platform == MobilePlatform.Ios)
            {
                Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = "down" });
                return;
            }

            var size = Driver.Manage().Window.Size;
            var finger = new OpenQA.Selenium.Interactions.PointerInputDevice(OpenQA.Selenium.Interactions.PointerKind.Touch, "finger");
            var swipe = new OpenQA.Selenium.Interactions.ActionSequence(finger, 0);
            swipe.AddAction(finger.CreatePointerMove(OpenQA.Selenium.Interactions.CoordinateOrigin.Viewport,
                size.Width / 2, size.Height * 3 / 10, TimeSpan.Zero));
            swipe.AddAction(finger.CreatePointerDown(OpenQA.Selenium.Interactions.MouseButton.Left));
            swipe.AddAction(finger.CreatePointerMove(OpenQA.Selenium.Interactions.CoordinateOrigin.Viewport,
                size.Width / 2, size.Height * 8 / 10, TimeSpan.FromMilliseconds(150)));
            swipe.AddAction(finger.CreatePointerUp(OpenQA.Selenium.Interactions.MouseButton.Left));
            Driver.PerformActions(new List<OpenQA.Selenium.Interactions.ActionSequence> { swipe });
        }
        catch
        {
            // best-effort swipe
        }
    }

    /// <summary>
    /// Quick finger swipe up (content moves up) that lets the list fling. Android: a 150ms W3C swipe (~0.5s per call);
    /// two reach the end of the long FAQ list, which UiScrollable cannot (it stops half-way) and scroll gestures
    /// take ~1.8s each for. iOS: mobile: swipe.
    /// </summary>
    protected void FastSwipeUp()
    {
        try
        {
            if (TestHost.Platform == MobilePlatform.Ios)
            {
                Driver.ExecuteScript("mobile: swipe", new Dictionary<string, object> { ["direction"] = "up" });
                return;
            }

            var size = Driver.Manage().Window.Size;
            var finger = new OpenQA.Selenium.Interactions.PointerInputDevice(OpenQA.Selenium.Interactions.PointerKind.Touch, "finger");
            var swipe = new OpenQA.Selenium.Interactions.ActionSequence(finger, 0);
            swipe.AddAction(finger.CreatePointerMove(OpenQA.Selenium.Interactions.CoordinateOrigin.Viewport,
                size.Width / 2, size.Height * 8 / 10, TimeSpan.Zero));
            swipe.AddAction(finger.CreatePointerDown(OpenQA.Selenium.Interactions.MouseButton.Left));
            swipe.AddAction(finger.CreatePointerMove(OpenQA.Selenium.Interactions.CoordinateOrigin.Viewport,
                size.Width / 2, size.Height * 2 / 10, TimeSpan.FromMilliseconds(150)));
            swipe.AddAction(finger.CreatePointerUp(OpenQA.Selenium.Interactions.MouseButton.Left));
            Driver.PerformActions(new List<OpenQA.Selenium.Interactions.ActionSequence> { swipe });
        }
        catch
        {
            // best-effort swipe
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
    /// <param name="focus">False: no click first (Android sets the text without focus, so no keyboard opens).</param>
    protected bool TypeVerified(By locator, string text, int attempts = 3, bool focus = true)
    {
        LastTypedValue = "";
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            try
            {
                var element = Find(locator, 8);
                if (focus)
                {
                    try { element.Click(); } catch { /* focus best-effort */ }
                }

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
        (int, int, int, int)? bounds = null;
        try
        {
            bounds = ParseBounds(Attr(element, "bounds"));
        }
        catch
        {
            // iOS has no "bounds" attribute (500): use the element rect below
        }

        if (bounds is null)
        {
            var rect = element.Rect;
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return false;
            }

            TapXy(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            return true;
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
