using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// Controls every My Profile section shares (discovery 2026-12-09, artifacts/discovery/dp and ip): the bottom Back and
/// Next / Done buttons, the top back arrow, the question counter "Question N out of M", the "&lt;Section&gt; completed" dialog
/// with Continue and the "Leave this survey?" dialog with Leave / Continue. Messages are compared without a trailing
/// full stop (iOS ends them with one) and with any apostrophe or dash.
/// </summary>
public abstract class DemographicsPage : BasePage
{
    public const string LeaveTitle = "Leave this survey?";

    public const string LeaveText = "If you leave now, your answers won't be saved and you'll need to start again later.";

    public const string ThanksText = "Thanks for sharing your responses.";

    private static readonly Regex CounterPattern = new(@"^Question (\d+) out of (\d+)$");

    // Asking Appium whether the keyboard shows costs ~0.4s and these pages close it before almost every action (phase 1
    // run: 659 of 934 asks said "no"), so the state is remembered per driver:
    // Closed: not asked again. Unknown (new screen / app state): asked once. Typed: asked twice at most, as Android may
    // raise it a moment after typing (one "no" right after typing is not trusted; run dm_full1: after a "no" right after
    // typing, a later ask said "yes" 1 time in ~90, so asking on until it is seen cost ~70 s a run).
    private enum KeyboardState
    {
        Unknown,
        Closed,
        Typed,
        TypedAskedOnce,
    }

    private static readonly ConditionalWeakTable<AppiumDriver, StrongBox<KeyboardState>> KeyboardStates = new();

    private StrongBox<KeyboardState> Keyboard => KeyboardStates.GetValue(Driver, _ => new StrongBox<KeyboardState>(KeyboardState.Unknown));

    /// <summary>The keyboard may still be open after typing (iOS: not closed yet).</summary>
    protected bool KeyboardMayBeOpen => Keyboard.Value is KeyboardState.Typed or KeyboardState.TypedAskedOnce;

    /// <summary>Call before typing into or focusing a text field.</summary>
    protected void NoteKeyboardMayOpen() => Keyboard.Value = KeyboardState.Typed;

    /// <summary>
    /// Types into a text field. Android: without a click first, so no keyboard opens and none has to be checked for and
    /// closed (~1 s a field). Probe tp 11/12/2026 on Your details: same value, same validation message and the same leave
    /// question as typing after a click. iOS: focused first (text entry needs it there).
    /// </summary>
    protected bool TypeText(By locator, string text)
    {
        if (IsIos)
        {
            var keyboardOpen = KeyboardMayBeOpen;
            NoteKeyboardMayOpen();
            return TypeFocusedIos(locator, text, keyboardOpen);
        }

        return TypeVerified(locator, text, focus: false);
    }

    /// <summary>iOS: the value the last typed field showed right after typing (read from the same element).</summary>
    protected string? LastTypedIos { get; private set; }

    // iOS: the field the keyboard was left open on after typing, with the element and the value it showed.
    private static (string Locator, AppiumElement Element, string Value)? _focusedIos;

    /// <summary>iOS: the focused field is forgotten (screen opened again, keyboard closed).</summary>
    public static void ForgetFocusedElement() => _focusedIos = null;

    /// <summary>
    /// iOS: focus, clear and type, then read the value back from the same element (BasePage.TypeVerified finds the field
    /// again for that: one Appium round trip more per field). Retries until the value matches. When the keyboard is still
    /// open on the same field (values typed over each other), the shown value is deleted with backspaces and the new one
    /// typed in the same call: no lookup, click or clear (~1.5 s a value on BrowserStack, run dm_ios_yd10).
    /// </summary>
    private bool TypeFocusedIos(By locator, string text, bool keyboardOpen)
    {
        LastTypedIos = null;
        var key = locator.ToString();
        if (_focusedIos is { } focused && focused.Locator == key && keyboardOpen)
        {
            try
            {
                focused.Element.SendKeys(new string('\b', focused.Value.Length + 2) + text);
                var value = text.Length == 0 ? FieldValue(focused.Element) : Attr(focused.Element, "value") ?? "";
                if (text.Length == 0 ? value.Length == 0 : ValueMatches(value, text))
                {
                    LastTypedIos = value;
                    _focusedIos = (key, focused.Element, value);
                    return true;
                }
            }
            catch
            {
                // typed the usual way below
            }
        }

        _focusedIos = null;
        for (var attempt = 0; attempt < 3; attempt++)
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

                var value = FieldValue(element);
                LastTypedIos = value;
                if (text.Length == 0 ? value.Length == 0 : ValueMatches(value, text))
                {
                    _focusedIos = (key, element, value);
                    return true;
                }
            }
            catch
            {
                // retry with a fresh element
            }
        }

        return false;
    }

    /// <summary>The screen or app state changed (screen opened, app resumed): the keyboard is checked once again.</summary>
    public void ForgetKeyboardState()
    {
        if (Keyboard.Value == KeyboardState.Closed)
        {
            Keyboard.Value = KeyboardState.Unknown;
        }
    }

    /// <summary>
    /// After a bottom button (Next / Done / Back / Yes / No) was tapped. Android: the keyboard stays closed (every Android
    /// run so far: 254 of 254 asks after such a tap said "no"); iOS: checked once again.
    /// </summary>
    protected void KeyboardAfterButton()
    {
        if (IsIos)
        {
            ForgetKeyboardState();
        }
        else if (Keyboard.Value == KeyboardState.Unknown)
        {
            Keyboard.Value = KeyboardState.Closed;
        }
    }

    protected DemographicsPage(AppiumDriver driver) : base(driver)
    {
    }

    /// <summary>Screen title ("Your details", "Household", ...).</summary>
    protected abstract string Title { get; }

    protected static bool IsIos => TestHost.Platform == MobilePlatform.Ios;

    private static readonly By ToolbarDone = AppiumBy.XPath("//XCUIElementTypeToolbar//XCUIElementTypeButton[@name='Done']");

    // Android (Compose): Back / Next / Done are TextViews inside clickable Views whose enabled state counts.
    // iOS: Buttons named after their label; the keyboard toolbar also has a "Done", so toolbar buttons are left out.
    private const string NotInToolbar = "not(ancestor::XCUIElementTypeToolbar)";

    protected virtual By ScreenTitle => IsIos
        ? new ByIosNSPredicate($"type == 'XCUIElementTypeStaticText' AND label == {PredicateLiteral(Title)}")
        : ByText(Title);

    /// <summary>Bottom button "Back" (not the top arrow; on iOS both are Buttons named Back, the bottom one is last).</summary>
    protected virtual By BottomBack => IsIos
        ? AppiumBy.XPath($"(//XCUIElementTypeButton[@name='Back' and {NotInToolbar}])[last()]")
        : AppiumBy.XPath("//android.view.View[@clickable='true'][android.widget.TextView[@text='Back']]");

    /// <summary>Bottom primary button with this label ("Next" / "Done").</summary>
    protected virtual By BottomButton(string label) => IsIos
        ? AppiumBy.XPath($"//XCUIElementTypeButton[@name='{label}' and {NotInToolbar}]")
        : AppiumBy.XPath($"//android.view.View[@clickable='true'][android.widget.TextView[@text='{label}']]");

    /// <summary>The bottom button element whose enabled state counts (Android: the View around the label).</summary>
    protected virtual By BottomButtonContainer(string label) => IsIos
        ? BottomButton(label)
        : AppiumBy.XPath($"//android.view.View[android.widget.TextView[@text='{label}']]");

    protected virtual By DialogButton(string label) => IsIos
        ? new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label == {PredicateLiteral(label)}")
        : ByText(label);

    // ---------- Text matching ----------

    /// <summary>Text compared loosely: trimmed, any apostrophe / dash, no trailing full stop, no space before "?", single spaces.</summary>
    public static string Norm(string text) =>
        Regex.Replace(text.Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('\u2013', '-').Replace('\u2014', '-').Replace('\uFFFD', '\''), @"\s+", " ")
            .Replace(" ?", "?").Trim().TrimEnd('.').Trim();

    public static bool Same(string a, string b) => string.Equals(Norm(a), Norm(b), StringComparison.Ordinal);

    /// <summary>Visible texts of the screen, normalised (see <see cref="Norm"/>).</summary>
    public List<string> Texts() => PageTexts().Select(Norm).ToList();

    public bool ShowsText(string text, double timeout = 0) =>
        WaitForCondition(() => Texts().Contains(Norm(text)), timeout);

    public bool ShowsTextContaining(string part, double timeout = 0) =>
        WaitForCondition(() => Texts().Any(t => t.Contains(Norm(part), StringComparison.Ordinal)), timeout);

    private static readonly Regex MessagePattern = new(
        @"valid|must|between|Maximum|cannot|Cannot|does not|doesn't|Enter \d|at least|or older|or fewer",
        RegexOptions.Compiled);

    /// <summary>
    /// Validation messages shown on the screen (texts that read like one, questions and labels ending with "?" aside), for
    /// checks and failure reports.
    /// </summary>
    public List<string> Messages() => Texts()
        .Where(t => MessagePattern.IsMatch(t) && !t.EndsWith('?') && !SectionHints.Contains(t)).Distinct().ToList();

    // Fixed hints that read like a message (Android 14.0.0 (1798445344) shows this one above the Household adult cards).
    private static readonly HashSet<string> SectionHints = new(StringComparer.Ordinal) { "Persons aged 16 years or older" };

    // ---------- Screen ----------

    /// <summary>
    /// The section screen is shown: its title with Next or Done, and not My Profile (whose cards show the section titles too).
    /// </summary>
    public virtual bool IsDisplayed(double timeout = 10) => WaitForCondition(() => IsSectionScreen(Texts(), Title), timeout);

    /// <summary>Waits until the section shows its content instead of the loading placeholders.</summary>
    public virtual bool WaitUntilLoaded(double timeout) => true;

    private static bool IsSectionScreen(List<string> texts, string title) =>
        texts.Contains(Norm(title)) && !texts.Contains(Norm(MyProfilePage.PrivacyNote)) && (texts.Contains("Done") || texts.Contains("Next"));

    /// <summary>
    /// One read of the screen: the section whose screen is shown (null when none), and whether the leave question or a
    /// "&lt;Section&gt; completed" dialog is shown.
    /// </summary>
    public (string? Section, bool LeaveQuestion, string? CompletedDialog) SurveyState()
    {
        var texts = Texts();
        var completed = MyProfilePage.Sections.FirstOrDefault(s => texts.Contains($"{s} completed"));
        var section = MyProfilePage.Sections.FirstOrDefault(s => IsSectionScreen(texts, s));
        return (section, texts.Contains(Norm(LeaveTitle)), completed);
    }

    /// <summary>"Question N out of M" of the current page; (0, 0) when no counter is shown (Android: scrolled back to it first).</summary>
    public (int Number, int Total) Counter()
    {
        var counter = ReadCounter();
        if (counter == (0, 0) && IsIos)
        {
            // Scrolled down (e.g. to a person card) the counter stays in the tree as visible="false" (run dm_ios_hh1).
            counter = HiddenCounterIos(PageSource());
        }
        else if (counter == (0, 0))
        {
            ScrollQuestionToTop();
            counter = ReadCounter();
        }

        return counter;
    }

    private static (int Number, int Total) HiddenCounterIos(string source)
    {
        var match = Regex.Match(source, "label=\"Question (\\d+) out of (\\d+)\"");
        return match.Success ? (int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value)) : (0, 0);
    }

    private (int Number, int Total) ReadCounter()
    {
        foreach (var text in PageTexts())
        {
            var match = CounterPattern.Match(text);
            if (match.Success)
            {
                return (int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value));
            }
        }

        return (0, 0);
    }

    // ---------- Bottom buttons ----------

    /// <summary>Label of the primary bottom button ("Next" or "Done"), "" when neither is shown.</summary>
    public string PrimaryLabel() => PrimaryState().Label;

    /// <summary>
    /// The primary bottom button ("Next" / "Done", "" when neither is shown) and whether it is enabled. Android: one read of
    /// the page source instead of a lookup per label plus one for the enabled state.
    /// </summary>
    public (string Label, bool Enabled) PrimaryState()
    {
        CloseKeyboard();
        if (IsIos)
        {
            // One lookup for either button (was: Done, Next, then Next again with its enabled state; run dm_ios_em1).
            var button = FindAll(AppiumBy.XPath("//XCUIElementTypeButton[(@name='Done' or @name='Next') and not(ancestor::XCUIElementTypeToolbar)]")).FirstOrDefault();
            var label = button is null ? "" : Attr(button, "name") ?? "";
            return (label, button is not null && AttrLower(button, "enabled") == "true");
        }

        var views = XDocument.Parse(PageSource()).Descendants().Where(e => e.Name.LocalName == "android.view.View").ToList();
        foreach (var label in new[] { "Done", "Next" })
        {
            var view = views.FirstOrDefault(v => v.Elements().Any(c =>
                c.Name.LocalName == "android.widget.TextView" && (string?)c.Attribute("text") == label));
            if (view is not null)
            {
                return (label, (string?)view.Attribute("enabled") == "true");
            }
        }

        return ("", false);
    }

    /// <param name="closeKeyboard">
    /// False on iOS: the bottom buttons stay above the keyboard and show their state there (dm_ios_yd1 evidence
    /// refused_message_132607: number pad open, Done disabled).
    /// </param>
    public bool IsEnabled(string label, bool closeKeyboard = true)
    {
        if (closeKeyboard || !IsIos)
        {
            CloseKeyboard();
        }

        var button = FindAll(BottomButtonContainer(label)).FirstOrDefault();
        return button is not null && AttrLower(button, "enabled") == "true";
    }

    public bool IsPrimaryEnabled() => PrimaryState().Enabled;

    public void Tap(string label)
    {
        CloseKeyboard();
        FindClickable(BottomButton(label), 8).Click();
        WaitForSettledScreen();
        KeyboardAfterButton();
    }

    /// <summary>
    /// Taps the bottom button with this label once it is enabled (one lookup that waits, instead of a state read and a tap);
    /// false when it stays disabled for <paramref name="timeout"/> seconds.
    /// </summary>
    public bool TapWhenEnabled(string label, double timeout)
    {
        var locator = IsIos
            ? AppiumBy.XPath($"//XCUIElementTypeButton[@name='{label}' and @enabled='true' and {NotInToolbar}]")
            : AppiumBy.XPath($"//android.view.View[@clickable='true' and @enabled='true'][android.widget.TextView[@text='{label}']]");
        AppiumElement button;
        try
        {
            button = Find(locator, timeout);
        }
        catch (WebDriverTimeoutException)
        {
            return false;
        }

        button.Click();
        WaitForSettledScreen();
        KeyboardAfterButton();
        return true;
    }

    /// <summary>Taps Next or Done, whichever is shown.</summary>
    public void TapPrimary() => Tap(PrimaryLabel() is { Length: > 0 } label ? label : "Next");

    public void TapBottomBack()
    {
        CloseKeyboard();
        FindClickable(BottomBack, 8).Click();
        WaitForSettledScreen();
        KeyboardAfterButton();
    }

    /// <summary>
    /// After an element click (UiAutomator2 waits for the app to idle): Android waits until two page reads in a row match
    /// instead of a fixed 600 ms (probe wt 10/12/2026: the next question was in the tree at the first read, ~190 ms after the
    /// click returned, and unchanged at the second, ~350 ms). Screens that change later (a dialog after saving) are waited
    /// for by their callers. iOS: a fixed wait (page reads are slow there).
    /// </summary>
    protected void WaitForSettledScreen(double maxSeconds = 2)
    {
        if (IsIos)
        {
            Thread.Sleep(600);
            return;
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var previous = PageSource();
        while (watch.Elapsed.TotalSeconds < maxSeconds)
        {
            var now = PageSource();
            if (now == previous)
            {
                return;
            }

            previous = now;
        }
    }

    /// <summary>Top-left back arrow of the screen (Android: an unlabelled icon at the same place on every section).</summary>
    public void TapTopBack()
    {
        CloseKeyboard();
        if (IsIos)
        {
            IosTapNavBack();
        }
        else
        {
            // The unlabelled arrow sits on the title's line: its height is taken from the title (a fixed y of the local
            // device missed it on the BrowserStack Galaxy S23, run dm_abs_a1).
            var size = ScreenSize();
            var title = FindAll(ByText(Title)).Select(e => ParseBounds(Attr(e, "bounds"))).Where(b => b is not null)
                .OrderBy(b => b!.Value.Y1).FirstOrDefault();
            var y = title is { } t && t.Y2 < size.Height / 4 ? (t.Y1 + t.Y2) / 2 : size.Height * 189 / 2376;
            TapXy(size.Width * 80 / 1080, y);
        }

        // Callers wait for what follows (the leave question or My Profile, see AsksToLeave) instead of a fixed 600 ms.
        KeyboardAfterButton();
    }

    /// <summary>
    /// After a back tap: true once the leave question shows, false once no section screen is shown any more (or after
    /// <paramref name="timeout"/> seconds). Returns as soon as either is seen, so a back without changes costs no fixed
    /// wait for a question that never comes (was a 2 s wait each time).
    /// </summary>
    public bool AsksToLeave(double timeout = 4)
    {
        var asked = false;
        WaitForCondition(() =>
        {
            var texts = Texts();
            asked = texts.Contains(Norm(LeaveTitle));
            return asked || ShowsMyProfile(texts);
        }, timeout);
        return asked;
    }

    /// <summary>My Profile is shown: its privacy note or banner, or two section titles without a survey's Next / Done.</summary>
    private static bool ShowsMyProfile(List<string> texts) =>
        texts.Contains(Norm(MyProfilePage.PrivacyNote)) || MyProfilePage.Banners.Keys.Any(b => texts.Contains(Norm(b))) ||
        (MyProfilePage.Sections.Count(texts.Contains) >= 2 && !texts.Contains("Next") && !texts.Contains("Done"));

    /// <summary>Android phone back button; false on iOS (no back button).</summary>
    public bool TapPhoneBack()
    {
        if (TestHost.Platform != MobilePlatform.Android)
        {
            return false;
        }

        CloseKeyboard();
        SafeBack();
        KeyboardAfterButton();
        return true;
    }

    // ---------- Dialogs ----------

    /// <summary>
    /// Seconds to wait for "&lt;Section&gt; completed" after Done: the stage server sometimes shows its save spinner for
    /// more than 30 s (runs dm_and_rs1/rs2 12/12/2026: Household save spinner up to ~45 s, the dialog came afterwards).
    /// </summary>
    public const double SaveTimeout = 60;

    /// <summary>"&lt;Section&gt; completed" dialog shown within <paramref name="timeout"/> seconds.</summary>
    public bool IsCompletedDialogShown(double timeout = 10) =>
        ShowsText($"{Title} completed", timeout);

    /// <summary>The thanks line of the completed dialog as shown ("" when not shown).</summary>
    public string CompletedDialogText() =>
        PageTexts().FirstOrDefault(t => t.StartsWith("Thanks for sharing", StringComparison.Ordinal)) ?? "";

    /// <summary>
    /// Taps a dialog button (Android: at its centre, as the label itself is not clickable) and waits until the dialog is
    /// gone (was a fixed 800 ms); when the button leads off the section (Leave, Continue of "&lt;Section&gt; completed"),
    /// also until the section screen is gone, so the next read does not see the old screen.
    /// </summary>
    public void TapDialog(string label)
    {
        var completed = Texts().Any(IsCompletedTitle);
        var leavesSection = completed || label == "Leave";
        var button = Find(DialogButton(label), 8);
        if (IsIos || !TapElementCenter(button))
        {
            button.Click();
        }

        WaitForCondition(() =>
        {
            var texts = Texts();
            var dialogShown = texts.Contains(Norm(LeaveTitle)) || texts.Any(IsCompletedTitle) || (label == "OK" && texts.Contains("OK"));
            return !dialogShown && (!leavesSection || ShowsMyProfile(texts));
        }, 4);
        KeyboardAfterButton();
    }

    private static bool IsCompletedTitle(string text) => MyProfilePage.Sections.Any(s => text == $"{s} completed");

    public bool IsLeaveDialogShown(double timeout = 3) => ShowsText(LeaveTitle, timeout);

    public bool LeaveDialogHasItsTexts() =>
        ShowsText(LeaveTitle) && ShowsText(LeaveText) && Present(DialogButton("Leave")) && Present(DialogButton("Continue"));

    /// <summary>
    /// The button of the "&lt;Section&gt; completed" dialog (one read): "Continue" (back to My Profile) when the section was
    /// opened from My Profile, "Done" (to Home) when it was opened from the update reminder popup; "" when neither is shown.
    /// Android: only the dialog is in the tree while it shows (ut/t25, t32_2), so the bottom bar's Done does not count.
    /// </summary>
    public string CompletedDialogButton()
    {
        var texts = Texts();
        return new[] { "Continue", "Done" }.FirstOrDefault(texts.Contains) ?? "";
    }

    /// <summary>Taps a button of the completed dialog without waiting for My Profile (Done of the popup flow leads to Home).</summary>
    public void TapCompletedDialogButton(string label)
    {
        var button = Find(DialogButton(label), 8);
        if (IsIos || !TapElementCenter(button))
        {
            button.Click();
        }
    }

    // ---------- Option cards (choice questions) ----------

    /// <summary>A choice card on screen: its label, whether it is selected, its bounds and whether it is fully shown.</summary>
    protected sealed record OptionCard(string Label, bool Selected, int X1, int Y1, int X2, int Y2, bool FullyShown);

    /// <summary>Labels of the choice cards of the question, top to bottom (the list is scrolled through).</summary>
    public List<string> Options() => ScanOptions(withSelection: false, stopAtSelected: false).Select(c => c.Label).ToList();

    /// <summary>Labels of the selected choice cards (Android: by the teal tick of the card, which the tree does not expose).</summary>
    public List<string> SelectedOptions() =>
        ScanOptions(withSelection: true, stopAtSelected: false).Where(c => c.Selected).Select(c => c.Label).ToList();

    /// <summary>Labels of the choice cards and of the selected ones, from one scan of the question.</summary>
    public (List<string> Options, List<string> Selected) OptionsAndSelection()
    {
        var cards = ScanOptions(withSelection: true, stopAtSelected: false);
        return (cards.Select(c => c.Label).ToList(), cards.Where(c => c.Selected).Select(c => c.Label).ToList());
    }

    /// <summary>The selected choice of a single-choice question ("" when none).</summary>
    public string SelectedOption() =>
        ScanOptions(withSelection: true, stopAtSelected: true).FirstOrDefault(c => c.Selected)?.Label ?? "";

    /// <summary>Taps the choice card with this label (scrolled into view; Android: a tap at the card's centre).</summary>
    public void Pick(string option)
    {
        CloseKeyboard();
        if (IsIos)
        {
            var locator = new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label == {PredicateLiteral(option)}");
            ScrollIntoViewIos(locator);
            Find(locator, 8).Click();
            Thread.Sleep(500);
            return;
        }

        var card = AppiumBy.XPath($"//android.view.View[@clickable='true'][.//android.widget.TextView[@text={XPathText(option)}]]");
        if (!SwipeUpUntilShown(card, 3))
        {
            ScrollQuestionToTop();
            SwipeUpUntilShown(card, 3);
        }

        var element = Find(card, 8);
        var (_, height) = ScreenSize();
        var bounds = ParseBounds(Attr(element, "bounds"));
        if (bounds is { } b && b.Y2 >= ContentBottom())
        {
            DragUp(b.Y2 - (int)(height * 0.6));
            element = Find(card, 8);
        }

        if (!TapElementCenter(element))
        {
            element.Click();
        }

        // The tick was drawn by the first screenshot after the tap (probe wt 10/12/2026) and the next click waits for the
        // app to idle, so only a short pause is left here (was 500 ms).
        Thread.Sleep(150);
    }

    private List<OptionCard> ScanOptions(bool withSelection, bool stopAtSelected)
    {
        CloseKeyboard();
        if (IsIos)
        {
            return IosOptionCards();
        }

        ScrollQuestionToTop();
        var found = new List<OptionCard>();
        var previous = "";
        var dragged = false;
        for (var pass = 0; pass < 8; pass++)
        {
            var screen = AndroidOptionCards(withSelection);
            foreach (var card in screen)
            {
                var index = found.FindIndex(c => c.Label == card.Label);
                if (index < 0)
                {
                    found.Add(card);
                }
                else if (!found[index].FullyShown && card.FullyShown)
                {
                    found[index] = card;
                }
            }

            if (stopAtSelected && found.Any(c => c.Selected && c.FullyShown))
            {
                break;
            }

            var key = string.Join("|", screen.Select(c => $"{c.Label}@{c.Y1}"));
            if (key == previous || ListEndsOnScreen(screen)
                || (LastOption is { } last && found.Any(c => c.Label == last && c.FullyShown)))
            {
                break;
            }

            previous = key;
            DragUp(ScreenSize().Height * 35 / 100);
            dragged = true;
        }

        if (dragged)
        {
            ScrollQuestionToTop();
        }

        return found;
    }

    /// <summary>
    /// The last card on screen leaves room for one more card above the bottom buttons, so no card is hidden below it (only
    /// cards on screen are in the tree): no drag is needed to find the rest of the list.
    /// </summary>
    private bool ListEndsOnScreen(List<OptionCard> screen)
    {
        if (screen.Count == 0)
        {
            return false;
        }

        var last = screen.MaxBy(c => c.Y2)!;
        var (_, height) = ScreenSize();
        return last.Y2 + (last.Y2 - last.Y1) * 3 / 2 < ContentBottom();
    }

    /// <summary>Android choice cards on screen: clickable Views spanning the width (≥ 100 px high) with a text inside.</summary>
    private List<OptionCard> AndroidOptionCards(bool withSelection)
    {
        var source = PageSource();
        var shot = withSelection ? PngImage.Decode(Driver.GetScreenshot().AsByteArray) : null;
        var (width, height) = ScreenSize();
        var cards = new List<OptionCard>();
        foreach (var element in XDocument.Parse(source).Descendants())
        {
            if ((string?)element.Attribute("clickable") != "true" || ParseBounds((string?)element.Attribute("bounds")) is not { } b)
            {
                continue;
            }

            if (b.X1 > width * 60 / 1080 || b.X2 < width * 900 / 1080 || b.Y2 - b.Y1 < height * 100 / 2376)
            {
                continue;
            }

            var label = element.Descendants().Select(d => ((string?)d.Attribute("text") ?? "").Trim()).FirstOrDefault(t => t.Length > 0);
            if (label is null)
            {
                continue;
            }

            // Cards cut by the title area or the bottom buttons are judged again once fully shown.
            var fully = b.Y1 > ContentTop() && b.Y2 < ContentBottom();
            var selected = shot is not null && fully && HasTealTick(shot, b.X1, (b.Y1 + b.Y2) / 2, width);
            cards.Add(new OptionCard(label, selected, b.X1, b.Y1, b.X2, b.Y2, fully));
        }

        return cards;
    }

    /// <summary>The teal tick / filled circle of a selected card, 52-102 px (at 1080 wide) right of its left edge.</summary>
    private static bool HasTealTick(PngImage shot, int cardX1, int centreY, int screenWidth)
    {
        var scale = shot.Width / (double)screenWidth;
        var y = Math.Min(shot.Height - 1, (int)(centreY * scale));
        var from = (int)((cardX1 + screenWidth * 52 / 1080) * scale);
        var to = (int)((cardX1 + screenWidth * 102 / 1080) * scale);
        for (var x = from; x < Math.Min(to, shot.Width); x += 2)
        {
            var (r, g, b) = shot.Pixel(x, y);
            if (r < 120 && g > 150 && b > 150)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>iOS choice cards: Buttons at least 300 pt wide (value "1" when selected), in document order.</summary>
    private List<OptionCard> IosOptionCards() => IosOptionCards(XDocument.Parse(PageSource()));

    private static List<OptionCard> IosOptionCards(XDocument source)
    {
        var cards = new List<OptionCard>();
        foreach (var element in source.Descendants("XCUIElementTypeButton"))
        {
            var label = ((string?)element.Attribute("label") ?? "").Trim();
            if (label.Length == 0 || !int.TryParse((string?)element.Attribute("width"), out var w) || w < 300)
            {
                continue;
            }

            int.TryParse((string?)element.Attribute("x"), out var x);
            int.TryParse((string?)element.Attribute("y"), out var y);
            int.TryParse((string?)element.Attribute("height"), out var h);
            cards.Add(new OptionCard(label, (string?)element.Attribute("value") == "1", x, y, x + w, y + h, true));
        }

        return cards;
    }

    /// <summary>iOS: what a survey screen shows, read from one page source.</summary>
    protected sealed record IosScreen(
        List<string> Texts,
        List<OptionCard> Cards,
        bool HasTextField,
        string TextValue,
        string TextPlaceholder,
        string Primary,
        bool PrimaryEnabled,
        (int Number, int Total) Counter);

    /// <summary>
    /// iOS: the texts (visible labels, as <see cref="Texts"/>), choice cards, first text field, bottom button and question
    /// counter from one page source: a survey screen cost 3-4 page sources and ~8 lookups before (run dm_ios_em1, ~20
    /// commands a question).
    /// </summary>
    protected IosScreen ReadIosScreen()
    {
        var source = XDocument.Parse(PageSource());
        var all = source.Descendants().ToList();
        var texts = all.Where(e => (string?)e.Attribute("visible") == "true")
            .Select(e => ((string?)e.Attribute("label") ?? "").Trim()).Where(l => l.Length > 0).Select(Norm).ToList();
        var field = all.FirstOrDefault(e => e.Name.LocalName == "XCUIElementTypeTextField");
        var value = ((string?)field?.Attribute("value") ?? "").Trim();
        var placeholder = ((string?)field?.Attribute("placeholderValue") ?? "").Trim();
        var primary = all.FirstOrDefault(e => e.Name.LocalName == "XCUIElementTypeButton"
            && (string?)e.Attribute("name") is "Done" or "Next"
            && !e.Ancestors().Any(a => a.Name.LocalName == "XCUIElementTypeToolbar"));
        var counter = texts.Select(t => CounterPattern.Match(t)).FirstOrDefault(m => m.Success);
        var shownCounter = counter is null
            ? all.Select(e => CounterPattern.Match(((string?)e.Attribute("label") ?? "").Trim())).FirstOrDefault(m => m.Success)
            : counter;
        return new IosScreen(
            texts,
            IosOptionCards(source),
            field is not null,
            placeholder.Length > 0 && value == placeholder ? "" : value,
            placeholder,
            (string?)primary?.Attribute("name") ?? "",
            (string?)primary?.Attribute("enabled") == "true",
            shownCounter is null ? (0, 0) : (int.Parse(shownCounter.Groups[1].Value), int.Parse(shownCounter.Groups[2].Value)));
    }

    /// <summary>
    /// iOS: taps a choice card read from <paramref name="screen"/> (scrolled into view only when it is not on screen above
    /// the bottom buttons). Its selection shows in the next screen read: no fixed wait (Pick waited 500 ms).
    /// </summary>
    protected void PickIos(IosScreen screen, string option)
    {
        var card = screen.Cards.FirstOrDefault(c => Same(c.Label, option));
        var locator = new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label == {PredicateLiteral(card?.Label ?? option)}");
        if (card is null || card.Y1 < 0 || card.Y2 > ScreenSize().Height * 0.85)
        {
            ScrollIntoViewIos(locator);
        }

        Find(locator, 8).Click();
    }

    /// <summary>iOS: taps the bottom Next or Done (not the keyboard toolbar's).</summary>
    protected void TapPrimaryIos(string label)
    {
        CloseKeyboard();
        Find(BottomButtonContainer(label), 8).Click();
        KeyboardAfterButton();
    }

    // ---------- Scrolling ----------

    /// <summary>The window size (read once per driver: it does not change during a run).</summary>
    protected (int Width, int Height) ScreenSize()
    {
        var size = WindowSizes.GetValue(Driver, d => new StrongBox<System.Drawing.Size>(d.Manage().Window.Size)).Value;
        return (size.Width, size.Height);
    }

    private static readonly ConditionalWeakTable<AppiumDriver, StrongBox<int>> ContentBottoms = new();

    /// <summary>
    /// Android: the last y above the bottom bar (Back / Next and the fade above them), read once per driver from the
    /// bottom Back. A card cut by the bar ends at the bar, which is above a fixed 82% of the height on the BrowserStack
    /// Galaxy S23 (probe ab/h0: "I live with others..." cut at 1917 of 2340), so it was not scrolled up and the tap was lost.
    /// </summary>
    protected int ContentBottom()
    {
        if (ContentBottoms.TryGetValue(Driver, out var known))
        {
            return known.Value;
        }

        var height = ScreenSize().Height;
        var back = FindAll(BottomBack).Select(e => ParseBounds(Attr(e, "bounds"))).FirstOrDefault(b => b is not null);
        if (back is not { } b || b.Y1 < height / 2)
        {
            return height * 82 / 100;
        }

        var bottom = b.Y1 - height * 25 / 1000;
        ContentBottoms.AddOrUpdate(Driver, new StrongBox<int>(bottom));
        return bottom;
    }

    private static readonly ConditionalWeakTable<AppiumDriver, StrongBox<int>> ContentTops = new();

    /// <summary>
    /// Android: the first y below the screen's top bar (title line and its divider), read once per driver from the
    /// section title. Content scrolled above it is hidden behind the bar and left out of the tree: a fixed 12% of the
    /// height fit the local device but not the BrowserStack Galaxy S23, whose bar ends at ~16% (run dm_abs_a2: list options
    /// and questions were missed).
    /// </summary>
    protected int ContentTop()
    {
        if (ContentTops.TryGetValue(Driver, out var known))
        {
            return known.Value;
        }

        var height = ScreenSize().Height;
        var title = FindAll(ByText(Title)).Select(e => ParseBounds(Attr(e, "bounds"))).Where(b => b is not null)
            .OrderBy(b => b!.Value.Y1).FirstOrDefault();
        if (title is not { } t || t.Y2 > height / 4)
        {
            return height * 12 / 100;
        }

        var top = t.Y2 + (t.Y2 - t.Y1) + height / 100;
        ContentTops.AddOrUpdate(Driver, new StrongBox<int>(top));
        return top;
    }

    /// <summary>The text at the top of a question (Android: shown again by <see cref="ScrollQuestionToTop"/>).</summary>
    protected virtual By TopMarker => ByTextStarting("Question ");

    private static readonly By AnswersScroll = AppiumBy.XPath("//android.widget.ScrollView");

    /// <summary>The last option of the page's list, when fixed: a scan stops once it is seen (no drag to find the end).</summary>
    protected virtual string? LastOption => null;

    /// <summary>
    /// Brings the top of the question (its counter) back on screen (nothing to do when it is shown). Android: a fast fling
    /// (settled before the check) is tried first, as UiScrollable.scrollToBeginning costs ~1.4 s a call (run dm_shop1).
    /// </summary>
    protected void ScrollQuestionToTop()
    {
        // Android 14.0.0 (1798445344): the question stays above a ScrollView holding the answers, so a shown question no
        // longer means the answers are scrolled to their top (probe pb s01-s05: "Asda" was never found again).
        if (!IsIos && FindAll(AnswersScroll).FirstOrDefault() is { } scroll)
        {
            // scrollGesture says whether it can scroll more: no element lookup with the implicit wait (UiScrollable's
            // scrollToBeginning cost ~5.9 s a call, run dm_and_v14_full1).
            for (var i = 0; i < 6; i++)
            {
                var more = Driver.ExecuteScript("mobile: scrollGesture", new Dictionary<string, object>
                {
                    ["elementId"] = scroll.Id,
                    ["direction"] = "up",
                    ["percent"] = 1.0,
                });
                if (more is not true)
                {
                    break;
                }
            }

            return;
        }

        if (!IsIos && FindAll(TopMarker).Any(e => e.Displayed))
        {
            return;
        }

        if (!IsIos)
        {
            for (var i = 0; i < 2; i++)
            {
                FastSwipeDown();
                WaitForSettledScreen();
                if (FindAll(TopMarker).Any(e => e.Displayed))
                {
                    return;
                }
            }
        }

        ScrollListToTop();
        if (!IsIos && !SwipeDownUntilShown(TopMarker, 2))
        {
            SwipeDownUntilShown(ScreenTitle, 2);
        }
    }

    /// <summary>
    /// Android: a slow drag that moves the content up by about <paramref name="pixels"/> without a fling, so nothing is
    /// skipped between two reads of the screen. iOS: a swipe.
    /// </summary>
    protected void DragUp(int pixels) => Drag(pixels, up: true);

    /// <summary>Like <see cref="DragUp"/>, moving the content down (towards the top of the list).</summary>
    protected void DragDown(int pixels) => Drag(pixels, up: false);

    private void Drag(int pixels, bool up)
    {
        if (IsIos)
        {
            if (up)
            {
                FastSwipeUp();
            }
            else
            {
                FastSwipeDown();
            }

            return;
        }

        var (width, height) = ScreenSize();
        var distance = Math.Min(height * 60 / 100, Math.Max(60, pixels));
        var from = up ? height * 78 / 100 : height * 18 / 100;
        if (!up && FindAll(AnswersScroll).Select(e => ParseBounds(Attr(e, "bounds"))).FirstOrDefault(b => b is not null) is { } scroll)
        {
            // Android 14.0.0: 18% is on the fixed question above the answers, where a drag moves nothing (run dm_and_v14_r3).
            from = Math.Max(from, scroll.Y1 + height * 2 / 100);
            distance = Math.Min(distance, height * 95 / 100 - from);
        }

        var to = up ? from - distance : from + distance;
        var finger = new OpenQA.Selenium.Interactions.PointerInputDevice(OpenQA.Selenium.Interactions.PointerKind.Touch, "finger");
        var drag = new OpenQA.Selenium.Interactions.ActionSequence(finger, 0);
        drag.AddAction(finger.CreatePointerMove(OpenQA.Selenium.Interactions.CoordinateOrigin.Viewport, width / 2, from, TimeSpan.Zero));
        drag.AddAction(finger.CreatePointerDown(OpenQA.Selenium.Interactions.MouseButton.Left));
        drag.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(50)));
        // Probe 11/12/2026 (Household question 4, 500 px): 80/600/200 ms moved 476-483 px in 0.99 s, 50/250/150 ms moved
        // 467-476 px in 0.56 s; neither moved on afterwards.
        drag.AddAction(finger.CreatePointerMove(OpenQA.Selenium.Interactions.CoordinateOrigin.Viewport, width / 2, to, TimeSpan.FromMilliseconds(250)));
        // Holding still before lifting the finger stops any fling, so the list does not move after the drag.
        drag.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(150)));
        drag.AddAction(finger.CreatePointerUp(OpenQA.Selenium.Interactions.MouseButton.Left));
        try
        {
            Driver.PerformActions(new List<OpenQA.Selenium.Interactions.ActionSequence> { drag });
        }
        catch
        {
            // best-effort drag
        }

        Thread.Sleep(100);
    }

    protected static string XPathText(string text) =>
        !text.Contains('\'') ? $"'{text}'" : !text.Contains('"') ? $"\"{text}\"" : "concat('" + text.Replace("'", "', \"'\", '") + "')";

    // ---------- Keyboard ----------

    /// <summary>
    /// Closes the keyboard. Android: Back while the keyboard shows only closes it. iOS: the number pad has no return key,
    /// so the "Done" of the keyboard toolbar is tapped, else the title area.
    /// </summary>
    public void CloseKeyboard()
    {
        var state = Keyboard;
        if (state.Value == KeyboardState.Closed)
        {
            return;
        }

        // iOS right after typing: the keyboard toolbar's Done is looked for first (one call instead of asking Appium
        // whether the keyboard shows and then looking for it; run dm_ios_yd3: 41 of 54 asks were followed by that tap).
        // The date field's number pad has no toolbar: then the title area is tapped at once (harmless when no keyboard
        // shows; run dm_ios_yd7 asked, looked for the toolbar again and read the window size each time, ~0.5 s).
        if (IsIos && state.Value == KeyboardState.Typed)
        {
            state.Value = KeyboardState.Closed;
            var done = FindAll(ToolbarDone).FirstOrDefault();
            if (done is not null)
            {
                done.Click();
            }
            else
            {
                TapTitleArea();
            }

            Thread.Sleep(300);
            return;
        }

        if (!KeyboardShown())
        {
            state.Value = state.Value == KeyboardState.Typed ? KeyboardState.TypedAskedOnce : KeyboardState.Closed;
            return;
        }

        state.Value = KeyboardState.Closed;
        if (TestHost.Platform == MobilePlatform.Android)
        {
            // The keyboard was just seen: Back only closes it (DismissKeyboardIfNeeded would ask Appium a second time).
            // UiAutomator's pressBack already waits for the window to change, so only a short pause is left (was 300 ms).
            Driver.Navigate().Back();
            Thread.Sleep(120);
            return;
        }

        var toolbarDone = FindAll(ToolbarDone).FirstOrDefault();
        if (toolbarDone is not null)
        {
            toolbarDone.Click();
        }
        else
        {
            TapTitleArea();
        }

        Thread.Sleep(300);
    }

    private static readonly ConditionalWeakTable<AppiumDriver, StrongBox<System.Drawing.Size>> WindowSizes = new();

    /// <summary>iOS: taps the empty area beside the screen title (closes the keyboard; the window size is read once).</summary>
    private void TapTitleArea()
    {
        var box = WindowSizes.GetValue(Driver, d => new StrongBox<System.Drawing.Size>(d.Manage().Window.Size));
        TapXy(box.Value.Width * 3 / 4, box.Value.Height * 135 / 874);
    }

    /// <summary>
    /// Waits until one of the texts is shown (one page source per poll) and returns it; null when none showed up.
    /// </summary>
    public string? WaitForAnyText(double timeout, params string[] texts)
    {
        string? found = null;
        WaitForCondition(() =>
        {
            var shown = Texts();
            found = texts.FirstOrDefault(t => shown.Contains(Norm(t)));
            return found is not null;
        }, timeout);
        return found;
    }
}
