using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>
/// Settings -> Continue with email of a Facebook-only account, then Email for notifications
/// (Docs/Settings/ContinueWithEmail_discovery.md). The two scenarios share one Facebook account made by the first one; the
/// second one deletes it and gives the rewards account its email back (<see cref="FacebookAccount"/>).
/// </summary>
public sealed partial class SettingsSteps
{
    private sealed class FacebookOnlyAccount
    {
        public required string Id { get; init; }
        public required string NewEmail { get; init; }
        public string Password { get; set; } = "Mail*Pass1~";
        public DateTime ConnectRequestedUtc { get; set; }
        public bool Deleted { get; set; }
    }

    private static FacebookOnlyAccount? s_facebookAccount;

    private bool _confirmationShot;

    private bool _refreshAfterVerify;

    private ContinueWithEmailPage ContinueWithEmail => PageFactory.ContinueWithEmail();

    private EmailForNotificationsPage EmailForNotifications => PageFactory.EmailForNotifications();

    private static bool IsIos => TestHost.Platform == MobilePlatform.Ios;

    private static void Observed(string what) => Console.WriteLine("OBSERVED (defect candidate, see known defects rule): " + what);

    private FacebookOnlyAccount FacebookOnly =>
        s_facebookAccount is { Deleted: false } account
            ? account
            : throw new InconclusiveException("No Facebook-only account: \"Continue with email 1\" did not create one in this run");

    // ---------- Cleanup ----------

    /// <summary>
    /// The Facebook account can be linked to one Shoppix account only: when a scenario stops before the delete step, the
    /// account is deleted here (Facebook login + delete) and the rewards account gets its email back.
    /// </summary>
    [AfterScenario("continue_with_email", Order = 19000)]
    public void DeleteFacebookOnlyAccountIfLeft()
    {
        // Scenario 2 and every (single) known defect scenario end with their account; scenario 1 hands it to scenario 2.
        var last = !_context.ScenarioInfo.Title.StartsWith("Continue with email 1", StringComparison.Ordinal);
        if (s_facebookAccount is not { Deleted: false } account)
        {
            // No account was made (or it is deleted): only the rewards account's email may still need to be given back.
            FacebookAccount.Restore();
            return;
        }

        if (!last && _context.TestError is null)
        {
            return;
        }

        DeleteLeftAccount(account);
    }

    /// <summary>A run that had only scenario 1 (filter) still deletes its account and gives the rewards email back.</summary>
    internal static void DeleteFacebookOnlyAccountAtRunEnd()
    {
        if (s_facebookAccount is { Deleted: false } account)
        {
            DeleteLeftAccount(account);
        }
    }

    private static void DeleteLeftAccount(FacebookOnlyAccount account)
    {
        try
        {
            // Prefer the connected email's login: no Facebook auth (each one raises the captcha risk).
            string? detail = "the email is not connected";
            if (FacebookAccount.Read(account.Id) is { Status: not 1 } row && (row.ShoppixEmail ?? row.TemporaryEmail) is { } email)
            {
                detail = AccountFlows.DeleteAccount(new FreshAccount(email, account.Password), out var why) ? null : why;
            }

            if (detail is not null)
            {
                detail = DeleteFacebookOnlyAccount(account);
            }

            account.Deleted = FacebookAccount.Read(account.Id)?.Status == 1;
            detail = account.Deleted ? null : detail ?? "not deleted in the DB";

            Console.WriteLine(detail is null
                ? $"Facebook-only account {account.Id} deleted by the cleanup"
                : $"WARNING: Facebook-only account {account.Id} could not be deleted: {detail}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"WARNING: Facebook-only account cleanup failed: {ex.Message}");
        }
        finally
        {
            FacebookAccount.Restore();
        }
    }

    /// <summary>Logs in with Facebook when needed and deletes the account from Settings. Null when it was deleted.</summary>
    private static string? DeleteFacebookOnlyAccount(FacebookOnlyAccount account)
    {
        if (!AccountFlows.ReturnToHome())
        {
            if (LogInWithFacebook() is { } problem)
            {
                return problem;
            }
        }

        OpenSettingsScreen();
        if (IsIos)
        {
            // Facebook session rows: Continue with email or Apple, (Email for notifications / Apple), Deactivate, Delete.
            ((SettingsPageIos)PageFactory.Settings()).TapRow(3);
        }
        else
        {
            PageFactory.Settings().TapOption(SettingsOption.Delete);
        }

        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 90)
        {
            var source = Driver.PageSource ?? "";
            var lower = source.ToLowerInvariant();
            if (lower.Contains("login as existing user") || (lower.Contains("welcome back") && lower.Contains("forgot password")))
            {
                account.Deleted = FacebookAccount.Read(account.Id)?.Status == 1;
                AccountFlows.NoteLoggedOut();
                return account.Deleted ? null : "the app logged out but the account is not deleted in the DB";
            }

            if (IsIos ? lower.Contains("facebook.com") : source.Contains("package=\"com.facebook.katana\"") || source.Contains("package=\"com.android.chrome\"") ||
                source.Contains("package=\"com.google.android.gms\"") || lower.Contains("save password to google"))
            {
                if (PageFactory.FacebookAuth().Complete() is { } problem)
                {
                    return problem;
                }

                continue;
            }

            if (lower.Contains("enter password") || lower.Contains("please enter your password"))
            {
                return "the delete screen asks for a password (email login session)";
            }

            var target = lower.Contains("are you sure") ? "Delete"
                : lower.Contains("delete my account") ? "Delete my account"
                : lower.Contains("verify your account details") ? "Continue"
                : null;
            if (target is not null)
            {
                TapText(target);
                Thread.Sleep(800);
                continue;
            }

            Thread.Sleep(500);
        }

        return "the delete flow did not reach the welcome screen";
    }

    private static void TapText(string text)
    {
        var buttons = Driver.FindElements(IsIos
            ? OpenQA.Selenium.By.XPath($"//XCUIElementTypeButton[@label='{text}']")
            : OpenQA.Selenium.By.XPath($"//android.widget.TextView[@text='{text}']"));
        if (buttons.Count > 0)
        {
            buttons[^1].Click();
        }
    }

    private static string? LogInWithFacebook()
    {
        AccountFlows.EnsureLoginScreen();
        PageFactory.Login().TapFacebookLogin();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 60)
        {
            if (PageFactory.FacebookAuth().Complete() is { } problem)
            {
                return problem;
            }

            // The Facebook app can come back for another screen after Shoppix showed for a moment.
            var source = Driver.PageSource ?? "";
            if (source.Contains("menu_action_setting") || source.Contains("label=\"Menu\"") || source.ToLowerInvariant().Contains("we are shoppix"))
            {
                break;
            }

            Thread.Sleep(700);
        }

        PageFactory.Home().SkipTutorialIfPresent(8);
        if (!AccountFlows.WaitForHome(30))
        {
            return "home was not displayed after the Facebook login";
        }

        AccountFlows.NoteLoggedIn(FacebookAccount.Email);
        return null;
    }

    private static void OpenSettingsScreen()
    {
        var settings = PageFactory.Settings();
        if (settings.IsDisplayed(1))
        {
            return;
        }

        Assert.That(AccountFlows.ReturnToHome(), Is.True, "Home screen could not be reached to open settings");
        PageFactory.Home().OpenSettingsFromHome();
        Assert.That(settings.IsDisplayed(12), Is.True, "Settings screen was not displayed");
    }

    // ---------- Scenario 1: Facebook-only account and the form ----------

    [Given("a new Facebook-only account is registered and user is on settings screen")]
    public void GivenFacebookOnlyAccountOnSettings()
    {
        if (s_facebookAccount is { Deleted: false } left)
        {
            Assert.That(DeleteFacebookOnlyAccount(left), Is.Null, "The Facebook-only account of an earlier scenario could not be deleted");
        }
        else if (FacebookAccount.LinkedAccount() is { } leftover)
        {
            // A run that stopped half way left its Facebook-only account: delete it in the app (Facebook login, or the email
            // login of the connected email with the fixed test password).
            Console.WriteLine($"Facebook-only account {leftover.Id} ({leftover.Email}) of an earlier run is still there: deleting it");
            var stale = new FacebookOnlyAccount { Id = leftover.Id, NewEmail = leftover.Email ?? "" };
            string? detail;
            if (leftover.Email == FacebookAccount.Email)
            {
                detail = DeleteFacebookOnlyAccount(stale);
            }
            else
            {
                detail = AccountFlows.DeleteAccount(new FreshAccount(stale.NewEmail, stale.Password), out var why) ? null : why;
            }

            Assert.That(detail, Is.Null, "The Facebook-only account of an earlier run could not be deleted: " + detail);
        }

        FacebookAccount.FreeFacebookEmail();
        AccountFlows.EnsureWelcomeScreen();
        string? problem;
        try
        {
            problem = PageFactory.FacebookSignUp().RegisterFromWelcome("SW1A 1AA", "25-34", TestHost.ReferralCode);
        }
        catch (Exception ex)
        {
            problem = ex.Message;
        }

        var row = FacebookAccount.LinkedAccount();
        if (row is not null)
        {
            s_facebookAccount = new FacebookOnlyAccount { Id = row.Id, NewEmail = AccountFlows.FreshEmail("cwe") };
        }

        Assert.That(problem, Is.Null, "Facebook registration failed: " + problem);
        Assert.That(row, Is.Not.Null, "No Shoppix account is linked to the Facebook account after the registration");
        Console.WriteLine($"Facebook-only account {row!.Id}: Email {row.Email}, ShoppixEmail {row.ShoppixEmail ?? "NULL"}");
        Check(row.Email == FacebookAccount.Email && row.ShoppixEmail is null,
            $"A Facebook-only account should have the Facebook email as login and no Shoppix email (Email {row.Email}, ShoppixEmail {row.ShoppixEmail})");
        AccountFlows.NoteLoggedIn(FacebookAccount.Email);
        // The registration ends on Home: open Settings straight away (no "already on settings?" lookups).
        PageFactory.Home().OpenSettingsFromHome();
        Assert.That(Settings.IsDisplayed(12), Is.True, "Settings screen was not displayed");
    }

    [Then("settings should offer continue with email but no change email or change password")]
    public void ThenFacebookOnlySettings()
    {
        ScenarioEvidence.AttachScreen("1. Settings of a Facebook-only account");
        if (Settings.OptionTexts() is { } rows)
        {
            Console.WriteLine("Settings rows: " + string.Join(" | ", rows));
            Check(rows.Contains("Continue with email") || rows.Contains("Connect with email"),
                "Settings of a Facebook-only account do not offer 'Continue with email': " + string.Join(" | ", rows));
            if (rows.Contains("Connect with email"))
            {
                Observed("Android settings row says 'Connect with email' while its screen title is 'Continue with email'");
            }

            foreach (var absent in new[] { "Change email", "Change password", "Email for notifications", "Continue with Facebook", "Connect with Facebook" })
            {
                Check(!rows.Contains(absent), $"Settings of a Facebook-only account should not offer '{absent}'");
            }

            Check(rows.Contains("Deactivate my account") && rows.Contains("Delete account"),
                "Settings of a Facebook-only account should offer Deactivate my account and Delete account: " + string.Join(" | ", rows));
            return;
        }

        // iOS: the visible rows are not in the XCUITest tree; the hidden legacy table has no "Change email" for this account
        // and the first row opens Continue with email (next step).
        Check(!Driver.PageSource.Contains("label=\"Change email\""), "iOS settings of a Facebook-only account list 'Change email'");
    }

    [When("user opens continue with email")]
    public void WhenOpenContinueWithEmail()
    {
        if (ContinueWithEmail.IsDisplayed(1))
        {
            return;
        }

        OpenSettingsScreen();
        if (IsIos)
        {
            ((SettingsPageIos)Settings).TapRow(0);
        }
        else
        {
            Settings.TapOption(SettingsOption.ContinueWithEmail);
        }

        Assert.That(ContinueWithEmail.IsDisplayed(10), Is.True,
            $"Continue with email screen was not displayed (evidence {Settings.SaveEvidence("cwe_not_opened")})");
    }

    [Then("continue with email screen should display expected UI content")]
    public void ThenContinueWithEmailUi()
    {
        var missing = ContinueWithEmail.MissingContent();
        Check(missing.Count == 0, "Continue with email screen content missing: " + string.Join(" | ", missing));
        var values = ContinueWithEmail.Values();
        Check(values.All(v => v.Length == 0), "Continue with email fields are not empty when the screen opens: " + string.Join(" | ", values));
    }

    private static readonly string[] AndroidErrors = { "Please enter a valid email address", "Please enter a valid password", "Passwords do not match" };

    // iOS shows its errors while typing (artifacts/discovery/cwi i27).
    private static readonly string[] IosErrors =
    {
        "not a valid email address",
        "Your password must consist of at least 8 characters, one of which must be upper case, one lower case, a number and a special character.",
        "Your password and confirm password are different",
    };

    private static string[] FieldErrors => IsIos ? IosErrors : AndroidErrors;

    /// <summary>Submits (Android; iOS validates while typing) and returns the screen texts; an alert = the form was sent.</summary>
    private List<string> SubmitAndRead(string context)
    {
        var page = ContinueWithEmail;
        if (!IsIos)
        {
            page.Submit();
        }

        var texts = page.Texts();
        if (texts.Contains("OK"))
        {
            Check(false, $"{context}: the form was sent (alert: {string.Join(" | ", texts)})");
            page.DismissAlert();
        }

        return texts;
    }

    private static bool Shows(List<string> texts, string message) => texts.Any(t => t.Contains(message, StringComparison.Ordinal));

    [Then("continue with email should not be submitted with empty fields")]
    public void ThenEmptyNotSubmitted()
    {
        var page = ContinueWithEmail;
        if (IsIos)
        {
            Check(!page.IsSubmitEnabled(), "iOS Continue is enabled with empty fields");
            return;
        }

        var texts = SubmitAndRead("Empty fields");
        Check(Shows(texts, AndroidErrors[0]) && Shows(texts, AndroidErrors[1]),
            "Empty fields: expected the email and password errors, shown: " + string.Join(" | ", texts));
        Check(page.IsDisplayed(2), "Empty fields: the continue with email screen was left");
    }

    [Then("continue with email should refuse an invalid email, a weak password and a not matching confirm password at once")]
    public void ThenInvalidAllRefused()
    {
        var page = ContinueWithEmail;
        page.Fill("abc@", "abc", "abd");
        var texts = SubmitAndRead("Invalid email, weak password, other confirm");
        ScenarioEvidence.AttachScreen("2. Invalid email, weak password and not matching confirm password");
        var missing = FieldErrors.Where(m => !Shows(texts, m)).ToList();
        Check(missing.Count == 0, "Invalid values: messages not shown: " + string.Join(" | ", missing) + " (shown: " + string.Join(" | ", texts) + ")");
        Check(page.IsDisplayed(2), "Invalid values: the continue with email screen was left");
    }

    [Then("continue with email should refuse each password that breaks the password rules")]
    public void ThenEachWeakPasswordRefused(DataTable table)
    {
        var page = ContinueWithEmail;
        var email = FacebookOnly.NewEmail;
        page.Type(ContinueWithEmailPage.EmailField, email, !IsIos);
        foreach (var row in table.Rows)
        {
            var password = row["password"].Replace("{email_local_part}", email.Split('@')[0]);
            // iOS checks the password while typing: one field, keyboard left open (the confirm field is checked elsewhere).
            page.Type(ContinueWithEmailPage.PasswordField, password, !IsIos);
            if (!IsIos)
            {
                page.Type(ContinueWithEmailPage.ConfirmField, password);
            }

            var texts = SubmitAndRead($"Password {row["case"]}");
            if (IsIos && row["case"] == "contains email local part" && !Shows(texts, FieldErrors[1]))
            {
                // Not sent (the server would connect the email): iOS only checks the format while typing.
                Observed($"iOS does not flag a password containing the email's local part while typing ('{password}'); Android refuses it");
                continue;
            }

            Check(Shows(texts, FieldErrors[1]), $"Password {row["case"]} ('{password}') was not refused with the password message (shown: {string.Join(" | ", texts)})");
            // iOS: only the password field is retyped, so the confirm field keeps its earlier value (its message is right).
            Check(!Shows(texts, FieldErrors[0]) && (IsIos || !Shows(texts, FieldErrors[2])),
                $"Password {row["case"]}: an email or confirm error is shown for a valid email and a matching confirm password ({string.Join(" | ", texts)})");
        }

        if (IsIos)
        {
            // The password message is checked live: a valid password must clear it, else the rows above read a stale message.
            page.Type(ContinueWithEmailPage.PasswordField, "Valid*Pass1", false);
            var texts = page.Texts();
            Check(!Shows(texts, FieldErrors[1]), "iOS keeps the password message for a valid password: the password checks above are not live");
        }
    }

    [Then("continue with email password visibility toggles should show and mask the passwords")]
    public void ThenTogglesWork()
    {
        var page = ContinueWithEmail;
        const string Value = "Show*Pass1";
        page.Type(ContinueWithEmailPage.PasswordField, Value, false);
        page.Type(ContinueWithEmailPage.ConfirmField, Value);
        foreach (var field in new[] { ContinueWithEmailPage.PasswordField, ContinueWithEmailPage.ConfirmField })
        {
            Check(page.IsMasked(field), $"Field {field} is not masked before its toggle is tapped");
            page.ToggleVisibility(field);
            Check(page.IsShowing(field, Value), $"Field {field} does not show '{Value}' after its toggle is tapped");
            page.ToggleVisibility(field);
            Check(page.IsMasked(field), $"Field {field} is not masked after its toggle is tapped again");
        }
    }

    /// <summary>Submits a valid password with <paramref name="email"/> and returns the alert texts (dismissed).</summary>
    private List<string> SubmitServerCase(string email)
    {
        var page = ContinueWithEmail;
        page.Fill(email, "Shoppix@123", "Shoppix@123");
        page.Submit();
        var alert = page.WaitForAlert(15);
        ScenarioEvidence.AttachScreen($"Result for {email}");
        if (alert.Count > 0)
        {
            page.DismissAlert();
        }

        // iOS: OK on a server error closes the form (artifacts/discovery/cwi i29-i30); open it again for the next check.
        if (IsIos || !page.IsDisplayed(1))
        {
            WhenOpenContinueWithEmail();
        }

        return alert;
    }

    [Then("continue with email should refuse an email already registered to another account")]
    public void ThenRegisteredEmailRefused()
    {
        var alert = SubmitServerCase(TestHost.Email);
        var expected = IsIos ? "This account is already linked to a Shoppix account" : "User with such email already exists";
        Check(Shows(alert, expected), $"Registered email {TestHost.Email}: expected '{expected}', shown: {string.Join(" | ", alert)}");
        Check(FacebookAccount.Read(FacebookOnly.Id)?.TemporaryEmail is null, "Registered email: the email was stored on the account");
    }

    [Then("continue with email should refuse a temporary email domain")]
    public void ThenTemporaryDomainRefused()
    {
        var email = $"cwe{DateTime.UtcNow:MMddHHmmss}@mailinator.com";
        var alert = SubmitServerCase(email);
        const string Expected = "Temporary email domains are not allowed";
        if (!Shows(alert, Expected) && IsIos && Shows(alert, "already linked to a Shoppix account"))
        {
            // Reproduced with mailinator.com and yopmail.com in cwe_ios5 and cwe_ios9 (31/12/2026).
            Observed($"iOS temporary email domain {email} shows '{string.Join(" ", alert)}' instead of '{Expected}'");
        }
        else
        {
            Check(Shows(alert, Expected), $"Temporary email {email}: expected '{Expected}', shown: {string.Join(" | ", alert)}");
        }

        Check(FacebookAccount.Read(FacebookOnly.Id)?.TemporaryEmail is null, "Temporary email: the email was stored on the account");
    }

    [Then("continue with email back should discard the typed values")]
    public void ThenBackDiscards()
    {
        var page = ContinueWithEmail;
        page.Type(ContinueWithEmailPage.EmailField, FacebookOnly.NewEmail);
        page.TapBack();
        Check(Settings.IsDisplayed(6), "Back from continue with email did not return to settings");
        WhenOpenContinueWithEmail();
        var values = page.Values();
        Check(values.All(v => v.Length == 0), "Continue with email kept values after Back: " + string.Join(" | ", values));
        AssertDeferredChecks();
    }

    // ---------- Scenario 2: connect, verify, email for notifications, logins, delete ----------

    [Given("the Facebook-only account is on continue with email screen")]
    public void GivenFacebookOnlyOnContinueWithEmail()
    {
        _ = FacebookOnly;
        if (!ContinueWithEmail.IsDisplayed(1))
        {
            WhenOpenContinueWithEmail();
        }
    }

    [When("user connects a new email with a special character password")]
    public void WhenConnectNewEmail()
    {
        var account = FacebookOnly;
        var page = ContinueWithEmail;
        account.ConnectRequestedUtc = DateTime.UtcNow.AddMinutes(-1);
        if (IsIos && !IosRefusesLocalPartPassword(account))
        {
            return;
        }

        page.Fill(account.NewEmail, account.Password, account.Password);
        page.Submit();
    }

    /// <summary>
    /// iOS does not flag a password with the email's local part while typing (Android refuses it): submit it once to see
    /// whether the server refuses it. False when it was accepted (the email is then connected with that password).
    /// </summary>
    private bool IosRefusesLocalPartPassword(FacebookOnlyAccount account)
    {
        var page = ContinueWithEmail;
        var password = account.NewEmail.Split('@')[0] + "A1*";
        page.Fill(account.NewEmail, password, password);
        page.Submit();
        var alert = new List<string>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 15)
        {
            alert = page.WaitForAlert(1);
            if (alert.Count > 0 || !page.IsDisplayed(0.5))
            {
                break;
            }
        }

        if (FacebookAccount.Read(account.Id)?.TemporaryEmail == account.NewEmail)
        {
            Observed($"iOS connected the email with a password that contains its local part ('{password}'); Android refuses it");
            account.Password = password;
            return false;
        }

        Console.WriteLine("iOS refused the password with the email's local part on submit: " + string.Join(" | ", alert));
        if (alert.Count > 0)
        {
            ScenarioEvidence.AttachScreen("iOS: password with the email's local part refused on submit");
            page.DismissAlert();
        }

        WhenOpenContinueWithEmail();
        return true;
    }

    [Then("the email should be connected and continue with email should not be offered again")]
    public void ThenEmailConnected()
    {
        var account = FacebookOnly;
        var alert = IsIos
            ? (Settings.IsDisplayed(3) ? new List<string>() : ContinueWithEmail.WaitForAlert(4))
            : ContinueWithEmail.WaitForAlert(15);
        ScenarioEvidence.AttachScreen("3. After connecting the new email");
        if (IsIos)
        {
            Console.WriteLine("iOS after connect: " + (alert.Count == 0 ? "no message, back on settings" : string.Join(" | ", alert)));
        }
        else
        {
            Check(Shows(alert, "Email Connected") && Shows(alert, "Your email has been connected successfully."),
                "Expected 'Email Connected' / 'Your email has been connected successfully.', shown: " + string.Join(" | ", alert));
        }

        if (alert.Count > 0)
        {
            ContinueWithEmail.DismissAlert();
        }

        Check(Settings.IsDisplayed(10), "Settings were not displayed after the email was connected");
        var row = FacebookAccount.Read(account.Id);
        Check(row?.TemporaryEmail == account.NewEmail && row.ShoppixEmail is null,
            $"DB after connect: expected the new email waiting for verification (TemporaryEmail {row?.TemporaryEmail}, ShoppixEmail {row?.ShoppixEmail})");

        if (Settings.OptionTexts() is { } before)
        {
            // Android reloads the rows when settings are opened from Home again (user, 31/12/2026: not a defect).
            Console.WriteLine("Settings rows right after connect (before Home): " + string.Join(" | ", before));
            ReopenSettingsViaHome();
            var rows = Settings.OptionTexts()!;
            Console.WriteLine("Settings rows after connect (Home and back): " + string.Join(" | ", rows));
            Check(!rows.Contains("Connect with email") && !rows.Contains("Continue with email"),
                "Settings still offer continue with email after the email was connected: " + string.Join(" | ", rows));
            Check(!rows.Contains("Email for notifications"), "Email for notifications is offered before the new email is verified");
            return;
        }

        // iOS: rows are not in the tree; the second row opens "Email for notifications" once it is offered, else Deactivate.
        ReopenSettingsViaHome();
        ScenarioEvidence.AttachScreen("iOS settings after connect (Home and back)");
        ((SettingsPageIos)Settings).TapRow(1);
        var opened = "";
        var wait = System.Diagnostics.Stopwatch.StartNew();
        while (opened.Length == 0 && wait.Elapsed.TotalSeconds < 8)
        {
            var source = Driver.PageSource ?? "";
            opened = source.Contains("label=\"Deactivate account\"") ? "deactivate"
                : source.Contains("Please choose your email of preference") ? "efn" : "";
        }

        if (opened == "efn")
        {
            ScenarioEvidence.AttachScreen("iOS Email for notifications before the email is verified");
            Observed("iOS offers 'Email for notifications' before the new email is verified: " +
                     string.Join(" | ", EmailForNotifications.Options().Select(o => o.Email)));
            EmailForNotifications.TapBack();
        }
        else
        {
            Console.WriteLine($"iOS settings after connect: Email for notifications not offered before the verification (row 2 opened: {(opened.Length == 0 ? "unknown" : opened)})");
            Check(opened == "deactivate", $"iOS settings after connect: row 2 opened neither Deactivate nor Email for notifications (evidence {Settings.SaveEvidence("cwe_after_connect")})");
            AccountFlows.ReturnToHome();
        }
    }

    /// <summary>Settings -> Home -> menu -> Settings: the way a user sees the rows reloaded.</summary>
    private void ReopenSettingsViaHome()
    {
        Assert.That(AccountFlows.ReturnToHome(), Is.True, "Home screen could not be reached from settings");
        PageFactory.Home().OpenSettingsFromHome();
        Assert.That(Settings.IsDisplayed(12), Is.True, "Settings screen was not displayed");
    }

    /// <summary>Home pull-to-refresh, then Settings: reloads the account (new rows after the email verification).</summary>
    private void RefreshHomeAndOpenSettings()
    {
        Assert.That(AccountFlows.ReturnToHome(), Is.True, "Home screen could not be reached");
        PageFactory.UpdateReminder().RefreshHome();
        Thread.Sleep(2500); // the refresh spinner has no marker in the tree; proven wait (cwe_and16)
        PageFactory.Home().OpenSettingsFromHome();
        Assert.That(Settings.IsDisplayed(12), Is.True, "Settings screen was not displayed");
    }

    [When("the verify email link of the new email is opened")]
    public void WhenVerifyEmail()
    {
        var account = FacebookOnly;
        var (status, detail) = FacebookAccount.VerifyEmail(account.NewEmail, account.ConnectRequestedUtc);

        Console.WriteLine($"Verify email {account.NewEmail}: {status} {detail}");
        Assert.That(status, Is.InRange(200, 299), $"The verify email link of {account.NewEmail} did not verify it: {status} {detail}");
        var row = FacebookAccount.Read(account.Id);
        Check(row?.ShoppixEmail == account.NewEmail && row.TemporaryEmail is null,
            $"DB after verify: ShoppixEmail {row?.ShoppixEmail}, TemporaryEmail {row?.TemporaryEmail}");
        _refreshAfterVerify = true;
    }

    private void OpenEmailForNotifications()
    {
        if (EmailForNotifications.IsDisplayed(1))
        {
            return;
        }

        OpenSettingsScreen();
        if (IsIos)
        {
            if (_refreshAfterVerify)
            {
                // iOS settings are stale after the verification too (run cwe_ios9: row 2 still opened Deactivate).
                RefreshHomeAndOpenSettings();
                _refreshAfterVerify = false;
            }

            ((SettingsPageIos)Settings).TapRow(1);
        }
        else
        {
            if (_refreshAfterVerify)
            {
                // Retest 31/12/2026 (run cwe_and16): the row shows after a Home pull-to-refresh, not on resume, Home and back
                // or 30 s later. A Home refresh reloading data is by design (see Home rules).
                RefreshHomeAndOpenSettings();
                _refreshAfterVerify = false;
                var rows = Settings.OptionTexts() ?? new List<string>();
                Console.WriteLine("Settings rows after verify (Home pull-to-refresh and back): " + string.Join(" | ", rows));
                Check(rows.Contains("Email for notifications"),
                    $"Email for notifications is not offered after the verification and a Home refresh: {string.Join(" | ", rows)} (evidence {Settings.SaveEvidence("efn_missing")})");
            }

            Assert.That(Settings.TapOption(SettingsOption.EmailForNotifications), Is.True, "Settings option Email for notifications missing");
        }

        Assert.That(EmailForNotifications.IsDisplayed(10), Is.True,
            $"Email for notifications screen was not displayed (evidence {Settings.SaveEvidence("efn_not_opened")})");
    }

    private string Selected(IReadOnlyList<EmailForNotificationsPage.Option>? options = null)
    {
        options ??= EmailForNotifications.Options();
        Console.WriteLine("Email for notifications: " + string.Join(" | ", options.Select(o => $"{o.Email}{(o.Selected ? " (selected)" : "")}")));
        return options.Where(o => o.Selected).Select(o => o.Email).FirstOrDefault() ?? "";
    }

    [Then("email for notifications should list the new email selected and the Facebook email")]
    public void ThenEmailForNotificationsList()
    {
        OpenEmailForNotifications();
        ScenarioEvidence.AttachScreen("4. Email for notifications after the email was verified");
        var page = EmailForNotifications;
        var missing = page.MissingContent();
        Check(missing.Count == 0, "Email for notifications content missing: " + string.Join(" | ", missing));
        var options = page.Options();
        var emails = options.Select(o => o.Email).ToList();
        Check(emails.SequenceEqual(new[] { FacebookOnly.NewEmail, FacebookAccount.Email }, StringComparer.OrdinalIgnoreCase),
            $"Expected the new email and the Facebook email, shown: {string.Join(" | ", emails)}");
        Check(Selected(options).Equals(FacebookOnly.NewEmail, StringComparison.OrdinalIgnoreCase), "The new email is not selected");
    }

    private void ChooseAndContinue(string email)
    {
        var page = EmailForNotifications;
        page.Choose(email);
        page.TapContinue();
        var confirmation = page.WaitForConfirmation();
        if (!_confirmationShot)
        {
            ScenarioEvidence.AttachScreen($"Confirmation for {email}");
            _confirmationShot = true;
        }

        Check(Shows(confirmation, "Please confirm") && confirmation.Any(t => t.Contains(email, StringComparison.OrdinalIgnoreCase)),
            $"The confirmation does not name {email}: {string.Join(" | ", confirmation)}");
    }

    private void CheckNotificationEmail(string expected, string context)
    {
        var email = FacebookAccount.Read(FacebookOnly.Id)?.Email;
        Check(string.Equals(email, expected, StringComparison.OrdinalIgnoreCase), $"{context}: the notification email (AppUser.Email) is {email}, expected {expected}");
    }

    [When("user chooses the Facebook email for notifications and cancels the confirmation")]
    public void WhenChooseFacebookAndCancel()
    {
        ChooseAndContinue(FacebookAccount.Email);
        EmailForNotifications.Confirm(false);
    }

    [Then("the notification email should stay unchanged")]
    public void ThenNotificationEmailUnchanged()
    {
        Check(EmailForNotifications.IsDisplayed(4), "Cancel on the confirmation left the Email for notifications screen");
        CheckNotificationEmail(FacebookOnly.NewEmail, "After Cancel");
    }

    [When("user chooses the Facebook email for notifications and confirms")]
    public void WhenChooseFacebookAndConfirm()
    {
        ChooseAndContinue(FacebookAccount.Email);
        EmailForNotifications.Confirm(true);
    }

    [Then("the Facebook email should be saved as the notification email and shown selected")]
    public void ThenFacebookEmailSaved()
    {
        Check(Settings.IsDisplayed(8), "Settings were not displayed after the choice was confirmed");
        CheckNotificationEmail(FacebookAccount.Email, "After OK");
        OpenEmailForNotifications();
        Check(Selected().Equals(FacebookAccount.Email, StringComparison.OrdinalIgnoreCase), "The Facebook email is not shown selected after it was saved");
    }

    [Then("leaving email for notifications with back should not save another choice")]
    public void ThenBackDoesNotSave()
    {
        EmailForNotifications.Choose(FacebookOnly.NewEmail);
        EmailForNotifications.TapBack();
        Check(Settings.IsDisplayed(6), "Back from Email for notifications did not return to settings");
        CheckNotificationEmail(FacebookAccount.Email, "After Back");
        OpenEmailForNotifications();
        Check(Selected().Equals(FacebookAccount.Email, StringComparison.OrdinalIgnoreCase), "After Back without saving, the Facebook email is not selected");
    }

    [When("user chooses the new email for notifications and confirms")]
    public void WhenChooseNewAndConfirm()
    {
        ChooseAndContinue(FacebookOnly.NewEmail);
        EmailForNotifications.Confirm(true);
    }

    [Then("the new email should be saved as the notification email")]
    public void ThenNewEmailSaved()
    {
        Check(Settings.IsDisplayed(8), "Settings were not displayed after the choice was confirmed");
        CheckNotificationEmail(FacebookOnly.NewEmail, "After choosing the new email");
    }

    private static void LogOut()
    {
        Assert.That(AccountFlows.ReturnToHome(), Is.True, "Home screen could not be reached to log out");
        PageFactory.Home().LogoutFromMenu();
        Assert.That(AccountFlows.WaitForLoggedOutScreen(), Is.True, "The app did not log out");
    }

    [When("user logs out and logs in with the new email and its password")]
    public void WhenLoginWithConnectedEmail()
    {
        LogOut();
        AccountFlows.LoginAs(FacebookOnly.NewEmail, FacebookOnly.Password);
    }

    [Then("settings should offer change email with the new email and change password")]
    public void ThenEmailLoginSettings()
    {
        OpenSettingsScreen();
        if (Settings.OptionTexts() is { } rows)
        {
            Console.WriteLine("Settings rows (email login): " + string.Join(" | ", rows));
            foreach (var expected in new[] { "Change email", "Change password", "Email for notifications" })
            {
                Check(rows.Contains(expected), $"Email login settings do not offer '{expected}': {string.Join(" | ", rows)}");
            }
        }

        ScenarioEvidence.AttachScreen("5. Settings after logging in with the new email");
        Assert.That(Settings.TapOption(SettingsOption.ChangeEmail), Is.True, "Change email option missing");
        var changeEmail = PageFactory.ChangeEmail();
        Assert.That(changeEmail.IsDisplayed(10), Is.True, $"Change email screen was not displayed (evidence {Settings.SaveEvidence("cwe_change_email")})");
        var shown = changeEmail.CurrentEmail();
        Check(shown.Equals(FacebookOnly.NewEmail, StringComparison.OrdinalIgnoreCase), $"Change email shows {shown} as the current email, expected {FacebookOnly.NewEmail}");
    }

    [When("user logs out and logs in with Facebook")]
    public void WhenLoginWithFacebook()
    {
        LogOut();
        Assert.That(LogInWithFacebook(), Is.Null, "Facebook login failed");
    }

    [Then("the same account should be logged in")]
    public void ThenSameAccount()
    {
        Check(FacebookAccount.LinkedAccount()?.Id == FacebookOnly.Id, "The Facebook account is not linked to the same Shoppix account any more");
        OpenSettingsScreen();
        if (Settings.OptionTexts() is { } rows)
        {
            Check(rows.Contains("Email for notifications") && !rows.Contains("Change password"),
                "Facebook login settings should offer Email for notifications and no Change password: " + string.Join(" | ", rows));
        }
    }

    [When("user deletes the account from its email login")]
    public void WhenDeleteFromEmailLogin()
    {
        // Deleting from the email session needs no Facebook re-check: one Facebook auth less per run (captcha risk).
        var account = FacebookOnly;
        var ok = AccountFlows.DeleteAccount(new FreshAccount(account.NewEmail, account.Password), out var why);
        account.Deleted = ok && FacebookAccount.Read(account.Id)?.Status == 1;
        Assert.That(account.Deleted, Is.True, "The account was not deleted from its email login: " + why);
    }

    [Then("the account should be deleted and Facebook freed for the next run")]
    public void ThenDeletedAndFreed()
    {
        Check(FacebookAccount.LinkedAccount() is null, "The Facebook account is still linked to an active Shoppix account");
        Check(FacebookAccount.Restore(), "The rewards account did not get its email back");
        AssertDeferredChecks();
    }

    // ---------- Known defects (@ignore until the user decides) ----------

    [Then("the continue with email row should say {string}")]
    public void ThenRowSays(string text)
    {
        var rows = Settings.OptionTexts();
        Assert.That(rows is null || rows.Contains(text), Is.True, $"Settings rows: {string.Join(" | ", rows ?? new List<string>())}");
    }

    [Then("continue with email should refuse a temporary email domain with {string}")]
    public void ThenTemporaryDomainMessage(string message)
    {
        var alert = SubmitServerCase($"cwe{DateTime.UtcNow:MMddHHmmss}@mailinator.com");
        Assert.That(Shows(alert, message), Is.True, "Shown: " + string.Join(" | ", alert));
    }

    [Then("continue with email should not connect the email with a password containing its local part")]
    public void ThenLocalPartPasswordRefused()
    {
        var account = FacebookOnly;
        Assert.That(IsIos ? IosRefusesLocalPartPassword(account) : AndroidRefusesLocalPartPassword(account), Is.True,
            "The email was connected with a password that contains its local part");
    }

    private bool AndroidRefusesLocalPartPassword(FacebookOnlyAccount account)
    {
        var password = account.NewEmail.Split('@')[0] + "A1*";
        ContinueWithEmail.Fill(account.NewEmail, password, password);
        var texts = SubmitAndRead("Password with the email's local part");
        return Shows(texts, AndroidErrors[1]) && FacebookAccount.Read(account.Id)?.TemporaryEmail is null;
    }
}

/// <summary>Run-end cleanup of the Continue with email account (test-run hooks cannot sit in the feature-scoped steps class).</summary>
[Binding]
public sealed class ContinueWithEmailRunCleanup
{
    // Order 0: before Hooks.AfterTestRun quits the driver.
    [AfterTestRun(Order = 0)]
    public static void DeleteLeftFacebookAccount() => SettingsSteps.DeleteFacebookOnlyAccountAtRunEnd();
}
