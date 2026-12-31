using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.iOS;
using Shoppix.MobileApp.Automation.Core;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Completes the Facebook sign-in that a Shoppix Facebook button starts (registration, login, delete re-check), with the
/// test Facebook account (Docs/Settings/ContinueWithEmail_discovery.md):
/// <list type="bullet">
/// <item>Android local: the logged-in Facebook app answers by itself (sometimes "Continue as ..."): nothing to type.</item>
/// <item>iOS: system alert "... Wants to Use limited.facebook.com" -> Continue; Safari "Continue as ..." when Facebook
/// remembers the session, else its login form. A new device then asks for a passkey: "Try another way" -> Email -> the
/// security code Facebook mails to FB_EMAIL is read from Gmail (no captcha seen, run of 30/12/2026).</item>
/// <item>Android BrowserStack: m.facebook.com in a Chrome tab asks for a human challenge (FunCaptcha) after a few logins:
/// reported as blocked, never solved.</item>
/// </list>
/// </summary>
public sealed class FacebookAuthPage : BasePage
{
    public FacebookAuthPage(AppiumDriver driver) : base(driver)
    {
    }

    private static bool Ios => TestHost.Platform == MobilePlatform.Ios;

    /// <summary>
    /// Drives the Facebook sign-in until Shoppix is in front again. Returns null when done, else why it could not finish.
    /// </summary>
    public string? Complete(double timeout = 150)
    {
        var sw = Stopwatch.StartNew();
        var codeAsked = false;
        var codeTyped = false;
        var seenFacebook = false;
        var codeRequestedAt = DateTime.UtcNow;
        var credentialsTyped = false;
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            try
            {
            if (Step() is { } done)
            {
                return done.Length == 0 ? null : done;
            }
            }
            catch (WebDriverException ex) when (sw.Elapsed.TotalSeconds < timeout)
            {
                // The screen changed under a tap (stale element / transition): read it again.
                Console.WriteLine("Facebook sign-in: retrying after " + ex.GetType().Name);
                Thread.Sleep(800);
            }
        }

        return $"the Facebook sign-in did not return to Shoppix within {timeout:0} s";

        // One look at the screen and one action: null = keep going, "" = done, else the problem.
        string? Step()
        {
            var source = PageSource();
            var lower = source.ToLowerInvariant();
            if (!Ios)
            {
                // Google autofill offers to save the Facebook password (run cwe_and2): never save it.
                if (lower.Contains("save password to google"))
                {
                    var notNow = FindAll(AppiumBy.XPath("//*[@text='NOT NOW' or @text='Not now' or @text='No thanks']"));
                    if (notNow.Count > 0)
                    {
                        notNow[0].Click();
                    }
                    else
                    {
                        SafeBack();
                    }

                    Thread.Sleep(800);
                    return null;
                }

                if (lower.Contains("human") && (lower.Contains("verify you") || lower.Contains("you are human") || lower.Contains("you're human") || lower.Contains("recaptcha")))
                {
                    return "Facebook asks for a human challenge (captcha) on this device: Facebook sign-in cannot be automated here";
                }

                if (source.Contains("package=\"com.google.android.gms\"") && !source.Contains("package=\"com.facebook.katana\""))
                {
                    // Google's autofill list is a window of its own over the Facebook app.
                    SafeBack();
                    Thread.Sleep(600);
                    return null;
                }

                if (source.Contains("package=\"com.facebook.katana\""))
                {
                    seenFacebook = true;
                    // Meta's security prompt (30/12/2026): the user allows a password change, but done by hand, never here.
                    if (lower.Contains("change your password") && lower.Contains("secure"))
                    {
                        return "Meta asks to change the Facebook password (security prompt in the Facebook app)";
                    }

                    // The Facebook app may ask for the Meta account password again (run cwe_and1, after web logins elsewhere).
                    var password = FindAll(AppiumBy.XPath("//*[@package='com.facebook.katana']//android.widget.EditText"));
                    if (password.Count > 0 && lower.Contains("password") && !credentialsTyped)
                    {
                        password[0].Click();
                        password[0].SendKeys(FacebookAccount.Password);
                        credentialsTyped = true;
                        // Google's autofill list and the keyboard cover the Log in button: close them first.
                        for (var i = 0; i < 2 && (PageSource().Contains("package=\"com.google.android.gms\"") || KeyboardShown()); i++)
                        {
                            SafeBack();
                            Thread.Sleep(500);
                        }

                        var login = FindAll(AppiumBy.XPath("//*[@package='com.facebook.katana' and (@text='Log in' or @content-desc='Log in') and @clickable='true']"));
                        (login.Count > 0 ? login[0] : Find(AppiumBy.XPath("//*[@package='com.facebook.katana' and (@text='Log in' or @content-desc='Log in')]"), 4)).Click();
                        Thread.Sleep(4000);
                        return null;
                    }

                    By Katana(string text) => AppiumBy.XPath(
                        $"//*[@package='com.facebook.katana' and (@text='{text}' or @content-desc='{text}')]");

                    // "Session expired - Please log in again." (run cwe_and10): OK leads to the login.
                    if (lower.Contains("session expired") && FindAll(Katana("OK")) is { Count: > 0 } ok)
                    {
                        ok[0].Click();
                        Thread.Sleep(1500);
                        return null;
                    }

                    if (lower.Contains("enter the code") || lower.Contains("check your email"))
                    {
                        if (codeTyped)
                        {
                            Thread.Sleep(1000);
                            return null;
                        }

                        var code = FetchSecurityCode(codeRequestedAt.AddSeconds(-30));
                        if (code is null)
                        {
                            return "the Facebook security code mail did not arrive";
                        }

                        var codeFields = FindAll(AppiumBy.XPath("//*[@package='com.facebook.katana']//android.widget.EditText"));
                        if (codeFields.Count == 0)
                        {
                            Thread.Sleep(1000);
                            return null;
                        }

                        codeFields[0].Click();
                        codeFields[0].SendKeys(code);
                        codeTyped = true;
                        if (KeyboardShown())
                        {
                            SafeBack();
                        }

                        FindAll(Katana("Continue")).LastOrDefault()?.Click();
                        Thread.Sleep(4000);
                        return null;
                    }

                    if (lower.Contains("choose a way to confirm"))
                    {
                        var email = FindAll(AppiumBy.XPath(
                            "//*[@package='com.facebook.katana' and (starts-with(@content-desc,'Email') or starts-with(@text,'Email'))]"));
                        if (email.Count == 0)
                        {
                            return "Facebook offers no email code to confirm the login";
                        }

                        codeRequestedAt = DateTime.UtcNow;
                        email[0].Click();
                        Thread.Sleep(500);
                        FindAll(Katana("Continue")).LastOrDefault()?.Click();
                        codeAsked = true;
                        Thread.Sleep(3000);
                        return null;
                    }

                    if (lower.Contains("try another way") && !codeAsked)
                    {
                        FindAll(Katana("Try another way")).FirstOrDefault()?.Click();
                        Thread.Sleep(2500);
                        return null;
                    }

                    var cont = FindAll(AppiumBy.XPath("//*[@package='com.facebook.katana' and (starts-with(@text,'Continue') or starts-with(@content-desc,'Continue'))]"));
                    if (cont.Count > 0)
                    {
                        cont[0].Click();
                    }

                    Thread.Sleep(700);
                    return null;
                }

                if (source.Contains("package=\"com.android.chrome\""))
                {
                    return "Facebook opened its web login in Chrome (no Facebook app session on this device)";
                }

                // Right after the tap Shoppix is still in front: give the Facebook app time to open (run cwe_and11).
                if (!seenFacebook && sw.Elapsed.TotalSeconds < 5)
                {
                    Thread.Sleep(500);
                    return null;
                }

                return "";
            }

            if (lower.Contains("limited.facebook.com") && lower.Contains("wants to use"))
            {
                TapButton("Continue");
                Thread.Sleep(700);
                return null;
            }

            var continueAs = FindAll(new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label BEGINSWITH 'Continue as'"));
            if (continueAs.Count > 0)
            {
                continueAs[0].Click();
                Thread.Sleep(800);
                return null;
            }

            if (!lower.Contains("facebook.com"))
            {
                return "";
            }

            if (lower.Contains("human") && (lower.Contains("verify you") || lower.Contains("you are human") || lower.Contains("you're human") || lower.Contains("recaptcha")))
            {
                return "Facebook asks for a human challenge (captcha): Facebook sign-in cannot be automated on this device";
            }

            if (Present(AppiumBy.XPath("//XCUIElementTypeTextField[@name='Mobile number or email address']")) && !credentialsTyped)
            {
                Find(AppiumBy.XPath("//XCUIElementTypeTextField[@name='Mobile number or email address']"), 4).SendKeys(FacebookAccount.Email);
                Find(AppiumBy.XPath("//XCUIElementTypeSecureTextField"), 4).SendKeys(FacebookAccount.Password);
                credentialsTyped = true;
                codeRequestedAt = DateTime.UtcNow;
                TapButton("Log in");
                Thread.Sleep(1500);
                return null;
            }

            // Passkey sheet of iOS ("You don't have any passwords or passkeys saved ..."), then Facebook's "Something went wrong".
            if (Present(new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND name == 'close'")) && lower.Contains("passkey"))
            {
                Find(new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND name == 'close'"), 3).Click();
                Thread.Sleep(700);
                return null;
            }

            if (lower.Contains("something went wrong") && TapButton("OK"))
            {
                Thread.Sleep(800);
                return null;
            }

            // After a login with a new password (31/12/2026, run cwe_ios4): "Save your login info to Facebook?" Save / Not now.
            if (lower.Contains("save your login info"))
            {
                var notNow = FindAll(new ByIosNSPredicate("label == 'Not now' AND (type == 'XCUIElementTypeButton' OR type == 'XCUIElementTypeLink' OR type == 'XCUIElementTypeStaticText')"));
                if (notNow.Count > 0)
                {
                    notNow[0].Click();
                    Thread.Sleep(1200);
                    return null;
                }
            }

            if (lower.Contains("enter the code that we sent"))
            {
                var code = FetchSecurityCode(codeRequestedAt.AddSeconds(-30));
                if (code is null)
                {
                    return "the Facebook security code mail did not arrive";
                }

                var field = Find(AppiumBy.XPath("//XCUIElementTypeTextField"), 4);
                field.Clear();
                field.SendKeys(code);
                TapButton("Continue");
                Thread.Sleep(2000);
                return null;
            }

            if (lower.Contains("choose a way to confirm"))
            {
                var email = FindAll(new ByIosNSPredicate("label BEGINSWITH 'Email,'"));
                if (email.Count == 0)
                {
                    return "Facebook offers no email code to confirm the login";
                }

                codeRequestedAt = DateTime.UtcNow;
                email[0].Click();
                TapButton("Continue");
                codeAsked = true;
                Thread.Sleep(1500);
                return null;
            }

            if (lower.Contains("try another way") && !codeAsked)
            {
                TapButton("Try another way");
                Thread.Sleep(1200);
                return null;
            }

            Thread.Sleep(1000);
            return null;
        }
    }

    private bool TapButton(string label)
    {
        var buttons = FindAll(new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND label == {PredicateLiteral(label)}"));
        if (buttons.Count == 0)
        {
            return false;
        }

        buttons[^1].Click();
        return true;
    }

    /// <summary>"12345678 is your security code" mail from Facebook to the Facebook email.</summary>
    private static string? FetchSecurityCode(DateTime sentAfterUtc)
    {
        var mail = GmailReader.FetchEmail(TestHost.GmailAddress, TestHost.GmailAppPassword, "is your security code",
            FacebookAccount.Email, sentAfterUtc, timeoutSeconds: 90, pollSeconds: 3);
        var code = mail is null ? null : Regex.Match(mail.Subject, @"\b(\d{6,8})\b").Groups[1].Value;
        Console.WriteLine($"Facebook security code mail: {(string.IsNullOrEmpty(code) ? "not found" : "found")}");
        return string.IsNullOrEmpty(code) ? null : code;
    }
}
