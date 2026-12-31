using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>Where a How-To button took the user.</summary>
public enum TutorialLanding
{
    Unknown,
    HowToList,
    Online,
    Camera,
    WeeklyChallenge,
}

/// <summary>
/// Menu -> Tutorials: How-To (the "How Shoppix works" walkthrough and 8 guide pages, some ending with a button) and
/// Watch videos (artifacts/discovery/ma/howto, ma/cta, mi/howto, mi/cta).
/// </summary>
public abstract class TutorialsPage : BasePage
{
    public const string Walkthrough = "How Shoppix works";

    public static readonly string[] Guides =
    {
        Walkthrough, "Sending receipts", "Snap receipts", "Forward email receipts", "Passive", "Upload digital receipts",
        "Complete surveys", "Get rewards", "Shoppix challenge",
    };

    /// <summary>Titles of the 4 walkthrough pages.</summary>
    public static readonly string[] WalkthroughTitles =
        { "We are Shoppix!", "Send your receipts, your way", "More ways to earn", "Swap tokens" };

    /// <summary>Buttons at the end of the guide pages.</summary>
    public static readonly string[] GuideButtons = { "Get Tokens", "Start snapping", "Start the challenge" };

    /// <summary>The Shoppix challenge guide steps as iOS shows them.</summary>
    public static readonly string[] ChallengeSteps =
    {
        "Step 1: Snap or forward a receipt", "Step 2: Instant cards: scratch now", "Step 3: Weekly cards: scratch next week",
        "Step 4: Don't let them expire",
    };

    private static readonly Regex DaysLeft = new(@"^\d+ Days? left$");
    private static readonly Regex DayLabel = new("^(MON|TUE|WED|THU|FRI|SAT|SUN)$");

    protected TutorialsPage(AppiumDriver driver) : base(driver)
    {
    }

    protected abstract By BackButton { get; }

    /// <summary>
    /// True when <paramref name="source"/> shows the camera flow: the camera permission request (Android's own dialog,
    /// the app's sheet on iOS) or the camera preview of a device that already granted the camera.
    /// </summary>
    protected abstract bool IsCameraFlow(string source, List<string> texts);

    /// <summary>Button that leaves the camera permission request without granting it.</summary>
    protected abstract By CameraPermissionCancel { get; }

    /// <summary>The embedded video player of a video page.</summary>
    protected abstract By VideoPlayer { get; }

    // "Watch videos" is also the title of the video list: Tutorials is the screen with both rows and no guide.
    public bool IsTutorialsDisplayed(double timeout = 8) => WaitForCondition(
        () => Present(ByText("Watch videos")) && Present(ByText("How-To")) && !Present(ByText(Walkthrough)), timeout);

    public void OpenHowTo() => FindClickable(ByText("How-To"), 8).Click();

    public void OpenWatchVideos() => FindClickable(ByText("Watch videos"), 8).Click();

    /// <summary>The How-To list: its title plus at least one guide, and not the walkthrough (it has Skip / Explore).</summary>
    public bool IsHowToListDisplayed(double timeout = 8) => WaitForCondition(() => IsHowToList(PageTexts()), timeout);

    private static bool IsHowToList(List<string> texts) =>
        texts.Contains("How-To") && Guides.Any(texts.Contains) && !texts.Contains("Skip") && !texts.Contains("Explore");

    /// <summary>Guides that are not listed on How-To (the list is read from its top to its bottom).</summary>
    public List<string> MissingGuides()
    {
        if (!IsOnScreen(ByText(Guides[0])))
        {
            ScrollListToTop();
        }

        var seen = new HashSet<string>(PageTexts());
        for (var i = 0; i < 3 && !Guides.All(seen.Contains); i++)
        {
            ScrollDown();
            seen.UnionWith(PageTexts());
        }

        ScrollListToTop();
        // "Passive" is listed only for accounts with passive switched on (Statsig): akashtesting@test.com lists it, the
        // rewards account does not (14.0.0 (1798455111), run sanity_v14_1229 and probe r14).
        Console.WriteLine($"How-To Passive guide: {(seen.Contains(PassiveGuide) ? "listed" : "not listed (passive is off for this account)")}");
        return Guides.Where(g => g != PassiveGuide && !seen.Contains(g)).ToList();
    }

    public const string PassiveGuide = "Passive";

    public void OpenGuide(string guide)
    {
        // Quick swipe first (~0.6s for the last guide vs ~3s for UiScrollable); ScrollToText for guides above the screen.
        if ((TestHost.Platform != MobilePlatform.Ios || !ScrollIntoViewIos(ByText(guide))) && !SwipeUpUntilShown(ByText(guide), 2))
        {
            ScrollToText(guide);
        }

        FindClickable(ByText(guide), 8).Click();
    }

    /// <summary>Walkthrough page number (1-4) shown, 0 when no walkthrough page is shown.</summary>
    public int WalkthroughPage(double timeout = 6)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            var texts = PageTexts();
            var index = Array.FindIndex(WalkthroughTitles, texts.Contains);
            if (index >= 0)
            {
                return index + 1;
            }

            Thread.Sleep(300);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return 0;
    }

    /// <summary>Waits until walkthrough page <paramref name="page"/> is shown; returns the page shown last (0: none).</summary>
    public int WaitForWalkthroughPage(int page, double timeout = 6)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int shown;
        do
        {
            shown = WalkthroughPage(0);
            if (shown == page)
            {
                return shown;
            }

            Thread.Sleep(300);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return shown;
    }

    public bool IsShown(string text) => Present(ByText(text));

    public void Tap(string text) => FindClickable(ByText(text), 8).Click();

    /// <summary>Scrolls to <paramref name="text"/> on the current page; true when it is shown.</summary>
    public bool ScrollToAndFind(string text, double timeout = 6)
    {
        if (TestHost.Platform == MobilePlatform.Ios && ScrollIntoViewIos(ByText(text)))
        {
            return true;
        }

        if (IsVisible(ByText(text), Math.Min(timeout, 2)))
        {
            return true;
        }

        ScrollToText(text.Contains('\'') ? text[..text.IndexOf('\'')] : text);
        return IsVisible(ByText(text), timeout);
    }

    /// <summary>The guide buttons on the current page, read at its end (where the buttons are).</summary>
    public List<string> ButtonsOnPage()
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            // iOS keeps the buttons below the fold in the tree (discovery mi/howto t01-t08: visible=false): one lookup
            // instead of page sources + swipes until the page stops moving (~3-4s per guide).
            var labels = string.Join(", ", GuideButtons.Select(PredicateLiteral));
            return FindAll(new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label IN {{{labels}}}"))
                .Select(b => Attr(b, "label") ?? "").Where(GuideButtons.Contains).Distinct().ToList();
        }

        // Quick swipes until the page stops moving: 2 swipes (~1.5s) on Android vs 2.6s for UiScrollable.scrollToEnd.
        var found = new HashSet<string>();
        var last = new List<string>();
        for (var i = 0; i < 6; i++)
        {
            var current = PageTexts();
            found.UnionWith(GuideButtons.Where(current.Contains));
            if (current.SequenceEqual(last))
            {
                break;
            }

            last = current;
            FastSwipeUp();
            Thread.Sleep(300);
        }

        return found.ToList();
    }

    /// <summary>
    /// Where the user is after tapping a How-To button that was shown next to <paramref name="originText"/>. The Snap
    /// receipts guide itself shows the camera tips ("Get the perfect shot"), so origin texts never count as a landing.
    /// iOS opens Online with the email-receipts guide on top ("Send your email receipts") from Sending receipts.
    /// </summary>
    public TutorialLanding WaitForLanding(string originText, double timeout = 15)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        System.Diagnostics.Stopwatch? onHowTo = null;
        do
        {
            // One page-source read per round for every check.
            var source = PageSource();
            var texts = PageTexts(source);
            var stillOnOrigin = texts.Contains(originText);
            if (IsCameraFlow(source, texts) || (!stillOnOrigin && texts.Contains("Get the perfect shot")))
            {
                return TutorialLanding.Camera;
            }

            if (texts.Contains("Get even more tokens") || (!stillOnOrigin && texts.Contains("Send your email receipts")))
            {
                return TutorialLanding.Online;
            }

            if (texts.Any(DaysLeft.IsMatch))
            {
                return TutorialLanding.WeeklyChallenge;
            }

            // iOS "Start snapping" passes the How-To list before the camera alert shows (run menu_ios_bs_run2,
            // guide_landing_170233): the list only counts when nothing else showed up for 3s.
            if (!stillOnOrigin && IsHowToList(texts))
            {
                onHowTo ??= System.Diagnostics.Stopwatch.StartNew();
                if (onHowTo.Elapsed.TotalSeconds >= 3)
                {
                    return TutorialLanding.HowToList;
                }
            }
            else
            {
                onHowTo = null;
            }

            Thread.Sleep(400);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return onHowTo is null ? TutorialLanding.Unknown : TutorialLanding.HowToList;
    }

    /// <summary>
    /// Goes back to the How-To list from a guide, the camera flow (never granting the camera), Online (iOS: the Home
    /// tab keeps How-To open) or a video. False when the app went to home instead (Android back from Online and the
    /// Weekly challenge), so the caller opens How-To again.
    /// </summary>
    public bool ReturnToHowTo(bool afterCamera = false)
    {
        for (var i = 0; i < 6; i++)
        {
            // One page-source read per poll decides everything; it polls through the transition of the previous back.
            string source;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                source = PageSource();
                if (IsHowToList(PageTexts(source)))
                {
                    if (afterCamera && TestHost.Platform == MobilePlatform.Ios && CancelLateCameraRequest())
                    {
                        return IsHowToListDisplayed(3);
                    }

                    return true;
                }

                Thread.Sleep(250);
            }
            while (sw.Elapsed.TotalSeconds < (i == 0 ? 0.2 : 1.5));

            if (IsHome(source))
            {
                return false;
            }

            if (TestHost.Platform == MobilePlatform.Ios)
            {
                if (Present(CameraPermissionCancel))
                {
                    FindClickable(CameraPermissionCancel, 4).Click();
                }
                else if (Present(BackButton))
                {
                    FindClickable(BackButton, 4).Click();
                }
                else if (Present(IosHomeTab))
                {
                    FindClickable(IosHomeTab, 4).Click();
                }
            }
            else
            {
                SafeBack();
            }
        }

        return IsHowToListDisplayed(2);
    }

    /// <summary>Home: its header (Android) / menu button (iOS) and no back button.</summary>
    private static bool IsHome(string source) => TestHost.Platform == MobilePlatform.Ios
        ? source.Contains("label=\"Menu\"") && !source.Contains("label=\"Back\"")
        : source.Contains(":id/img_header") && !source.Contains("content-desc=\"Back\"");

    /// <summary>
    /// iOS: back on How-To after a camera button, the app's "Camera access required" sheet shows up to ~2s later (run
    /// menu_ios_bs_run1, howto_back_165126): cancels it when it shows. True when a sheet was cancelled.
    /// </summary>
    private bool CancelLateCameraRequest()
    {
        // The iOS system alert ("Don't Allow") can be followed by the app's own sheet ("Cancel").
        var cancelled = false;
        for (var i = 0; i < 3 && WaitForCondition(() => Present(CameraPermissionCancel), 2.5); i++)
        {
            FindClickable(CameraPermissionCancel, 4).Click();
            Thread.Sleep(500);
            cancelled = true;
        }

        return cancelled;
    }

    private static By IosHomeTab => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label == 'Home'");

    public void TapBack() => FindClickable(BackButton, 8).Click();

    // The video list may still be loading when its title shows.
    public bool IsVideoListDisplayed(string video, double timeout = 8) => WaitForCondition(
        () => Present(ByText("Watch videos")) && Present(ByText(video)) && !Present(ByText("How-To")), timeout);

    public void OpenVideo(string video) => FindClickable(ByText(video), 8).Click();

    /// <summary>The video page: its title, the embedded player, inside the app.</summary>
    public bool IsVideoPageDisplayed(string video, double timeout = 12) =>
        IsVisible(VideoPlayer, timeout) && Present(ByText(video)) && !Present(ByText("Watch videos")) && IsAppInForeground();

    /// <summary>The day abbreviation of the Weekly challenge calendar ("SUN"); empty when not shown.</summary>
    public string WeeklyChallengeDay() => PageTexts().FirstOrDefault(DayLabel.IsMatch) ?? "";

    /// <summary>The "1 Day left" text of the Weekly challenge; empty when not shown.</summary>
    public string WeeklyChallengeDaysLeft() => PageTexts().FirstOrDefault(DaysLeft.IsMatch) ?? "";
}
