using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Core;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>Settings -> Change email steps (the current password is never validated or filtered).</summary>
public sealed partial class SettingsSteps
{
    private const string ChangeEmailResultKey = "settings_change_email_result";
    private const string InvalidEmailResultKey = "settings_invalid_email_result";
    private const string EmailChangeKey = "settings_email_change";

    // Clearly invalid addresses (no TLD-less or other debatable formats).
    private static readonly string[] InvalidEmails = { "abc", "abc@", "@test.com", "abc@@test.com", "abc test@test.com" };

    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromSeconds(30) };

    private sealed record EmailChange(string OldEmail, string NewEmail, DateTime RequestedAtUtc, ChangeEmailResult Result);

    private ChangeEmailPage ChangeEmail => PageFactory.ChangeEmail();

    /// <summary>On the change email screen, logged in with the scenario's account (also after a forced logout).</summary>
    private ChangeEmailPage EnsureOnChangeEmail()
    {
        var page = ChangeEmail;
        if (AccountFlows.LoggedInEmail == CurrentAccount.Email && page.IsDisplayed(2))
        {
            return page;
        }

        AccountFlows.AcknowledgeForcedLogout();
        var (email, password) = CurrentAccount;
        AccountFlows.EnsureLoggedInAs(email, password);
        return AccountFlows.OpenChangeEmail();
    }

    /// <summary>Submits the filled form; a forced logout is acknowledged so the scenario can continue.</summary>
    private ChangeEmailResult SubmitChangeEmail(ChangeEmailPage page, string context, double timeout = 25, string? screenshot = null)
    {
        if (screenshot is not null)
        {
            ScenarioEvidence.AttachScreen($"1. Before: New email {screenshot} and the password typed, then Change email is tapped");
        }

        var result = page.SubmitAndWait(timeout);
        Console.WriteLine($"Change email {context} -> {result.Outcome} {Show(result.Message)}");
        if (screenshot is not null)
        {
            ScenarioEvidence.AttachScreen($"2. Result: {Show(result.Message)}");
        }

        if (result.Outcome == ChangeEmailOutcome.ForcedLogout)
        {
            AccountFlows.AcknowledgeForcedLogout();
        }
        else
        {
            page.DismissAlert(result);
        }

        return result;
    }

    /// <summary>An email change that should have been rejected went through: track the account's new email.</summary>
    private void TrackUnexpectedEmailChange(ChangeEmailResult result, string newEmail)
    {
        if (result.Outcome != ChangeEmailOutcome.Success || Fresh is not { } account)
        {
            return;
        }

        account.Email = newEmail;
        AccountFlows.NoteEmailChanged(newEmail);
    }

    // ---------- Preconditions ----------

    [Given("user is logged in and on change email screen")]
    public void GivenAnyUserOnChangeEmail()
    {
        var (email, password) = UseSessionAccount();

        // Reuse the open screen instead of going home and back.
        var page = ChangeEmail;
        if (AccountFlows.LoggedInEmail == email && page.IsDisplayed(1))
        {
            page.DismissAlert(0.5);
            page.ClearForm();
            return;
        }

        AccountFlows.EnsureLoggedInAs(email, password);
        AccountFlows.OpenChangeEmail();
    }

    [Given("a fresh account is registered and user is on change email screen")]
    public void GivenFreshUserOnChangeEmail()
    {
        if (ReuseOpenFreshScreen(() => ChangeEmail.IsDisplayed(1)))
        {
            ChangeEmail.DismissAlert(0.5);
            ChangeEmail.ClearForm();
            return;
        }

        RegisterFresh("ce");
        AccountFlows.OpenChangeEmail();
    }

    // ---------- UI ----------

    [Then("change email screen should display expected UI content")]
    public void ThenChangeEmailUi()
    {
        var page = ChangeEmail;
        Assert.Multiple(() =>
        {
            Assert.That(page.IsTitleVisible(), Is.True, "Change email title not visible");
            Assert.That(page.IsBackButtonVisible(), Is.True, "Back button not visible");
            Assert.That(page.CurrentEmail(), Is.EqualTo(CurrentAccount.Email).IgnoreCase, "Current email is not the logged-in email");
            Assert.That(page.MissingTexts(), Is.Empty, "Field labels / placeholders missing");
            Assert.That(page.IsPasswordToggleVisible(), Is.True, "Show-password toggle not visible on Confirm password");
            Assert.That(page.IsPasswordMasked(), Is.True, "Confirm password field is not masked");
            Assert.That(page.IsSubmitButtonVisible(), Is.True, "Change email button not visible");
            if (TestHost.Platform == MobilePlatform.Ios)
            {
                Assert.That(page.IsSubmitEnabled(), Is.False, "iOS Change email button should be disabled while the form is empty");
            }
        });

        // iOS shows the current email as plain text; Android uses an EditText that must not be editable.
        if (page is ChangeEmailPageAndroid android)
        {
            var after = android.TryTypeIntoCurrentEmail("x");
            if (!after.Equals(CurrentAccount.Email, StringComparison.OrdinalIgnoreCase))
            {
                page.TapBack();
                Assert.Fail($"Current email field is editable: typing changed it to {Show(after)}");
            }
        }
    }

    // ---------- Validation (logged-in account; nothing submitted can change it) ----------

    [When("user enters an invalid new email")]
    public void WhenEnterInvalidEmails()
    {
        var page = ChangeEmail;
        page.EnterPassword(CurrentAccount.Password);
        foreach (var email in InvalidEmails)
        {
            page.EnterNewEmail(email);
            if (TestHost.Platform == MobilePlatform.Android)
            {
                // Android validates only on submit, with an alert.
                var submitted = SubmitChangeEmail(page, $"with invalid email {Show(email)}", 8);
                if (submitted.Outcome != ChangeEmailOutcome.InvalidEmail)
                {
                    Failures.Add($"{Show(email)}: expected the {Show(ChangeEmailPage.InvalidEmailMessage)} alert, got {submitted.Outcome} {Show(submitted.Message)}");
                }

                continue;
            }

            var shown = false;
            for (var i = 0; i < 4 && !shown; i++)
            {
                shown = page.IsInvalidEmailMessageShown();
                if (!shown)
                {
                    Thread.Sleep(500);
                }
            }

            if (!shown)
            {
                Failures.Add($"{Show(email)}: no {Show(ChangeEmailPage.InvalidEmailMessage)} message (shown: {Show(page.CurrentMessages())})");
            }
        }

        if (TestHost.Platform == MobilePlatform.Android)
        {
            _context[InvalidEmailResultKey] = new ChangeEmailResult(ChangeEmailOutcome.InvalidEmail, "");
            return;
        }

        // The button is enabled with an invalid address (iOS discovery): submitting must not go through.
        page.EnterNewEmail(InvalidEmails[0]);
        _context[InvalidEmailResultKey] = SubmitChangeEmail(page, $"with invalid email {Show(InvalidEmails[0])}", 8);
    }

    [Then("change email invalid email message should be displayed")]
    public void ThenInvalidEmailMessage()
    {
        Check(Failures.Count == 0, "Invalid new emails without the invalid email message: " + string.Join("; ", Failures));
        var result = _context.Get<ChangeEmailResult>(InvalidEmailResultKey);
        Check(result.Outcome is ChangeEmailOutcome.None or ChangeEmailOutcome.InvalidEmail,
            $"Submitting an invalid email should be blocked, got {result.Outcome} {Show(result.Message)}");
    }

    [When("user leaves new email empty and enters a password")]
    public void WhenEmptyEmailWithPassword()
    {
        var page = EnsureOnChangeEmail();
        page.ClearForm();
        page.EnterPassword(CurrentAccount.Password);
    }

    [Then("change email should not be submitted")]
    public void ThenChangeEmailNotSubmitted()
    {
        var page = ChangeEmail;
        if (TestHost.Platform == MobilePlatform.Ios && !page.IsSubmitEnabled())
        {
            return;
        }

        var result = SubmitChangeEmail(page, "with an empty new email", 8);
        Check(result.Outcome is ChangeEmailOutcome.None or ChangeEmailOutcome.InvalidEmail or ChangeEmailOutcome.EmptyEmail
                && page.IsDisplayed(3),
            $"Change email with an empty new email should not be submitted, got {result.Outcome} {Show(result.Message)}");
    }

    [When("user submits change email with the current email as new email")]
    public void WhenSubmitCurrentEmail()
    {
        var page = EnsureOnChangeEmail();
        var (email, password) = CurrentAccount;
        foreach (var problem in page.FillForm(email, password))
        {
            Check(false, problem);
        }

        var result = SubmitChangeEmail(page, "with the current email", 12);
        if (result.Outcome == ChangeEmailOutcome.None && page.ShownOutcome() == ChangeEmailOutcome.SameEmail)
        {
            // iOS shows it inline while typing, so it is not new after the submit.
            result = new ChangeEmailResult(ChangeEmailOutcome.SameEmail, page.CurrentMessages());
            Console.WriteLine($"Same-email message shown inline: {Show(result.Message)}");
        }

        _context[ChangeEmailResultKey] = result;
    }

    [Then("same as current email message should be displayed")]
    public void ThenSameEmailMessage()
    {
        var result = _context.Get<ChangeEmailResult>(ChangeEmailResultKey);
        Check(result.Outcome == ChangeEmailOutcome.SameEmail,
            $"Expected the same-email message, got {result.Outcome}: {Show(result.Message)}");
    }

    [Then("change email confirm password field should keep every character typed")]
    public void ThenChangeEmailPasswordKeepsEveryCharacter()
    {
        var page = ChangeEmail;
        var results = new List<string>();
        foreach (var (name, text) in CharacterGroups)
        {
            page.EnterPassword(text);
            var actual = page.PasswordValue();
            if (!BasePage.ValueMatches(actual, text))
            {
                results.Add($"{name}: typed {Show(text)}, field holds {Show(actual)}");
            }
        }

        page.EnterPassword("");
        Assert.That(results, Is.Empty, "Change email confirm password field dropped or changed typed characters");
    }

    [Then("current email should be unchanged")]
    public void ThenCurrentEmailUnchanged()
    {
        var expected = CurrentAccount.Email;
        var page = EnsureOnChangeEmail();
        Check(page.CurrentEmail().Equals(expected, StringComparison.OrdinalIgnoreCase),
            $"Current email changed: expected {Show(expected)}, screen shows {Show(page.CurrentEmail())}");
        ScenarioEvidence.AttachScreen($"3. After: current email is still {expected}");
        AssertDeferredChecks();
    }

    // ---------- Rejected changes (fresh account) ----------

    [When("user submits change email with an already registered email")]
    public void WhenSubmitRegisteredEmail()
    {
        var page = EnsureOnChangeEmail();
        var registered = TestHost.Email;
        foreach (var problem in page.FillForm(registered, CurrentAccount.Password))
        {
            Check(false, problem);
        }

        // Never tracked as the fresh account's email: cleanup would then target the fixed account.
        var result = SubmitChangeEmail(page, $"to the already registered {Show(registered)}");
        _context[ChangeEmailResultKey] = result;
    }

    [Then("change email already registered error should be displayed")]
    public void ThenAlreadyRegisteredError()
    {
        var result = _context.Get<ChangeEmailResult>(ChangeEmailResultKey);
        Check(result.Outcome == ChangeEmailOutcome.AlreadyRegistered,
            $"Expected the already registered error, got {result.Outcome}: {Show(result.Message)}");
    }

    [When("user submits change email with a valid new email and a wrong current password")]
    public void WhenSubmitWrongPassword()
    {
        var page = EnsureOnChangeEmail();
        var newEmail = AccountFlows.FreshEmail("cx");
        page.FillForm(newEmail, "Wrong*Pass9");
        var result = SubmitChangeEmail(page, "with a wrong current password");
        TrackUnexpectedEmailChange(result, newEmail);
        _context[ChangeEmailResultKey] = result;
    }

    [Then("change email incorrect password error should be displayed")]
    public void ThenChangeEmailIncorrectPassword()
    {
        var result = _context.Get<ChangeEmailResult>(ChangeEmailResultKey);
        Check(result.Outcome == ChangeEmailOutcome.WrongPassword,
            $"Expected the incorrect password error, got {result.Outcome}: {Show(result.Message)}" +
            (result.Outcome == ChangeEmailOutcome.ForcedLogout ? " (the app logged the user out instead)" : ""));
    }

    // ---------- Successful change (fresh account) ----------

    [When("user changes email to a new address with the current password")]
    public void WhenChangeEmailWithCurrentPassword()
    {
        var account = Fresh!;
        var page = EnsureOnChangeEmail();
        var oldEmail = account.Email;
        var newEmail = AccountFlows.FreshEmail("ce");
        var problems = page.FillForm(newEmail, account.Password);
        Assert.That(problems, Is.Empty, $"Change email form did not keep the typed values (current password {Show(account.Password)})");

        var requestedAt = DateTime.UtcNow;
        var result = SubmitChangeEmail(page, $"from {oldEmail} to {newEmail} with password {Show(account.Password)}", 30);
        TrackUnexpectedEmailChange(result, newEmail);
        _context[EmailChangeKey] = new EmailChange(oldEmail, newEmail, requestedAt, result);
    }

    [Then("change email success should be displayed")]
    public void ThenChangeEmailSuccess()
    {
        var change = _context.Get<EmailChange>(EmailChangeKey);
        Assert.That(change.Result.Outcome, Is.EqualTo(ChangeEmailOutcome.Success),
            $"Expected the email change to succeed, got {change.Result.Outcome}: {Show(change.Result.Message)}");
    }

    [Then("verify email should be received on the new email and its link should open")]
    public void ThenVerifyEmailReceived()
    {
        var change = _context.Get<EmailChange>(EmailChangeKey);
        var email = GmailReader.FetchEmail(TestHost.GmailAddress, TestHost.GmailAppPassword, "Verify Email", change.NewEmail, change.RequestedAtUtc);
        Check(email is not null, $"No \"Verify Email\" email received on {change.NewEmail}");
        if (email is null)
        {
            return;
        }

        var link = email.Links.FirstOrDefault(l => l.Text.Contains("verify", StringComparison.OrdinalIgnoreCase))?.Url;
        Check(link is not null, $"\"Verify Email\" email has no \"Verify email\" link (anchors: {string.Join(", ", email.Links.Select(l => Show(l.Text)))})");
        if (link is null)
        {
            return;
        }

        try
        {
            using var response = Http.GetAsync(link).GetAwaiter().GetResult();
            var landed = response.RequestMessage?.RequestUri?.ToString() ?? "";
            Console.WriteLine($"Verify link -> {(int)response.StatusCode} {landed}");
            Check(response.IsSuccessStatusCode, $"Verification link answered {(int)response.StatusCode}: {link}");
            Check(landed.Contains("verifyemail", StringComparison.OrdinalIgnoreCase),
                $"Verification link did not lead to the verify email page (landed on {landed})");
        }
        catch (Exception ex)
        {
            Check(false, $"Verification link could not be opened ({ex.Message}): {link}");
        }
    }

    [Then("email change alert should be received on the old email")]
    public void ThenEmailChangeAlertReceived()
    {
        var change = _context.Get<EmailChange>(EmailChangeKey);
        var email = GmailReader.FetchEmail(TestHost.GmailAddress, TestHost.GmailAppPassword, "Email Change", change.OldEmail, change.RequestedAtUtc, 90);
        Check(email is not null, $"No \"Email Change\" alert email received on the old address {change.OldEmail}");
        if (email is not null)
        {
            Console.WriteLine($"Email change alert received: {Show(email.Subject)} to {email.To}");
        }
    }

    [Then("change email screen should show the new email as current email")]
    public void ThenNewEmailIsCurrent()
    {
        var change = _context.Get<EmailChange>(EmailChangeKey);
        var shown = AccountFlows.OpenChangeEmail().CurrentEmail();
        Check(shown.Equals(change.NewEmail, StringComparison.OrdinalIgnoreCase),
            $"Change email screen shows {Show(shown)} as current email instead of {Show(change.NewEmail)}");
    }

    [When("user logs out and logs in with the new email and the current password")]
    public void WhenLoginWithNewEmail()
    {
        var change = _context.Get<EmailChange>(EmailChangeKey);
        var ok = AccountFlows.TryLogin(change.NewEmail, Fresh!.Password, out var detail);
        Check(ok, $"Login with the new email {change.NewEmail} failed: {detail}");
    }

    [Then("login with the old email should fail")]
    public void ThenOldEmailLoginFails()
    {
        var change = _context.Get<EmailChange>(EmailChangeKey);
        var ok = AccountFlows.TryLogin(change.OldEmail, Fresh!.Password, out _);
        Check(!ok, $"The old email {change.OldEmail} still logs in after the change");
        AssertDeferredChecks();
    }

    // ---------- Temporary email domains (ticket 225314) ----------

    private static string TemporaryEmail(string template, int row) =>
        template.Replace("{id}", $"te{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 100_000_000}{row}");

    [When("user tries to change email to each of these temporary emails")]
    public void WhenChangeToTemporaryEmails(Table table)
    {
        var page = EnsureOnChangeEmail();
        var results = new List<(string Email, ChangeEmailResult Result)>();
        var row = 0;
        foreach (var r in table.Rows)
        {
            var email = TemporaryEmail(r["email"], ++row);
            page = EnsureOnChangeEmail();
            // The password stays typed after a refusal: only the email is typed over the previous one.
            if (row == 1 || page.PasswordValue().Length == 0)
            {
                page.FillForm(email, CurrentAccount.Password);
            }
            else
            {
                page.EnterNewEmail(email);
            }

            // Screenshot of the message: for the defect's domain (mailinator.com) and for any refusal that is not the expected one.
            var shot = r["email"].Equals("{id}@mailinator.com", StringComparison.OrdinalIgnoreCase) ? email : null;
            var result = SubmitChangeEmail(page, $"to the temporary email {email}", screenshot: shot);
            if (shot is null && result.Outcome != ChangeEmailOutcome.TemporaryEmail)
            {
                ScenarioEvidence.AttachScreen($"{email}: {result.Outcome} {Show(result.Message)} (screen after it)");
            }
            TrackUnexpectedEmailChange(result, email);
            results.Add((email, result));
        }

        Console.WriteLine("Temporary emails: " + string.Join("; ", results.Select(e => $"{e.Email}={e.Result.Outcome}")));
        _context["temporary_email_results"] = results;
    }

    [Then("^each temporary email should be refused with \"(.+)\"$")]
    public void ThenTemporaryEmailsRefused(string text)
    {
        foreach (var (email, result) in _context.Get<List<(string Email, ChangeEmailResult Result)>>("temporary_email_results"))
        {
            Check(result.Outcome == ChangeEmailOutcome.TemporaryEmail &&
                  result.Message.Contains(text, StringComparison.OrdinalIgnoreCase),
                $"'{email}' was not refused with '{text}': {result.Outcome} {Show(result.Message)}");
        }
    }

    [When("^user changes email to \"(.+)\" with the current password$")]
    public void WhenChangeEmailTo(string template)
    {
        var account = Fresh!;
        var page = EnsureOnChangeEmail();
        var oldEmail = account.Email;
        var newEmail = TemporaryEmail(template, 1);
        page.FillForm(newEmail, account.Password);
        var result = SubmitChangeEmail(page, $"from {oldEmail} to {newEmail}", 30);
        TrackUnexpectedEmailChange(result, newEmail);
        _context[EmailChangeKey] = new EmailChange(oldEmail, newEmail, DateTime.UtcNow, result);
    }

    [Then("the account email is put back to a new Gmail alias")]
    public void ThenEmailPutBack()
    {
        var account = Fresh!;
        // Any address we cannot read (e.g. the look-alike @grr-shop.com) goes back to a Gmail alias, so the next scenario
        // that reuses the account gets its mails (run rg_L_settings: the old-address alert went to grr-shop.com).
        if (account.Email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var page = EnsureOnChangeEmail();
        var alias = AccountFlows.FreshEmail("cb");
        page.FillForm(alias, account.Password);
        var result = SubmitChangeEmail(page, $"back from {account.Email} to {alias}", 30);
        TrackUnexpectedEmailChange(result, alias);
        Check(result.Outcome == ChangeEmailOutcome.Success,
            $"The account email could not be put back to a Gmail alias: {result.Outcome} {Show(result.Message)}");
        AssertDeferredChecks();
    }
}
