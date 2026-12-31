using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Registration with Facebook from the welcome screen while the waiting list is ON (artifacts/discovery/cwe c13-c20,
/// cwi i11-i22): Facebook sign-in -> waiting list form (Android: the Facebook email filled in and locked; iOS: no email
/// field) with postcode, age, the referral code and consent -> "You're one step away from joining Shoppix" (referral code
/// filled in, terms checkbox, Continue) -> tutorial. An email already used by a Shoppix account is refused (Android after
/// the waiting list "This email is already registered", iOS before it "That email is already in use by another Shoppix
/// user").
/// </summary>
public sealed class FacebookSignUpPage : BasePage
{
    public FacebookSignUpPage(AppiumDriver driver) : base(driver)
    {
    }

    private static bool Ios => TestHost.Platform == MobilePlatform.Ios;

    /// <summary>From the welcome screen to home. Returns null when the account was created, else what stopped it.</summary>
    public string? RegisterFromWelcome(string postcode, string age, string referral, double timeout = 180)
    {
        PageFactory.Welcome().TapFacebookRegistrationIcon();
        var waitingList = PageFactory.WaitingList();
        var waitingListDone = false;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            var source = PageSource();
            var lower = source.ToLowerInvariant();
            if (IsFacebookUi(source, lower))
            {
                if (PageFactory.FacebookAuth().Complete() is { } problem)
                {
                    return problem;
                }

                continue;
            }

            if (lower.Contains("already registered") || lower.Contains("already in use"))
            {
                return "Facebook registration refused: " + string.Join(" ", PageTexts(source));
            }

            if (lower.Contains("one step away from joining"))
            {
                TickTermsAndContinue();
                Thread.Sleep(1500);
                continue;
            }

            if (!waitingListDone && lower.Contains("thank you for your interest"))
            {
                try
                {
                    if (!Ios)
                    {
                        // Facebook gave no email (an account made on a phone number, FB2): the field is empty and editable.
                        var emailField = FindAll(AppiumBy.XPath("//android.widget.EditText[@resource-id='waitlist_textfield_email']")).FirstOrDefault();
                        if (emailField is not null && emailField.Enabled &&
                            (string.IsNullOrEmpty(emailField.Text) || emailField.Text == "Enter your email"))
                        {
                            Console.WriteLine("Facebook gave Shoppix no email: typing " + FacebookAccount.Email);
                            waitingList.EnterEmail(FacebookAccount.Email);
                        }
                    }

                    waitingList.EnterPostcode(postcode);
                    waitingList.SelectAgeRange(age);
                    waitingList.EnterReferralCode(referral);
                    waitingList.SetConsent(true);
                    waitingList.TapContinue();
                    waitingListDone = true;
                }
                catch (WebDriverException ex)
                {
                    Console.WriteLine("Facebook waiting list form: retrying after " + ex.GetType().Name);
                    DismissKeyboardIfNeeded();
                }

                Thread.Sleep(1500);
                continue;
            }

            if (lower.Contains("we are shoppix") || lower.Contains("would like to send you notifications") ||
                lower.Contains("menu_action_setting") || source.Contains("label=\"Menu\""))
            {
                // The notification alert can come before the tutorial shows (run cwe_ios7): look again a few times.
                for (var i = 0; i < 4; i++)
                {
                    if (PageFactory.Home().SkipTutorialIfPresent())
                    {
                        return null;
                    }
                }

                return "home was not reached after the tutorial";
            }

            Thread.Sleep(700);
        }

        return $"Facebook registration did not reach home within {timeout:0} s";
    }

    private static bool IsFacebookUi(string source, string lower) => Ios
        ? lower.Contains("facebook.com")
        : source.Contains("package=\"com.facebook.katana\"") || source.Contains("package=\"com.android.chrome\"") ||
          source.Contains("package=\"com.google.android.gms\"") || lower.Contains("save password to google");

    private void TickTermsAndContinue()
    {
        // The screen may already be changing after an earlier Continue: nothing found = nothing to do.
        if (Ios)
        {
            // 13.1.0: name = test id, label 'Square' while not ticked.
            var box = FindAll(AppiumBy.XPath(
                "//XCUIElementTypeButton[(@name='facebook_referral_checkbox_terms' or @name='Square') and @label='Square']"));
            if (box.Count > 0)
            {
                box[0].Click();
            }

            FindAll(AppiumBy.XPath("//XCUIElementTypeButton[@name='facebook_referral_button_continue' or @name='Continue']"))
                .FirstOrDefault()?.Click();
            return;
        }

        var checkbox = FindAll(AppiumBy.XPath("//*[@content-desc='facebook_referral_checkbox_terms']")).FirstOrDefault();
        if (checkbox is not null && Attr(checkbox, "checked") != "true")
        {
            checkbox.Click();
        }

        FindAll(AppiumBy.XPath("//*[@content-desc='facebook_referral_button_continue']")).FirstOrDefault()?.Click();
    }
}
