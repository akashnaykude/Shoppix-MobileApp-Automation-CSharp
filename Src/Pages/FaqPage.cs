using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Menu -> FAQ: expandable questions, and at their end "To see more FAQs" whose "Click here" link opens the full FAQ
/// web page inside the app (artifacts/discovery/ma/m06-m12, mi/i40-i45).
/// </summary>
public abstract class FaqPage : BasePage
{
    public const string FirstQuestion = "Can I change my profile at any time?";
    public const string FirstAnswerStart = "If your household circumstances or contact details change";
    public const string MoreFaqs = "To see more FAQs";
    public const string WebHeading = "Frequently Asked Questions";

    /// <summary>Section buttons at the top of the full FAQ page.</summary>
    public static readonly string[] WebSections =
    {
        "Creating Profile", "Rewards", "Snapping Receipts", "e-receipt forwarding", "What do I need to do?",
        "Deactivate Account", "Delete Account", "Data Deletion", "Other Information",
    };

    protected FaqPage(AppiumDriver driver) : base(driver)
    {
    }

    protected abstract By BackButton { get; }

    protected abstract By ClickHereLink { get; }

    /// <summary>Number of questions shown on the first screen of the list.</summary>
    public abstract int VisibleQuestionCount();

    // The menu and the full FAQ web page also show "FAQ": the FAQ screen is the one with questions.
    public bool IsDisplayed(double timeout = 8) => WaitForCondition(
        () => Present(ByText("FAQ")) && VisibleQuestionCount() > 0 && !Present(ByText(WebHeading)), timeout);

    public bool IsQuestionShown(string question) => Present(ByText(question));

    public void TapQuestion(string question)
    {
        ScrollToText(question);
        FindClickable(ByText(question), 8).Click();
        Thread.Sleep(600);
    }

    public bool IsFirstAnswerShown() => PageTexts().Any(t => t.StartsWith(FirstAnswerStart, StringComparison.Ordinal));

    /// <summary>
    /// Scrolls to "To see more FAQs" (the last question), expands it and taps its "Click here" link. Android's
    /// UiScrollable stops half-way down this long list, so quick swipes are used.
    /// </summary>
    public void OpenFullFaqPage()
    {
        SwipeUntilVisible(ByText(MoreFaqs), 25);
        FindClickable(ByText(MoreFaqs), 8).Click();
        SwipeUntilVisible(ClickHereLink, 3);
        FindClickable(ClickHereLink, 8).Click();
    }

    private void SwipeUntilVisible(By locator, int maxSwipes)
    {
        // iOS keeps off-screen elements in the tree (visible=false): wait for a displayed one.
        for (var i = 0; i < maxSwipes && !FindAll(locator).Any(e => e.Displayed); i++)
        {
            FastSwipeUp();
        }

        // Let the fling settle before the element is tapped.
        Thread.Sleep(600);
    }

    /// <summary>The full FAQ web page (loads in ~5-7s on Android).</summary>
    public bool IsFullFaqPageDisplayed(double timeout = 20) => IsVisible(ByText(WebHeading), timeout);

    public List<string> MissingWebSections()
    {
        var texts = PageTexts();
        return WebSections.Where(s => !texts.Contains(s)).ToList();
    }

    public void OpenWebSection(string section) => FindClickable(ByText(section), 8).Click();

    /// <summary>True when <paramref name="text"/> is on screen in the upper half (the page jumped to it).</summary>
    public bool IsShownNearTop(string text, double timeout = 6)
    {
        var height = Driver.Manage().Window.Size.Height;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            if (FindAll(ByText(text)).Any(e => Core.Waits.Displayed(e) && e.Location.Y > 0 && e.Location.Y < height / 2))
            {
                return true;
            }

            Thread.Sleep(400);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return false;
    }

    public void TapBack() => FindClickable(BackButton, 8).Click();
}
