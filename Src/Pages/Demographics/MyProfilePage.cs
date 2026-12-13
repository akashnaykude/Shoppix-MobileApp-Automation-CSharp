using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// My Profile (hamburger menu): progress banner with five steps, privacy note with "Privacy policy" link and the five
/// section cards (discovery dp/d06-d07, f02-f03, u07, E18; ip/i08). A step shows its number until its section is
/// completed, then a tick. A locked card cannot be opened (Android: card View enabled="false"; iOS: no Button).
/// </summary>
public abstract class MyProfilePage : BasePage
{
    public static readonly string[] Sections = { "Your details", "Household", "Employment", "Pets", "Shopping details" };

    public static readonly IReadOnlyDictionary<string, string> Subtitles = new Dictionary<string, string>
    {
        ["Your details"] = "Let's get to know you",
        ["Household"] = "Tell us about your household",
        ["Employment"] = "Tell us about your work",
        ["Pets"] = "Tell us about your pets",
        ["Shopping details"] = "Tell us how you shop",
    };

    public const string Completed = "Completed";

    public const string Reconfirm = "Reconfirm information about your work";

    public const string PrivacyNote = "Please be assured that we do not pass your details to any 3rd party without your prior consent.";

    public const string PrivacyLink = "Privacy policy";

    /// <summary>Banner title and text per progress state.</summary>
    public static readonly IReadOnlyDictionary<string, string> Banners = new Dictionary<string, string>
    {
        ["Complete your profile"] = "You're almost there. Complete the remaining sections to start redeeming rewards.",
        ["You're almost there"] = "Complete the remaining sections to start redeeming rewards.",
        ["You're all set!"] = "You're ready to start earning and redeeming your rewards.",
    };

    protected MyProfilePage(AppiumDriver driver) : base(driver)
    {
    }

    /// <summary>
    /// My Profile is shown: its privacy note or banner (top of the list), or, once scrolled down, two or more section
    /// cards without a survey's Next / Done.
    /// </summary>
    public bool IsDisplayed(double timeout = 10) => WaitForCondition(() =>
    {
        var texts = PageTexts().Select(DemographicsPage.Norm).ToList();
        return texts.Contains(DemographicsPage.Norm(PrivacyNote)) || Banners.Keys.Any(b => texts.Contains(DemographicsPage.Norm(b))) ||
               (Sections.Count(texts.Contains) >= 2 && !texts.Contains("Next") && !texts.Contains("Done"));
    }, timeout);

    public void ScrollToTop() => ScrollListToTop();

    /// <summary>Banner title shown ("" when none of the known titles shows within 3 s: it may draw after the screen).</summary>
    public string BannerTitle()
    {
        ScrollListToTop();
        var title = "";
        WaitForCondition(() =>
        {
            var texts = PageTexts();
            title = Banners.Keys.FirstOrDefault(b => texts.Any(t => DemographicsPage.Same(t, b))) ?? "";
            return title.Length > 0;
        }, 3);
        return title;
    }

    public bool ShowsText(string text) => PageTexts().Any(t => DemographicsPage.Same(t, text));

    /// <summary>Number of ticked steps: an unticked step shows its number 1-5, a ticked one an image.</summary>
    public int TickedSteps()
    {
        ScrollListToTop();
        var texts = PageTexts();
        return 5 - Enumerable.Range(1, 5).Count(n => texts.Contains(n.ToString()));
    }

    /// <summary>
    /// The text under each section title ("Completed", a subtitle or the reconfirm text), read from the top of the screen
    /// to its bottom, in the order the sections are shown.
    /// </summary>
    public List<(string Title, string Status)> SectionStatuses()
    {
        ScrollListToTop();
        var result = new List<(string Title, string Status)>();
        for (var pass = 0; pass < 3 && result.Count < Sections.Length; pass++)
        {
            var texts = PageTexts().Where(t => t != "Forward").ToList();
            for (var i = 0; i < texts.Count - 1; i++)
            {
                var title = Sections.FirstOrDefault(s => texts[i] == s);
                if (title is not null && result.All(r => r.Title != title))
                {
                    result.Add((title, texts[i + 1]));
                }
            }

            if (result.Count == Sections.Length)
            {
                break;
            }

            FastSwipeUp();
            Thread.Sleep(400);
        }

        return result;
    }

    /// <summary>True when the section card can be opened.</summary>
    public bool IsUnlocked(string section)
    {
        Reveal(section);
        return IsCardEnabled(section);
    }

    protected abstract bool IsCardEnabled(string section);

    /// <summary>
    /// Opens a section card (brought on screen first). Callers wait for the section screen; here only until My Profile is
    /// gone (was a fixed 1.2 s), tapping once more when a tap made while the screen still settled was lost. A locked card
    /// (<paramref name="expectOpen"/> false) is tapped once.
    /// </summary>
    public void Open(string section, bool expectOpen = true)
    {
        Reveal(section);
        TapCard(section);
        if (expectOpen && !WaitForCondition(() => !IsDisplayed(0), 3) && IsDisplayed(0))
        {
            Reveal(section);
            TapCard(section);
        }
    }

    protected abstract void TapCard(string section);

    /// <summary>Brings the section title on screen (Android only has on-screen cards in its tree).</summary>
    protected void Reveal(string section)
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            ScrollIntoViewIos(ByText(section));
            return;
        }

        if (!FindAll(ByText(section)).Any())
        {
            var index = Array.IndexOf(Sections, section);
            if (index >= 2)
            {
                SwipeUpUntilShown(ByText(section), 2);
            }
            else
            {
                ScrollListToTop();
            }
        }
    }

    public void OpenPrivacyPolicy()
    {
        ScrollListToTop();
        FindClickable(PrivacyLinkLocator, 8).Click();
        Thread.Sleep(1500);
    }

    protected virtual By PrivacyLinkLocator => ByText(PrivacyLink);

    /// <summary>Top-left back of My Profile (returns to the menu).</summary>
    public abstract void TapBack();
}
