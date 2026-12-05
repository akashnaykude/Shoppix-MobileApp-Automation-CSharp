using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>Settings options: screen content and navigation to every option (nothing is submitted).</summary>
public sealed partial class SettingsSteps
{
    // Options that open a screen of their own; Facebook and Apple start a login instead (own scenarios).
    private static readonly SettingsOption[] ScreenOptions =
    {
        SettingsOption.ChangeEmail, SettingsOption.ChangePassword, SettingsOption.Deactivate, SettingsOption.Delete,
    };

    private SettingsPage Settings => PageFactory.Settings();

    private static bool OptionScreenDisplayed(SettingsOption option, double timeout) => option switch
    {
        SettingsOption.ChangeEmail => PageFactory.ChangeEmail().IsDisplayed(timeout),
        SettingsOption.ChangePassword => PageFactory.ChangePassword().IsDisplayed(timeout),
        SettingsOption.Deactivate => PageFactory.DeactivateAccount().IsDisplayed(timeout),
        SettingsOption.Delete => PageFactory.DeleteAccount().IsDisplayed(timeout),
        _ => false,
    };

    /// <summary>Back on the settings screen; when not, records it and reopens settings so the next check can run.</summary>
    private void CheckBackOnSettings(string context)
    {
        if (Settings.IsDisplayed(6))
        {
            return;
        }

        Check(false, $"{context}: the settings screen was not displayed (evidence {Settings.SaveEvidence("settings_not_back")})");
        OpenSettings();
    }

    private void OpenSettings()
    {
        var (email, password) = CurrentAccount;
        AccountFlows.EnsureLoggedInAs(email, password);
        Assert.That(AccountFlows.ReturnToHome(), Is.True, "Home screen could not be reached to open settings");
        PageFactory.Home().OpenSettingsFromHome();
        Assert.That(Settings.IsDisplayed(12), Is.True, "Settings screen was not displayed");
    }

    // ---------- Preconditions ----------

    [Given("user is logged in and on settings screen")]
    public void GivenAnyUserOnSettings()
    {
        var (email, _) = UseSessionAccount();
        if (AccountFlows.LoggedInEmail == email && Settings.IsDisplayed(1))
        {
            return;
        }

        OpenSettings();
    }

    // ---------- Content ----------

    [Then("settings screen should display expected UI content")]
    public void ThenSettingsUi()
    {
        var page = Settings;
        Assert.That(page.IsDisplayed(4), Is.True, "Settings screen is not displayed");
        if (page.MissingScreenContent() is not { } missing)
        {
            // iOS automation limitation (not an app defect): the visible option list is not in the XCUITest tree, only a
            // hidden legacy table. The options are verified by opening each of them (next steps).
            Assert.Warn("iOS automation limitation: the Settings option texts are not exposed to XCUITest; every option is " +
                        "verified by opening it instead");
            return;
        }

        Check(missing.Count == 0, "Settings screen content missing: " + string.Join(" | ", missing));
    }

    // ---------- Navigation ----------

    /// <summary>
    /// Each option screen opens, the top-left back returns to settings and (Android) so does the system back (a focused
    /// field's keyboard takes the first back).
    /// </summary>
    [Then("each settings option should open its screen and back should return to settings")]
    public void ThenEachOptionOpensAndBackReturns()
    {
        foreach (var option in ScreenOptions)
        {
            Assert.That(Settings.TapOption(option), Is.True, $"Settings option {option} is not available");
            var opened = OptionScreenDisplayed(option, 12);
            if (!opened)
            {
                Check(false, $"{option}: its screen was not displayed (evidence {Settings.SaveEvidence($"settings_{option}")})");
                CheckBackOnSettings($"{option} (screen not opened)");
                continue;
            }

            Settings.TapBack();
            CheckBackOnSettings($"Back from {option}");

            if (TestHost.Platform != MobilePlatform.Android)
            {
                continue;
            }

            Settings.TapOption(option);
            if (!OptionScreenDisplayed(option, 12))
            {
                Check(false, $"{option}: its screen was not displayed the second time");
                CheckBackOnSettings($"{option} (screen not opened)");
                continue;
            }

            if (Driver.IsKeyboardShown())
            {
                SafeBack();
            }

            SafeBack();
            CheckBackOnSettings($"Android back from {option}");
        }

        AssertDeferredChecks();
    }

    [When("user taps the Facebook option on settings")]
    public void WhenTapFacebookOption() => Assert.That(Settings.TapOption(SettingsOption.Facebook), Is.True, "Facebook option not available");

    [Then("Facebook auth flow should be displayed")]
    public void ThenFacebookFlowShown() =>
        Assert.That(Settings.IsFacebookFlowShown(), Is.True,
            $"The Facebook login was not displayed (evidence {Settings.SaveEvidence("settings_facebook")})");

    [When("user cancels Facebook login")]
    public void WhenCancelFacebook() => Settings.CancelFacebook();

    [Then("settings screen should be displayed again")]
    public void ThenSettingsDisplayedAgain()
    {
        CheckBackOnSettings("After cancelling the Facebook login");
        AssertDeferredChecks();
    }

    [Then("Apple login option should be visible and tappable on iOS and absent on Android")]
    public void ThenAppleOption()
    {
        var page = Settings;
        if (TestHost.Platform == MobilePlatform.Android)
        {
            Check(!page.HasAppleOption(), "Android must not offer an Apple login option");
            return;
        }

        Check(page.HasAppleOption(), "iOS settings has no Apple login option");
        var sheet = ((SettingsPageIos)page).OpenAndCloseAppleSheet();
        if (!sheet)
        {
            // Environment limitation, not an app defect: BrowserStack iPhones have no Apple ID signed in, so iOS shows no
            // Sign in with Apple sheet (run so_ios_bs_run2: settings unchanged 10s after the tap, screenshot
            // settings_apple_202851.png). The option is still checked to exist and the screen to stay usable.
            Assert.Warn("iOS: tapping 'Continue with Apple' showed no Sign in with Apple sheet (no Apple ID on the test device; " +
                        $"evidence {page.SaveEvidence("settings_apple")}); verify the Apple sheet manually on a real iPhone");
        }

        CheckBackOnSettings("After tapping the Apple option");
    }

    [When("user taps settings back button")]
    public void WhenTapSettingsBack() => Settings.TapBack();

    [Then("menu should be displayed")]
    public void ThenMenuDisplayed() =>
        Assert.That(PageFactory.Home().IsMenuDisplayed(), Is.True, $"Menu was not displayed (evidence {Settings.SaveEvidence("menu")})");

    [When("user taps menu back button")]
    public void WhenTapMenuBack() => PageFactory.Home().TapMenuBack();

    [Then("home screen should be displayed")]
    public void ThenHomeDisplayed()
    {
        Check(PageFactory.Home().IsHomeHeaderVisible(10), $"Home was not displayed (evidence {Settings.SaveEvidence("home")})");
        AssertDeferredChecks();
    }

    // ---------- Resilience ----------

    [When("app is sent to background")]
    public void WhenAppBackground()
    {
        if (TestHost.Platform == MobilePlatform.Ios)
        {
            BackgroundApp(3);
            return;
        }

        // Android: Home, then the app is resumed by the next step (Appium's background command would reopen it through
        // the launcher icon intent, which shows home instead of the open screen: see WhenAppForeground).
        ((OpenQA.Selenium.Appium.Android.AndroidDriver)Driver).PressKeyCode(3);
        Thread.Sleep(3000);
    }

    /// <summary>
    /// Android: resumes Shoppix from Recents (app switcher), the way a user returns to a running app; the launcher icon
    /// (Appium activateApp / background) reopens it on home instead (probe 2026-12-05, recorded as a finding).
    /// </summary>
    [When("app is brought to foreground")]
    public void WhenAppForeground()
    {
        if (TestHost.Platform == MobilePlatform.Android)
        {
            ((OpenQA.Selenium.Appium.Android.AndroidDriver)Driver).PressKeyCode(187);
            Thread.Sleep(1500);
            var card = Driver.FindElements(OpenQA.Selenium.By.XPath(
                "//*[@clickable='true' and (@content-desc='Shoppix' or @text='Shoppix' or starts-with(@content-desc,'Shoppix'))]"));
            if (card.Count > 0)
            {
                card[0].Click();
                Thread.Sleep(1500);
                return;
            }

            Console.WriteLine("WARNING: the Shoppix card was not found in Recents; resuming through the launcher intent instead");
        }

        if (!PageSource().Contains(AppPackage))
        {
            ActivateApp();
        }
    }

    private static string PageSource()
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

    [When("device orientation is changed")]
    public void WhenOrientationChanged()
    {
        var rotatable = (OpenQA.Selenium.IRotatable)Driver;
        try
        {
            rotatable.Orientation = OpenQA.Selenium.ScreenOrientation.Landscape;
            _context["settings_orientation"] = rotatable.Orientation.ToString();
        }
        catch (Exception ex)
        {
            // The app may lock portrait: then the screen just has to stay usable.
            _context["settings_orientation"] = $"not changed ({ex.Message.Split('\n')[0]})";
        }

        Console.WriteLine($"Orientation after rotating: {_context["settings_orientation"]}");
    }

    [Then("settings screen should be displayed correctly")]
    public void ThenSettingsDisplayedCorrectly()
    {
        var shownRotated = Settings.IsDisplayed(6);
        var evidence = shownRotated ? "" : Settings.SaveEvidence("settings_rotated");
        try
        {
            ((OpenQA.Selenium.IRotatable)Driver).Orientation = OpenQA.Selenium.ScreenOrientation.Portrait;
        }
        catch
        {
            // already portrait / locked
        }

        Check(shownRotated, $"Settings screen not displayed after rotating ({_context["settings_orientation"]}; evidence {evidence})");
        Check(Settings.IsDisplayed(6), "Settings screen not displayed after rotating back to portrait");
    }

    /// <summary>Android: the system back closes the Facebook login (Facebook app or Chrome tab) and returns to settings.</summary>
    [Then("Android back from the Facebook login should return to settings")]
    public void ThenAndroidBackFromFacebook()
    {
        if (TestHost.Platform != MobilePlatform.Android)
        {
            return;
        }

        Settings.TapOption(SettingsOption.Facebook);
        if (Settings.IsFacebookFlowShown())
        {
            SafeBack();
            Thread.Sleep(1000);
            CheckBackOnSettings("Android back from the Facebook login");
        }
        else
        {
            Check(false, $"Facebook option: the Facebook login was not displayed (evidence {Settings.SaveEvidence("settings_facebook")})");
            CheckBackOnSettings("Facebook option");
        }

        AssertDeferredChecks();
    }
}