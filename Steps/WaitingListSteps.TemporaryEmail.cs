using System.Diagnostics;
using NUnit.Framework;
using OpenQA.Selenium.Appium;
using Reqnroll;
using Shoppix.MobileApp.Automation.ManageShoppix;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>
/// Ticket 225314: temporary email domains are refused by the server on the waiting list and on registration
/// (HTTP 400 INVALID_EMAIL "Temporary email domains are not allowed"). Emails are typed one after the other on the same
/// form; the form is only refilled when the app lost it (after a success Done, or a platform that leaves the form).
/// </summary>
public sealed partial class WaitingListSteps
{
    private const string TemporaryEmailText = "Temporary email domains are not allowed";

    // Android shows it in red under the form (no alert) when the waiting list refuses a request, e.g. over the per-IP limit
    // (run te_and2: the 4th request within 5 minutes). It stays on the form until it is reopened.
    private const string GenericErrorText = "Sorry, something went wrong";

    /// <summary>Messages that stay on the form after an answer, so a later read would see the old answer.</summary>
    private static bool InlineAnswerShown(string source) =>
        SourceHas(source, GenericErrorText) || SourceHas(source, "Temporary email") || SourceHas(source, "Please enter a valid email");

    private enum Answer
    {
        Accepted,
        Temporary,
        GenericError,
        FormatError,
        FormIncomplete,
        Duplicate,
        Throttled,
        RegistrationOpened,
        Home,
        InvalidRegistration,
        OtherAlert,
        None,
    }

    private sealed record EmailResult(string Email, Answer Answer, string Message, double Seconds);

    private readonly List<EmailResult> _emailResults = new();
    private readonly List<FreshAccount> _temporaryAccounts = new();
    private bool _formFilled;

    private static string ExpandEmail(string template, int row) =>
        template.Replace("{id}", $"te{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 100_000_000}{row}");

    private static bool SourceHas(string source, string text) => source.Contains(text, StringComparison.OrdinalIgnoreCase);

    private static bool AlertOkShown(string source) =>
        source.Contains("text=\"OK\"") || source.Contains("label=\"OK\"") || SourceHas(source, "Oops") || SourceHas(source, "Sorry");

    /// <summary>One page-source read per poll tells every possible answer to a waiting list or registration submit apart.</summary>
    private static (Answer Answer, string Message) WaitForAnswer(double timeout = 25)
    {
        var sw = Stopwatch.StartNew();
        var source = "";
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            try
            {
                source = StepHelpers.FullSource() ?? "";
            }
            catch (OpenQA.Selenium.WebDriverException)
            {
                Thread.Sleep(400);
                continue;
            }

            var answer =
                SourceHas(source, "Temporary email") ? Answer.Temporary
                : SourceHas(source, "Too many requests") || RateLimit.IsShown(source) ? Answer.Throttled
                : SourceHas(source, GenericErrorText) ? Answer.GenericError
                : SourceHas(source, "registered successfully") ? Answer.Accepted
                : SourceHas(source, "already on the waitlist") || SourceHas(source, "already registered") ? Answer.Duplicate
                : SourceHas(source, AccountFlows.InvalidRegistrationText) ? Answer.InvalidRegistration
                : SourceHas(source, "Please enter a valid email") ? Answer.FormatError
                : SourceHas(source, "Please select age") || SourceHas(source, "Please enter a postcode") ||
                  SourceHas(source, "confirm that you are over 18") ? Answer.FormIncomplete
                : SourceHas(source, "Confirm password") && !AlertOkShown(source) ? Answer.RegistrationOpened
                : AlertOkShown(source) ? Answer.OtherAlert
                : Answer.None;
            if (answer != Answer.None)
            {
                return (answer, PageFactory.ChangePassword().VisibleTexts(source));
            }

            Thread.Sleep(400);
        }

        return (Answer.None, "");
    }

    private static bool AccountExists(string email)
    {
        try
        {
            AppUserLookup.AppUserIdAsync(email.Trim()).GetAwaiter().GetResult();
            return true;
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("No Shoppix app user", StringComparison.Ordinal))
        {
            return false;
        }
    }

    /// <summary>Back to a waiting list form that keeps nothing from before (after a success or the registration form).</summary>
    private WaitingListPage ReopenWaitingList()
    {
        // Re-navigating after Done leaves the age dropdown unusable; a relaunch gives a working form (see ResolveDuplicateEmail).
        SoftRelaunchApp();
        ReachWelcomeAfterRelaunch();
        var page = EnsureWaitingListScreen();
        page.ResetForm();
        _formFilled = false;
        return page;
    }

    /// <summary>
    /// Types <paramref name="email"/> (over the previous one when the form is still filled), taps Continue and waits for the
    /// answer. A rate-limit answer is waited out and the same email sent again.
    /// </summary>
    private (Answer Answer, string Message, double Seconds) SubmitOnWaitingList(string email, string? referral = null)
    {
        var sw = Stopwatch.StartNew();
        for (var attempt = 1; attempt <= 12; attempt++)
        {
            var page = WaitingList;
            page.DismissStrayAlert();
            // Stage limit: 3 waiting list requests per IP every 5 minutes (also the refused ones are counted).
            RequestBudget.Waitlist.WaitForRoom($"the waiting list with {email.Trim()}");
            if (!page.IsWaitingListVisible(2) || (_formFilled && InlineAnswerShown(StepHelpers.FullSource() ?? "")))
            {
                page = ReopenWaitingList();
            }

            if (_formFilled)
            {
                page.EnterEmail(email);
            }
            else
            {
                page.FillValidForm(email, ValidUkPostcode);
                _formFilled = true;
            }

            if (referral is not null)
            {
                page.EnterReferralCode(referral);
                page.SetConsent(true);
            }

            page.TapContinue();

            var (answer, message) = WaitForAnswer();
            Console.WriteLine($"Waiting list '{email}'{(referral is null ? "" : $" + {referral}")} (attempt {attempt}) -> " +
                              $"{answer} '{message}' ({sw.Elapsed.TotalSeconds:0.0}s)");
            if (answer is Answer.FormIncomplete && attempt == 1)
            {
                // The app dropped the age or the consent after the previous answer: fill the whole form again.
                _formFilled = false;
                continue;
            }

            if (answer is not (Answer.Throttled or Answer.None or Answer.GenericError))
            {
                RequestBudget.Waitlist.Note();
            }

            if (answer != Answer.Throttled)
            {
                return (answer, message, sw.Elapsed.TotalSeconds);
            }

            page.DismissStrayAlert();
            var wait = RequestBudget.Waitlist.WaitNeeded();
            if (wait < TimeSpan.FromSeconds(60))
            {
                wait = TimeSpan.FromSeconds(60);
            }

            Console.WriteLine($"Waiting list throttled by the stage backend: retrying in {wait.TotalSeconds:0}s");
            RateLimit.KeepAliveSleep(wait);
        }

        return (Answer.Throttled, "still throttled after 12 attempts", sw.Elapsed.TotalSeconds);
    }

    /// <summary>Leaves the answer screen so the next email can be typed: OK keeps the form, Done goes to welcome.</summary>
    private void DismissAnswer(Answer answer)
    {
        if (answer == Answer.Accepted)
        {
            WaitingList.TapDone();
            // The form is still in the tree while Done animates to welcome (run te_and1: the next fill found no email field).
            PageFactory.Welcome().IsWelcomeVisible(8);
            _formFilled = false;
            return;
        }

        WaitingList.DismissStrayAlert();
    }

    [When("user submits the waiting list form with each of these emails")]
    public void WhenSubmitEachEmail(Table table)
    {
        var row = 0;
        foreach (var r in table.Rows)
        {
            var email = ExpandEmail(r["email"], ++row);
           var (answer, message, seconds) = SubmitOnWaitingList(email);
            _emailResults.Add(new EmailResult(email, answer, message, seconds));
            if (answer is Answer.Accepted or Answer.Temporary or Answer.Duplicate or Answer.OtherAlert)
            {
                DismissAnswer(answer);
            }
        }

        Console.WriteLine("Emails: " + string.Join("; ", _emailResults.Select(e => $"{e.Email.Trim()}={e.Answer} ({e.Seconds:0.0}s)")));
    }

    [Then("^every email should be refused with \"(.+)\" and the form should stay open$")]
    public void ThenEveryEmailRefused(string text)
    {
        foreach (var e in _emailResults)
        {
           var refused = e.Answer == Answer.Temporary && SourceHas(e.Message, text);
            _checks.Check(refused, () =>
                $"'{e.Email}' was not refused with '{text}': {e.Answer} '{e.Message}'");
        }

        _checks.Check(WaitingList.IsWaitingListVisible(4), () =>
            $"The waiting list form is not shown after the refusals (evidence {WaitingList.SaveEvidence("temporary_email_form")})");
        _checks.AssertAll();
    }

    [When("^user tries to register each of these emails with referral code \"(.+)\"$")]
    public void WhenRegisterEach(string code, Table table)
    {
        var row = 0;
        foreach (var r in table.Rows)
        {
            var email = ExpandEmail(r["email"], ++row);
            var (answer, message, seconds) = SubmitOnWaitingList(email, code);
            if (answer == Answer.RegistrationOpened)
            {
                (answer, message) = SubmitRegistration(email);
            }

            _emailResults.Add(new EmailResult(email, answer, message, seconds));
            AfterRegistrationAttempt(answer);
        }
    }

    /// <summary>Fills the passwords on the open registration form, submits it and waits for the answer (limits waited out).</summary>
    private (Answer Answer, string Message) SubmitRegistration(string email)
    {
        var registration = PageFactory.Registration();
        var account = new FreshAccount(email, "Rewards*Pass1");
        for (var attempt = 1; attempt <= 12; attempt++)
        {
            RegistrationGate.WaitUntilOpen($"registering {email}");
            registration.EnterCreatePassword(account.Password);
            registration.EnterConfirmPassword(account.Password);
            registration.SetAgeCheckboxState(true);
            registration.TapContinue();
            var (answer, message) = WaitForAnswer(30);
            if (answer is Answer.None or Answer.RegistrationOpened && AccountFlows.WaitForHome(15))
            {
                answer = Answer.Home;
            }

            Console.WriteLine($"Registration '{email}' (attempt {attempt}) -> {answer} '{message}'");
            RegistrationGate.NoteAnswered(answer switch
            {
                Answer.Throttled => "throttled",
                Answer.None => "unknown",
                _ => "answered",
            });
            if (answer == Answer.Home)
            {
                _temporaryAccounts.Add(account);
            }

            if (answer != Answer.Throttled)
            {
                return (answer, message);
            }

            WaitingList.DismissStrayAlert();
            RegistrationGate.WaitAfterThrottled();
        }

        return (Answer.Throttled, "still throttled after 12 attempts");
    }

    private void AfterRegistrationAttempt(Answer answer)
    {
        if (answer == Answer.Home)
        {
            // The defect case: the account exists and the app is logged in; it is deleted after the scenario.
            return;
        }

        WaitingList.DismissStrayAlert();
        if (answer != Answer.Temporary || !WaitingList.IsWaitingListVisible(2))
        {
            _formFilled = false;
        }
    }

    [Then("^every registration should be refused with \"(.+)\" and no account should be created$")]
    public void ThenEveryRegistrationRefused(string text)
    {
        foreach (var e in _emailResults)
        {
            _checks.Check(e.Answer == Answer.Temporary && SourceHas(e.Message, text), () =>
                $"'{e.Email}' was not refused with '{text}': {e.Answer} '{e.Message}'");
            var exists = AccountExists(e.Email);
            _checks.Check(!exists, () => $"An account was created for '{e.Email}' (Profile DB dbo.AppUser)");
        }

        _checks.AssertAll();
    }

    [Then("every email should be accepted on the waiting list")]
    public void ThenEveryEmailAccepted()
    {
        foreach (var e in _emailResults)
        {
            _checks.Check(e.Answer == Answer.Accepted, () => $"'{e.Email}' was not accepted: {e.Answer} '{e.Message}'");
        }

        _checks.AssertAll();
    }

    [Then("every registration should create an account")]
    public void ThenEveryRegistrationCreatesAccount()
    {
        foreach (var e in _emailResults)
        {
            _checks.Check(e.Answer == Answer.Home, () => $"'{e.Email}' did not register: {e.Answer} '{e.Message}'");
            _checks.Check(AccountExists(e.Email), () => $"No account for '{e.Email}' in Profile DB dbo.AppUser");
        }

        _checks.AssertAll();
    }

    [AfterScenario("temporary_email")]
    public void DeleteTemporaryEmailAccounts()
    {
        foreach (var account in _temporaryAccounts)
        {
            Console.WriteLine(AccountFlows.DeleteAccount(account, out var detail)
                ? $"Account with a temporary email deleted: {account.Email}"
                : $"WARNING: account {account.Email} (password {account.Password}) could not be deleted: {detail}");
        }

        _temporaryAccounts.Clear();
    }
}
