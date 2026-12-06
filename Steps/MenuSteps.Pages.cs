using NUnit.Framework;
using OpenQA.Selenium;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>Pages opened from the menu: FAQ, Tutorials (How-To guides and videos), Terms and Conditions, Privacy Policy.</summary>
public sealed partial class MenuSteps
{
    private static FaqPage Faq => PageFactory.Faq();

    private static TutorialsPage Tutorials => PageFactory.Tutorials();

    private string _video = "";

    // Set for the run once a device showed a web page without exposing its content (BrowserStack Samsung Android).
    private static bool _deviceHidesWebContent;
    private bool _invisibleElementsIncluded;

    /// <summary>
    /// Waits up to 20s for a web page's content (<paramref name="shown"/>). When only the page title shows and the
    /// WebView is not exposed (the device marks it not visible to the user), invisible elements are included while the
    /// web page is open (see <see cref="BasePage.IsWebContentHiddenFromAutomation"/>); once seen, that is done up front.
    /// </summary>
    private bool WebContentShown(BasePage page, string title, Func<double, bool> shown, Func<bool> stillOnPreviousScreen)
    {
        if (_deviceHidesWebContent)
        {
            IncludeInvisibleElements(page);
        }
        else if (!shown(5) && !stillOnPreviousScreen() && page.IsWebContentHiddenFromAutomation(title))
        {
            _deviceHidesWebContent = true;
            IncludeInvisibleElements(page);
            Console.WriteLine($"{title}: the device hides the web content from automation; reading it with invisible elements included");
        }

        return shown(15);
    }

    private void IncludeInvisibleElements(BasePage page)
    {
        page.IncludeInvisibleElements(true);
        _invisibleElementsIncluded = true;
    }

    /// <summary>Leaves invisible elements out again (before leaving a web page and after every scenario).</summary>
    [AfterScenario]
    public void ExcludeInvisibleElements()
    {
        if (!_invisibleElementsIncluded)
        {
            return;
        }

        try
        {
            Menu.IncludeInvisibleElements(false);
        }
        catch (WebDriverException)
        {
            // the session is gone; a new one starts without the setting
            Core.Waits.InvisibleElementsIncluded = false;
        }

        _invisibleElementsIncluded = false;
    }

    /// <summary>Taps the screen's back button; a missing button is reported by the check that follows.</summary>
    private static void TryTapBack(Action tapBack)
    {
        try
        {
            tapBack();
        }
        catch (WebDriverException)
        {
            // the following screen check records where the user is
        }
    }

    [When(@"^user opens ""(.+)"" from the menu$")]
    public void WhenOpenFromMenu(string row) => Menu.Open(row);

    // ---------- FAQ ----------

    [Then("FAQ should show its questions")]
    public void ThenFaqQuestions()
    {
        var faq = Faq;
        Require(faq.IsDisplayed(10), () => $"FAQ was not displayed (evidence {faq.SaveEvidence("faq")})");
        _checks.Check(faq.IsQuestionShown(FaqPage.FirstQuestion), $"FAQ does not show '{FaqPage.FirstQuestion}'");
        var count = faq.VisibleQuestionCount();
        _checks.Check(count >= 5, () => $"FAQ shows only {count} questions (evidence {faq.SaveEvidence("faq_questions")})");
        _checks.Check(!faq.IsFirstAnswerShown(), "An FAQ answer is shown before its question was opened");
    }

    [Then("an FAQ answer should expand and collapse")]
    public void ThenFaqExpandCollapse()
    {
        var faq = Faq;
        faq.TapQuestion(FaqPage.FirstQuestion);
        _checks.Check(faq.IsFirstAnswerShown(), () =>
            $"Opening '{FaqPage.FirstQuestion}' did not show its answer (evidence {faq.SaveEvidence("faq_expand")})");
        faq.TapQuestion(FaqPage.FirstQuestion);
        _checks.Check(!faq.IsFirstAnswerShown(), () =>
            $"Tapping '{FaqPage.FirstQuestion}' again did not hide its answer (evidence {faq.SaveEvidence("faq_collapse")})");
    }

    [When(@"^user opens the full FAQ page with ""Click here""$")]
    public void WhenOpenFullFaq() => Faq.OpenFullFaqPage();

    [Then("full FAQ page should show every section inside the app")]
    public void ThenFullFaqPage()
    {
        var faq = Faq;
        // The FAQ list also shows "FAQ": only when it is gone did the full page open.
        Require(WebContentShown(faq, "FAQ", faq.IsFullFaqPageDisplayed, () => faq.IsDisplayed(0)),
            () => $"'Click here' did not open the full FAQ page (evidence {faq.SaveEvidence("faq_full_page")})");

        _checks.Check(faq.IsAppInForeground(), "The full FAQ page left the app");
        var missing = faq.MissingWebSections();
        _checks.Check(missing.Count == 0, () => "Full FAQ page sections not shown: " + string.Join(" | ", missing));
    }

    [Then("an FAQ section button should jump to its section")]
    public void ThenFaqSectionJump()
    {
        var faq = Faq;
        faq.OpenWebSection("Rewards");
        _checks.Check(faq.IsShownNearTop("What are tokens?"), () =>
            $"The 'Rewards' section button did not show the Rewards questions (evidence {faq.SaveEvidence("faq_section")})");
    }

    [Then("back should return from the full FAQ page to the FAQ and then to the menu")]
    public void ThenBackFromFullFaq()
    {
        ExcludeInvisibleElements();
        var faq = Faq;
        TryTapBack(faq.TapBack);
        if (faq.IsDisplayed(8))
        {
            TryTapBack(faq.TapBack);
        }
        else
        {
            _checks.Fail($"Back from the full FAQ page did not return to the FAQ (evidence {faq.SaveEvidence("faq_back")})");
        }

        CheckBackOnMenu("Back from the FAQ");
        _checks.AssertAll();
    }

    // ---------- Tutorials ----------

    private void OpenTutorials()
    {
        Menu.Open("Tutorials");
        Require(Tutorials.IsTutorialsDisplayed(10), () => $"Tutorials was not displayed (evidence {Menu.SaveEvidence("tutorials")})");
    }

    /// <summary>Back to the How-To list; opens it again from the menu when the app went home (or elsewhere).</summary>
    private void EnsureHowTo(bool afterCamera = false)
    {
        if (Tutorials.ReturnToHowTo(afterCamera))
        {
            return;
        }

        OpenMenu();
        OpenTutorials();
        Tutorials.OpenHowTo();
        Assert.That(Tutorials.IsHowToListDisplayed(10), Is.True, "How-To was not displayed");
    }

    /// <summary>
    /// Ends a Tutorials scenario on the menu (How-To back, Tutorials back), so the next scenario starts there instead of
    /// stepping back from How-To through home (~13s).
    /// </summary>
    private void ReturnToMenuFromHowTo(bool afterCamera = false)
    {
        if (!Tutorials.ReturnToHowTo(afterCamera))
        {
            // The last button went home (Android Online / Weekly challenge): the menu opens straight from home.
            OpenMenu();
            return;
        }

        TryTapBack(Tutorials.TapBack);
        _checks.Check(Tutorials.IsTutorialsDisplayed(8), () => $"Back from How-To did not return to Tutorials (evidence {Tutorials.SaveEvidence("howto_back")})");
        TryTapBack(Tutorials.TapBack);
        CheckBackOnMenu("Back from Tutorials");
    }

    [When("user opens How-To from Tutorials")]
    public void WhenOpenHowTo()
    {
        OpenTutorials();
        Tutorials.OpenHowTo();
        Require(Tutorials.IsHowToListDisplayed(10), () => $"How-To was not displayed (evidence {Menu.SaveEvidence("howto")})");
    }

    [Then("How-To should list every guide")]
    public void ThenHowToGuides()
    {
        var missing = Tutorials.MissingGuides();
        _checks.Check(missing.Count == 0, () =>
            $"How-To does not list: {string.Join(" | ", missing)} (evidence {Tutorials.SaveEvidence("howto_guides")})");
    }

    [Then("How Shoppix works Skip should return to the How-To list")]
    public void ThenWalkthroughSkip()
    {
        var page = Tutorials;
        page.OpenGuide(TutorialsPage.Walkthrough);
        var shown = page.WaitForWalkthroughPage(1, 8);
        _checks.Check(shown == 1, () => $"How Shoppix works did not open on its first page (page {shown}; evidence {page.SaveEvidence("walkthrough")})");
        if (page.IsShown("Skip"))
        {
            page.Tap("Skip");
            _checks.Check(page.IsHowToListDisplayed(8), () =>
                $"How Shoppix works Skip did not return to the How-To list (evidence {page.SaveEvidence("walkthrough_skip")})");
        }
        else
        {
            _checks.Fail("How Shoppix works first page has no Skip");
        }

        EnsureHowTo();
    }

    /// <summary>Opens the walkthrough and goes to its last page with Next, checking each page; false when it got stuck.</summary>
    private bool GoToLastWalkthroughPage(bool checkPages)
    {
        var page = Tutorials;
        page.OpenGuide(TutorialsPage.Walkthrough);
        for (var number = 1; number <= TutorialsPage.WalkthroughTitles.Length; number++)
        {
            var title = TutorialsPage.WalkthroughTitles[number - 1];
            var shown = page.WaitForWalkthroughPage(number, 8);
            if (shown != number)
            {
                _checks.Fail($"How Shoppix works: page {number} '{title}' was not shown (page {shown}; evidence {page.SaveEvidence("walkthrough_page")})");
                return false;
            }

            if (number < TutorialsPage.WalkthroughTitles.Length)
            {
                if (checkPages)
                {
                    _checks.Check(page.IsShown("Skip"), $"How Shoppix works: page {number} '{title}' has no Skip");
                }

                if (!page.IsShown("Next"))
                {
                    _checks.Fail($"How Shoppix works: page {number} '{title}' has no Next");
                    return false;
                }

                page.Tap("Next");
                continue;
            }

            if (checkPages)
            {
                _checks.Check(!page.IsShown("Skip") && !page.IsShown("Next"), "How Shoppix works: the last page still shows Skip / Next");
            }

            var buttons = new[] { "Explore", "Get snapping" }.Where(b => !page.IsShown(b)).ToList();
            if (buttons.Count > 0)
            {
                _checks.Fail($"How Shoppix works: the last page has no {string.Join(" / ", buttons)}");
                return false;
            }
        }

        return true;
    }

    [Then("How Shoppix works should show its 4 pages with Next and Explore should return to the How-To list")]
    public void ThenWalkthroughNextExplore()
    {
        if (GoToLastWalkthroughPage(checkPages: true))
        {
            Tutorials.Tap("Explore");
            _checks.Check(Tutorials.IsHowToListDisplayed(8), () =>
                $"How Shoppix works Explore did not return to the How-To list (evidence {Tutorials.SaveEvidence("walkthrough_explore")})");
        }

        EnsureHowTo();
    }

    [Then("How Shoppix works Get snapping should open the camera flow and the user should get back to How-To")]
    public void ThenWalkthroughGetSnapping()
    {
        if (GoToLastWalkthroughPage(checkPages: false))
        {
            Tutorials.Tap("Get snapping");
            var landing = Tutorials.WaitForLanding(TutorialsPage.WalkthroughTitles[^1]);
            _checks.Check(landing == TutorialLanding.Camera, () =>
                $"How Shoppix works Get snapping opened {landing} instead of the camera (evidence {Tutorials.SaveEvidence("walkthrough_snapping")})");
        }

        ReturnToMenuFromHowTo(afterCamera: true);
        _checks.AssertAll();
    }

    [Then("every How-To guide should show its content and its button should open the right screen")]
    public void ThenEveryGuide(Table table)
    {
        var page = Tutorials;
        var afterCamera = false;
        foreach (var row in table.Rows)
        {
            var (guide, content, button, opens) = (row["Guide"], row["Content"], row["Button"], row["Opens"]);
            try
            {
                EnsureHowTo(afterCamera);
                afterCamera = false;
                page.OpenGuide(guide);
                _checks.Check(page.ScrollToAndFind(content, 10), () =>
                    $"{guide}: '{content}' is not shown (evidence {page.SaveEvidence("guide_content")})");

                var buttons = page.ButtonsOnPage();
                if (button.Length == 0)
                {
                    _checks.Check(buttons.Count == 0, $"{guide}: shows the button(s) {string.Join(" / ", buttons)} although it has none");
                    continue;
                }

                if (!buttons.Contains(button))
                {
                    _checks.Fail($"{guide}: has no '{button}' button (shown: {string.Join(" / ", buttons)}; evidence {page.SaveEvidence("guide_button")})");
                    continue;
                }

                page.ScrollToAndFind(button);
                page.Tap(button);
                var landing = page.WaitForLanding(content);
                afterCamera = landing == TutorialLanding.Camera;
                _checks.Check(landing.ToString() == opens, () =>
                    $"{guide}: '{button}' opened {landing} instead of {opens} (evidence {page.SaveEvidence("guide_landing")})");
            }
            catch (WebDriverException ex)
            {
                _checks.Fail($"{guide}: {ex.Message.Split('\n')[0]} (evidence {page.SaveEvidence("guide_error")})");
            }
        }

        ReturnToMenuFromHowTo(afterCamera);
        _checks.AssertAll();
    }

    [When("user opens Watch videos from Tutorials")]
    public void WhenOpenWatchVideos()
    {
        OpenTutorials();
        Tutorials.OpenWatchVideos();
    }

    [Then(@"^Watch videos should list ""(.+)""$")]
    public void ThenVideoListed(string video)
    {
        _video = video;
        Require(Tutorials.IsVideoListDisplayed(video, 10), () => $"Watch videos does not list '{video}' (evidence {Tutorials.SaveEvidence("videos")})");
    }

    [Then(@"^video ""(.+)"" should open inside the app$")]
    public void ThenVideoOpens(string video)
    {
        Tutorials.OpenVideo(video);
        _checks.Check(WebContentShown(Tutorials, video, t => Tutorials.IsVideoPageDisplayed(video, t), () => Tutorials.IsVideoListDisplayed(video, 0)),
            () => $"'{video}' did not open with its player inside the app (evidence {Tutorials.SaveEvidence("video")})");
    }

    [Then("back should return from the video to the menu")]
    public void ThenBackFromVideo()
    {
        ExcludeInvisibleElements();
        var page = Tutorials;
        TryTapBack(page.TapBack);
        _checks.Check(page.IsVideoListDisplayed(_video, 8), () => $"Back from the video did not return to Watch videos (evidence {page.SaveEvidence("video_back")})");
        TryTapBack(page.TapBack);
        _checks.Check(page.IsTutorialsDisplayed(8), () => $"Back from Watch videos did not return to Tutorials (evidence {page.SaveEvidence("videos_back")})");
        TryTapBack(page.TapBack);
        CheckBackOnMenu("Back from Tutorials");
        _checks.AssertAll();
    }

    // ---------- Terms and Conditions / Privacy Policy ----------

    [Then(@"^""(.+)"" should open inside the app with its heading and current version$")]
    public void ThenLegalPage(string row)
    {
        var page = PageFactory.Legal(LegalPage.FromMenuRow(row));
        // The menu also shows the row's text: only when it is gone did the page open.
        Require(WebContentShown(page, row, page.IsDisplayed, () => Menu.IsDisplayed(0)),
            () => $"{row} did not open with its heading (evidence {page.SaveEvidence("legal")})");

        _checks.Check(page.IsAppInForeground(), $"{row} left the app");
        var version = page.SelectedVersion();
        _checks.Check(LegalPage.VersionLabel(version).Length > 0, () => $"{row}: the version '{version}' is not a version (evidence {page.SaveEvidence("legal_version")})");
        _checks.Check(page.IsCurrentVersionLabelShown(), $"{row}: the selected version is not marked 'Current'");
        _checks.Check(page.HasBodyText(), () => $"{row}: the page shows no text (evidence {page.SaveEvidence("legal_body")})");
    }

    [Then(@"^choosing an older ""(.+)"" version should show that version$")]
    public void ThenOlderLegalVersion(string row)
    {
        var page = PageFactory.Legal(LegalPage.FromMenuRow(row));
        var older = page.SelectOlderVersion();
        if (older.Length == 0)
        {
            _checks.Fail($"{row}: no older version could be chosen (evidence {page.SaveEvidence("legal_older")})");
            return;
        }

        var label = LegalPage.VersionLabel(older);
        _checks.Check(page.IsVersionLabelShown(label), () =>
            $"{row}: choosing '{older}' does not show '{label}' (evidence {page.SaveEvidence("legal_older_label")})");
        _checks.Check(page.SelectedVersion() == older, () => $"{row}: the version selector shows '{page.SelectedVersion()}' instead of '{older}'");
    }

    [Then(@"^back should return from ""(.+)"" to the menu$")]
    public void ThenBackFromLegal(string row)
    {
        ExcludeInvisibleElements();
        TryTapBack(PageFactory.Legal(LegalPage.FromMenuRow(row)).TapBack);
        CheckBackOnMenu($"Back from {row}");
        _checks.AssertAll();
    }
}
