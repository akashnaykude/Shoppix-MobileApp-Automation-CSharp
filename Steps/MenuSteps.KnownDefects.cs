using System.Text.RegularExpressions;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>Known defects of the menu pages (scenarios tagged @ignore until the fix ships).</summary>
public sealed partial class MenuSteps
{
    [Then("no How-To guide page should show Back as its title")]
    public void ThenGuideTitles()
    {
        var page = Tutorials;
        foreach (var guide in TutorialsPage.Guides.Where(g => g != TutorialsPage.Walkthrough))
        {
            EnsureHowTo();
            page.OpenGuide(guide);
            Thread.Sleep(1000);
            var title = page.TopBarTitle();
            _checks.Check(title != "Back", () =>
                $"{guide}: the page title is '{title}' (evidence {page.SaveEvidence("guide_title")})");
        }

        ReturnToMenuFromHowTo();
        _checks.AssertAll();
    }

    [Then("Shoppix challenge guide should show the steps of iOS")]
    public void ThenChallengeSteps()
    {
        var page = Tutorials;
        page.OpenGuide("Shoppix challenge");
        foreach (var step in TutorialsPage.ChallengeSteps)
        {
            _checks.Check(page.ScrollToAndFind(step, 4), () => $"Shoppix challenge: '{step}' is not shown (evidence {page.SaveEvidence("challenge_steps")})");
        }

        ReturnToMenuFromHowTo();
        _checks.AssertAll();
    }

    [Then(@"^the Shoppix link on ""(.+)"" should keep the user inside the app$")]
    public void ThenShoppixLinkStaysInApp(string row)
    {
        var page = PageFactory.Legal(LegalPage.FromMenuRow(row));
        Require(WebContentShown(page, row, page.IsDisplayed, () => Menu.IsDisplayed(0)),
            () => $"{row} did not open with its heading (evidence {page.SaveEvidence("legal")})");
        page.TapShoppixLink();
        Thread.Sleep(3000);
        var inApp = page.IsAppInForeground();
        _checks.Check(inApp, () => $"{row}: the Shoppix link opened another app (evidence {page.SaveEvidence("legal_link")})");
        ExcludeInvisibleElements();
        if (!inApp)
        {
            ActivateApp();
        }

        OpenMenu();
        _checks.AssertAll();
    }

    [Then("Weekly challenge from the Shoppix challenge guide should show today and a correct days-left text")]
    public void ThenWeeklyChallengeDay()
    {
        var page = Tutorials;
        page.OpenGuide("Shoppix challenge");
        Assert.That(page.ScrollToAndFind("Start the challenge", 10), Is.True, "Shoppix challenge has no 'Start the challenge' button");
        page.Tap("Start the challenge");
        Require(page.WaitForLanding("Weekly challenge") == TutorialLanding.WeeklyChallenge,
            () => $"'Start the challenge' did not open the Weekly challenge (evidence {page.SaveEvidence("weekly_challenge")})");

        var now = DeviceToday();
        var today = now.DayOfWeek.ToString()[..3].ToUpperInvariant();
        var day = page.WeeklyChallengeDay();
        _checks.Check(day == today, () => $"Weekly challenge shows the day '{day}' instead of today '{today}' (evidence {page.SaveEvidence("weekly_day")})");

        // The challenge ends on the next Monday: Monday shows 7, Sunday 1 ("1 Days left" is accepted).
        var untilMonday = ((int)DayOfWeek.Monday - (int)now.DayOfWeek + 7) % 7;
        var expected = untilMonday == 0 ? 7 : untilMonday;
        var left = page.WeeklyChallengeDaysLeft();
        var match = Regex.Match(left, @"^(\d+) Days? left$");
        _checks.Check(match.Success && match.Groups[1].Value == expected.ToString(),
            () => $"Weekly challenge shows '{left}' on {today} (expected {expected} days left) (evidence {page.SaveEvidence("weekly_days_left")})");

        AccountFlows.ReturnToHome();
        _checks.AssertAll();
    }

    /// <summary>The device's date (its own clock and time zone), else this machine's.</summary>
    private static DateTimeOffset DeviceToday()
    {
        try
        {
            if (Driver.ExecuteScript("mobile: getDeviceTime") is string time && DateTimeOffset.TryParse(time, out var parsed))
            {
                return parsed;
            }
        }
        catch
        {
            // fall back to this machine's date
        }

        return DateTimeOffset.Now;
    }
}
