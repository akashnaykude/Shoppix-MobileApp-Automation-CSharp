using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>Run-level Settings hooks (not feature-scoped). Order 5000: before Hooks.AfterTestRun closes the driver.</summary>
[Binding]
public sealed class SettingsRunHooks
{
    [AfterTestRun(Order = 5000)]
    public static void DeleteSharedFreshAccountAtRunEnd() => SettingsSteps.DeleteSharedFreshAccountIfRequested();
}

/// <summary>Steps for the Settings feature (password validation + settings options).</summary>
[Binding]
[Scope(Feature = "Settings screen")]
public sealed partial class SettingsSteps
{
    private const string FreshPassword = "Fresh*Pass1";
    private const string DummyOldPassword = "Dummy*Old9";
    private const string FailuresKey = "settings_failures";
    private const string DummyValuesKey = "settings_dummy_values";
    private const string SamePasswordResultKey = "settings_same_password_result";
    private const string MismatchResultKey = "settings_mismatch_result";
    private const string DeferredChecksKey = "settings_deferred_checks";

    private const string IosSamePasswordMessage =
        "Your new password may not be equal to the old password. Please re-enter your new password";

    private const string AndroidSamePasswordMessage = "New password must be different from your current password";

    // Character groups for "field keeps every character typed" checks (characters a phone keyboard can type
    // into a password field).
    private static readonly (string Name, string Text)[] CharacterGroups =
    {
        ("special characters 1", "!\"#$%&'()*+,-./"),
        ("special characters 2", ":;<=>?@[\\]^_`{|}~"),
        ("letters, digits and space", "Ab 1 Cd 2"),
    };

    private readonly ScenarioContext _context;

    public SettingsSteps(ScenarioContext context) => _context = context;

    private ChangePasswordPage ChangePassword => PageFactory.ChangePassword();

    private FreshAccount? Fresh => _context.TryGetValue(out FreshAccount account) ? account : null;

    /// <summary>The account the scenario runs with: its fresh account, else the fixed .env account.</summary>
    private (string Email, string Password) CurrentAccount =>
        Fresh is { } fresh ? (fresh.Email, fresh.Password) : (TestHost.Email, TestHost.Password);

    private List<string> Failures
    {
        get
        {
            if (!_context.TryGetValue(FailuresKey, out List<string> failures))
            {
                failures = new List<string>();
                _context[FailuresKey] = failures;
            }

            return failures;
        }
    }

    /// <summary>
    /// Check results that must not stop the scenario: a failed step skips all later steps, so the
    /// new-password checks record here and the final login step reports them all together.
    /// </summary>
    private List<string> DeferredChecks
    {
        get
        {
            if (!_context.TryGetValue(DeferredChecksKey, out List<string> checks))
            {
                checks = new List<string>();
                _context[DeferredChecksKey] = checks;
            }

            return checks;
        }
    }

    private void Check(bool passed, string failure)
    {
        if (!passed)
        {
            Console.WriteLine("CHECK FAILED: " + failure);
            DeferredChecks.Add(failure);
        }
    }

    private static string Show(string value) => $"'{value}'";

    private static string NormalizeSpaces(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ");

    // The stage backend refuses new registrations for minutes after any registration request (RegistrationGate), so all
    // fresh-account scenarios of a run share one account. It is kept for the next run (FreshAccountPool) unless
    // FRESH_ACCOUNT_DELETE=true, which deletes it once at the end of the run (SettingsRunHooks).
    private static FreshAccount? _sharedFresh;

    // ---------- Hooks ----------

    /// <summary>
    /// Saves the shared account to the pool after every Settings feature and keeps it in memory, so the next Settings
    /// feature of the run reuses the logged-in session without a login.
    /// </summary>
    [AfterFeature(Order = 20000)]
    public static void KeepSharedFreshAccount()
    {
        if (_sharedFresh is { } account)
        {
            FreshAccountPool.Save(account);
            Console.WriteLine($"Fresh account kept: {account.Email}");
        }
    }

    /// <summary>With FRESH_ACCOUNT_DELETE=true: deletes the shared account once, at the end of the run.</summary>
    internal static void DeleteSharedFreshAccountIfRequested()
    {
        if (!FreshAccountPool.DeleteAtEnd || _sharedFresh is not { } account)
        {
            return;
        }

        _sharedFresh = null;
        if (AccountFlows.DeleteAccount(account, out var detail))
        {
            FreshAccountPool.Clear();
            Console.WriteLine($"Fresh account deleted: {account.Email}");
            return;
        }

        Console.WriteLine($"WARNING: Fresh account {account.Email} (password {Show(account.Password)}) could not be deleted: {detail}");
    }

    [AfterScenario(Order = 20000)]
    public void DeleteFreshAccount()
    {
        // The shared account is kept after the feature (deleted at run end with FRESH_ACCOUNT_DELETE); save its current
        // password/email now in case the run stops.
        if (Fresh is not { } account || ReferenceEquals(account, _sharedFresh))
        {
            if (_sharedFresh is { } shared)
            {
                FreshAccountPool.Save(shared);
            }

            return;
        }

        if (AccountFlows.DeleteAccount(account, out var detail))
        {
            Console.WriteLine($"Fresh account deleted: {account.Email}");
            return;
        }

        var message = $"Fresh account {account.Email} (password {Show(account.Password)}) could not be deleted: {detail}";
        Console.WriteLine("WARNING: " + message);
        Assert.Warn(message);
    }

    // ---------- Preconditions ----------

    /// <summary>
    /// Account for a scenario that changes nothing ([any]): whoever is logged in, so scenarios do not switch
    /// accounts (measured: each switch costs 20-45s on BrowserStack). The shared fresh account is used while it
    /// is logged in, otherwise the .env account. Order-independent: scenarios may run in any order.
    /// </summary>
    private (string Email, string Password) UseSessionAccount()
    {
        // The kept fresh account may still be logged in from an earlier run: use it instead of switching accounts.
        if (_sharedFresh is null && FreshAccountPool.Load() is { } pooled && AccountFlows.AdoptSessionIfLoggedInAs(pooled.Email))
        {
            _sharedFresh = pooled;
            Console.WriteLine($"Using the fresh account kept by an earlier run (still logged in): {pooled.Email}");
        }

        if (_sharedFresh is { } shared && AccountFlows.LoggedInEmail == shared.Email)
        {
            _context.Set(shared);
            return (shared.Email, shared.Password);
        }

        Assert.That(string.IsNullOrEmpty(TestHost.Email) || string.IsNullOrEmpty(TestHost.Password), Is.False,
            "Missing SHOPPIX_LOGIN_EMAIL / SHOPPIX_LOGIN_PASSWORD in .env");
        return (TestHost.Email, TestHost.Password);
    }

    [Given("user is logged in and on change password screen")]
    public void GivenAnyUserOnChangePassword()
    {
        var (email, password) = UseSessionAccount();

        // Reuse the open screen instead of going home and back.
        var page = ChangePassword;
        if (AccountFlows.LoggedInEmail == email && page.IsDisplayed(1))
        {
            ResetChangePasswordForm(page);
            return;
        }

        AccountFlows.EnsureLoggedInAs(email, password);
        AccountFlows.OpenChangePassword();
    }

    private static void ResetChangePasswordForm(ChangePasswordPage page)
    {
        page.DismissAlert(0.5);
        page.ClearAll();
        foreach (var field in Enum.GetValues<PasswordField>())
        {
            page.SetVisible(field, false);
        }
    }

    [Given("a fresh account is registered and user is on change password screen")]
    public void GivenFreshUserOnChangePassword()
    {
        if (ReuseOpenFreshScreen(() => ChangePassword.IsDisplayed(1)))
        {
            ResetChangePasswordForm(ChangePassword);
            return;
        }

        RegisterFresh("cp");
        AccountFlows.OpenChangePassword();
    }

    /// <summary>True (and the shared account set as the scenario's account) when it is logged in on the wanted screen.</summary>
    private bool ReuseOpenFreshScreen(Func<bool> screenDisplayed)
    {
        if (_sharedFresh is not { } shared || AccountFlows.LoggedInEmail != shared.Email || !screenDisplayed())
        {
            return false;
        }

        _context.Set(shared);
        Console.WriteLine($"Reusing fresh account on the open screen: {shared.Email}");
        return true;
    }

    [Given("a fresh account is registered and user is logged out")]
    public void GivenFreshUserLoggedOut()
    {
        // Only signs out: logging in first just to sign out again was measured at ~35s.
        RegisterFresh("fp", loginNeeded: false);
        AccountFlows.EnsureLoginScreen();
    }

    /// <summary>
    /// Makes the shared fresh account the scenario's account (registering it on first use) and logs in with it
    /// unless <paramref name="loginNeeded"/> is false. Skips the login when it is already logged in.
    /// </summary>
    private void RegisterFresh(string tag, bool loginNeeded = true)
    {
        Assert.That(string.IsNullOrEmpty(TestHost.GmailAddress), Is.False,
            "Missing GMAIL_ADDRESS in .env: fresh accounts are Gmail aliases so their emails can be read");

        if (_sharedFresh is null)
        {
            UsePooledAccount(loginNeeded);
        }

        if (_sharedFresh is { } shared)
        {
            _context.Set(shared);
            if (AccountFlows.LoggedInEmail == shared.Email && AccountFlows.ReturnToHome())
            {
                Console.WriteLine($"Reusing fresh account (already logged in): {shared.Email}");
                return;
            }

            if (!loginNeeded)
            {
                return;
            }

            if (!AccountFlows.TryLogin(shared.Email, shared.Password, out _))
            {
                // Password unknown after an interrupted scenario: recover it through forgot password.
                var temporary = AccountFlows.ResetPasswordViaEmail(shared.Email);
                Assert.That(temporary, Is.Not.Null, $"No temporary password email for shared account {shared.Email}");
                AccountFlows.LoginAs(shared.Email, temporary!);
                shared.Password = temporary!;
            }

            Console.WriteLine($"Reusing fresh account: {shared.Email}");
            return;
        }

        AccountFlows.RegisterFreshAccount(tag, FreshPassword, account =>
        {
            _context.Set(account);
            _sharedFresh = account;
            FreshAccountPool.Save(account);
        });
    }

    /// <summary>
    /// Takes the account kept by an earlier run (no registration, so no "Too many requests" wait). It is logged in
    /// with its saved password, else a forgot-password temporary password; an unusable one is dropped and a new
    /// account is registered instead.
    /// </summary>
    private static void UsePooledAccount(bool loginNeeded)
    {
        if (FreshAccountPool.Load() is not { } pooled)
        {
            return;
        }

        if (!loginNeeded)
        {
            _sharedFresh = pooled;
            Console.WriteLine($"Using the fresh account kept by an earlier run: {pooled.Email}");
            return;
        }

        if (AccountFlows.AdoptSessionIfLoggedInAs(pooled.Email))
        {
            _sharedFresh = pooled;
            Console.WriteLine($"Using the fresh account kept by an earlier run (still logged in): {pooled.Email}");
            return;
        }

        if (!AccountFlows.TryLogin(pooled.Email, pooled.Password, out var detail))
        {
            if (detail.Contains("temporarily disabled", StringComparison.OrdinalIgnoreCase))
            {
                // Locked for a few minutes after failed logins: the account is fine, keep it for the next run.
                Console.WriteLine($"Kept fresh account {pooled.Email} is temporarily locked ({detail}): registering a new one for this run");
                return;
            }

            var temporary = AccountFlows.ResetPasswordViaEmail(pooled.Email);
            if (temporary is null || !AccountFlows.TryLogin(pooled.Email, temporary, out detail))
            {
                Console.WriteLine($"Kept fresh account {pooled.Email} is not usable ({detail}): registering a new one");
                FreshAccountPool.Clear();
                return;
            }

            pooled.Password = temporary;
        }

        _sharedFresh = pooled;
        FreshAccountPool.Save(pooled);
        Console.WriteLine($"Using the fresh account kept by an earlier run: {pooled.Email}");
    }

    // ---------- Change password: UI ----------

    [Then("change password screen should display expected UI content")]
    public void ThenChangePasswordUi()
    {
        var page = ChangePassword;
        Assert.Multiple(() =>
        {
            Assert.That(page.IsTitleVisible(), Is.True, "Change password title not visible");
            Assert.That(page.IsBackButtonVisible(), Is.True, "Back button not visible");
            Assert.That(page.MissingLabels(), Is.Empty, "Field labels missing");
            Assert.That(page.MissingPlaceholders(), Is.Empty, "Field placeholders missing");
            Assert.That(page.ToggleCount(), Is.EqualTo(3), "Expected a show-password toggle on each of the 3 fields");
            Assert.That(page.IsSubmitButtonVisible(), Is.True, "Change password button not visible");
            if (TestHost.Platform == MobilePlatform.Ios)
            {
                Assert.That(page.IsSubmitEnabled(), Is.False, "iOS Change password button should be disabled while the form is empty");
            }
        });
    }

    [When("user enters dummy values in old, new and confirm password fields")]
    public void WhenEnterDummyValues()
    {
        var values = new Dictionary<PasswordField, string>
        {
            [PasswordField.Old] = DummyOldPassword,
            [PasswordField.New] = "Dummy*New9",
            [PasswordField.Confirm] = "Dummy*Cnf9",
        };
        var page = ChangePassword;
        foreach (var (field, value) in values)
        {
            Assert.That(page.Enter(field, value), Is.True, $"{field} password field did not keep {Show(value)}");
        }

        _context[DummyValuesKey] = values;
    }

    [Then("all change password fields should be masked")]
    public void ThenAllFieldsMasked()
    {
        var page = ChangePassword;
        Assert.Multiple(() =>
        {
            foreach (var field in Enum.GetValues<PasswordField>())
            {
                Assert.That(page.IsMasked(field), Is.True, $"{field} password field is not masked");
            }
        });
    }

    [When("user taps each change password visibility toggle")]
    [When("user taps each change password visibility toggle again")]
    public void WhenTapEachToggle()
    {
        var page = ChangePassword;
        foreach (var field in Enum.GetValues<PasswordField>())
        {
            page.TapToggle(field);
            Thread.Sleep(300);
        }
    }

    [Then("each change password field should show its value")]
    public void ThenEachFieldShowsValue()
    {
        var page = ChangePassword;
        var values = _context.Get<Dictionary<PasswordField, string>>(DummyValuesKey);
        Assert.Multiple(() =>
        {
            foreach (var (field, value) in values)
            {
                Assert.That(page.IsMasked(field), Is.False, $"{field} password field is still masked after its toggle");
                Assert.That(page.GetValue(field), Is.EqualTo(value), $"{field} password field does not show its value");
            }
        });
    }

    // ---------- Change password: existing (old) password has no filtering ----------

    [Then("old password field should keep every character typed")]
    public void ThenOldPasswordKeepsEveryCharacter()
    {
        var page = ChangePassword;
        var results = new List<string>();
        foreach (var (name, text) in CharacterGroups)
        {
            page.Enter(PasswordField.Old, text);
            var actual = page.GetValue(PasswordField.Old);
            if (!BasePage.ValueMatches(actual, text))
            {
                results.Add($"{name}: typed {Show(text)}, field holds {Show(actual)}");
            }
        }

        page.Enter(PasswordField.Old, "");
        Assert.That(results, Is.Empty, "Old password field dropped or changed typed characters");
    }

    // ---------- Change password: empty / partial form ----------

    /// <summary>
    /// A submit with a wrong (dummy) old password must never change the password. If it was accepted anyway:
    /// on the shared fresh account track the new password; on the .env account restore it right away. Fails.
    /// </summary>
    private void RestoreFixedAccountIfChanged(ChangePasswordResult result, string newPassword)
    {
        if (result.Outcome != ChangePasswordOutcome.Success)
        {
            return;
        }

        ChangePassword.DismissAlert(5);
        if (Fresh is { } account)
        {
            account.Password = newPassword;
            Assert.Fail($"The password of {account.Email} was CHANGED with a wrong old password (to {Show(newPassword)}).");
        }

        var restored = false;
        try
        {
            if (AccountFlows.TryLogin(TestHost.Email, newPassword, out _))
            {
                var page = AccountFlows.OpenChangePassword();
                page.FillForm(newPassword, TestHost.Password, TestHost.Password);
                restored = page.SubmitAndWait(30).Outcome == ChangePasswordOutcome.Success;
                page.DismissAlert(5);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Restoring the fixed account password failed: {ex.Message}");
        }

        Assert.Fail($"The fixed account password was CHANGED with a wrong old password (to {Show(newPassword)}). " +
                    (restored
                        ? "It was restored to the .env password."
                        : $"Restore FAILED: the fixed account password is now {Show(newPassword)}; reset it manually."));
    }

    private void AssertNotSubmitted(string context, string newPassword)
    {
        var page = ChangePassword;
        if (TestHost.Platform == MobilePlatform.Ios && !page.IsSubmitEnabled())
        {
            return;
        }

        var result = page.SubmitAndWait(12);
        RestoreFixedAccountIfChanged(result, newPassword);
        page.DismissAlert(1);
        Assert.That(page.IsDisplayed(5), Is.True, $"Change password screen was left {context}");
        Console.WriteLine($"Submit {context}: {result.Outcome} {Show(result.Message)}");
    }

    [Then("change password should not be submitted with empty fields")]
    public void ThenNotSubmittedEmpty()
    {
        ChangePassword.ClearAll();
        AssertNotSubmitted("with empty fields", "");
    }

    [Then("change password should not be submitted with only old password")]
    public void ThenNotSubmittedOnlyOld()
    {
        var page = ChangePassword;
        page.ClearAll();
        page.Enter(PasswordField.Old, DummyOldPassword);
        AssertNotSubmitted("with only the old password", "");
    }

    [Then("change password should not be submitted without confirm password")]
    public void ThenNotSubmittedWithoutConfirm()
    {
        var page = ChangePassword;
        page.ClearAll();
        page.Enter(PasswordField.Old, DummyOldPassword);
        page.Enter(PasswordField.New, "Valid*Pass1");
        AssertNotSubmitted("without the confirm password", "Valid*Pass1");
    }

    // ---------- Change password: wrong old password ----------

    [When("user submits change password with a wrong old password")]
    public void WhenSubmitWrongOldPassword()
    {
        var page = ChangePassword;
        page.ClearAll();
        page.FillForm(DummyOldPassword, "Valid*Pass1", "Valid*Pass1");
        var result = page.SubmitAndWait(25);
        RestoreFixedAccountIfChanged(result, "Valid*Pass1");
        _context.Set(result);
    }

    [Then("incorrect old password error should be displayed")]
    public void ThenIncorrectOldPasswordError()
    {
        var result = _context.Get<ChangePasswordResult>();
        ChangePassword.DismissAlert();
        Assert.That(result.Outcome, Is.EqualTo(ChangePasswordOutcome.WrongOldPassword),
            $"Expected the incorrect password error, got {result.Outcome}: {Show(result.Message)}");
    }

    [Then("user should still be able to log in with the current password")]
    public void ThenCanStillLogIn()
    {
        var (email, password) = CurrentAccount;
        AccountFlows.EnsureLoginScreen();
        AccountFlows.LoginAs(email, password);
        AssertDeferredChecks();
    }

    internal void AssertDeferredChecks() =>
        Assert.That(DeferredChecks, Is.Empty, "Checks failed:" + Environment.NewLine + string.Join(Environment.NewLine, DeferredChecks));

    // ---------- Change password: new password rules ----------

    private string Expand(string template)
    {
        var (email, password) = CurrentAccount;
        return template
            .Replace("{email_local_part}", email.Split('@')[0])
            .Replace("{email}", email)
            .Replace("{current_password}", password);
    }

    private ChangePasswordPage EnsureOnChangePassword()
    {
        // No ClearAll: FillForm clears each field before typing (measured: a separate clear pass cost ~3.5s per submit).
        var page = ChangePassword;
        if (page.IsDisplayed(2))
        {
            return page;
        }

        return AccountFlows.OpenChangePassword();
    }

    /// <summary>
    /// A password change that should have been rejected went through: track the new password and get
    /// back onto the change password screen (the app signs the user out after a change). If the accepted
    /// password cannot be used to log in, that is recorded too and the account is recovered through a
    /// forgot-password temporary password so the remaining checks still run.
    /// </summary>
    private void RecoverFromUnexpectedChange(string newPassword)
    {
        var account = Fresh!;
        account.Password = newPassword;
        ChangePassword.DismissAlert(5);
        if (!AccountFlows.TryLogin(account.Email, newPassword, out var detail))
        {
            Failures.Add($"{Show(newPassword)} was accepted as the new password but cannot be used to log in: {detail}");
            var temporary = AccountFlows.ResetPasswordViaEmail(account.Email);
            Assert.That(temporary, Is.Not.Null.And.Not.Empty,
                $"Could not recover {account.Email} after an unusable password change: no temporary password email");
            account.Password = temporary!;
            AccountFlows.LoginAs(account.Email, temporary!);
        }

        AccountFlows.OpenChangePassword();
    }

    /// <summary>Fills old = current password and the new/confirm passwords, then submits.</summary>
    private ChangePasswordResult SubmitNewPassword(string newPassword, string confirmPassword, out string typedNew)
    {
        var page = EnsureOnChangePassword();
        var notKept = page.FillForm(CurrentAccount.Password, newPassword, confirmPassword);
        typedNew = notKept.Contains(PasswordField.New) ? page.GetValue(PasswordField.New) : newPassword;
        if (!BasePage.ValueMatches(typedNew, newPassword))
        {
            return new ChangePasswordResult(ChangePasswordOutcome.None, "not submitted: new password field changed the typed value");
        }

        return page.SubmitAndWait(25);
    }

    [When("user tries to change to each invalid new password")]
    public void WhenTryEachInvalidPassword(DataTable table)
    {
        foreach (var row in table.Rows)
        {
            var name = row["case"];
            var password = Expand(row["password"]);
            var result = SubmitNewPassword(password, password, out var typed);

            switch (result.Outcome)
            {
                case ChangePasswordOutcome.RuleRejected:
                    ChangePassword.DismissAlert(result);
                    break;
                case ChangePasswordOutcome.Success:
                    Failures.Add($"{name}: {Show(password)} was ACCEPTED as a new password");
                    RecoverFromUnexpectedChange(password);
                    break;
                default:
                    Failures.Add(!BasePage.ValueMatches(typed, password)
                        ? $"{name}: new password field turned {Show(password)} into {Show(typed)}"
                        : $"{name}: expected the password rule message, got {result.Outcome} {Show(result.Message)}");
                    ChangePassword.DismissAlert(1);
                    break;
            }

            Console.WriteLine($"Invalid new password [{name}] {Show(password)} -> {result.Outcome} {Show(result.Message)}");
        }
    }

    [Then("each invalid new password should be rejected with the password rule message")]
    public void ThenEachInvalidRejected() =>
        Check(Failures.Count == 0, "Invalid new passwords were not rejected with the password rule message: " + string.Join("; ", Failures));

    [When("user tries to change to the current password as new password")]
    public void WhenTrySamePassword()
    {
        var current = CurrentAccount.Password;
        var result = SubmitNewPassword(current, current, out _);
        var expected = TestHost.Platform == MobilePlatform.Ios ? IosSamePasswordMessage : AndroidSamePasswordMessage;
        var source = ChangePassword.PageSourceText();
        _context[SamePasswordResultKey] = (result, NormalizeSpaces(source).Contains(expected));
        Console.WriteLine($"Same as current password {Show(current)} -> {result.Outcome} {Show(result.Message)}");
        if (result.Outcome != ChangePasswordOutcome.SamePassword)
        {
            var path = Path.Combine(Hooks.FindProjectRoot(), "artifacts", "screenshots", $"same_password_{TestHost.Platform}.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, source);
            Console.WriteLine($"Same-password message not detected; page source saved to {path}");
        }

        ChangePassword.DismissAlert(result);
        if (result.Outcome == ChangePasswordOutcome.Success)
        {
            RecoverFromUnexpectedChange(current);
        }
    }

    [Then("same as current password message should be displayed")]
    public void ThenSamePasswordMessage()
    {
        var (result, shown) = _context.Get<(ChangePasswordResult, bool)>(SamePasswordResultKey);
        var expected = TestHost.Platform == MobilePlatform.Ios ? IosSamePasswordMessage : AndroidSamePasswordMessage;
        Check(result.Outcome == ChangePasswordOutcome.SamePassword,
            $"Expected the same-password message, got {result.Outcome}: {Show(result.Message)}");
        Check(shown || NormalizeSpaces(result.Message).Contains(expected),
            $"Same-password message {Show(expected)} not shown; got {Show(result.Message)}");
    }

    [When("user enters a non matching confirm password on change password")]
    public void WhenNonMatchingConfirm()
    {
        var result = SubmitNewPassword("Valid*Pass2", "Valid*Pass3", out _);
        _context[MismatchResultKey] = result;
        Console.WriteLine($"Non matching confirm password -> {result.Outcome} {Show(result.Message)}");
        ChangePassword.DismissAlert(result);
        if (result.Outcome == ChangePasswordOutcome.Success)
        {
            RecoverFromUnexpectedChange("Valid*Pass2");
        }
    }

    [Then("password mismatch validation message should be displayed")]
    public void ThenMismatchMessage()
    {
        var result = _context.Get<ChangePasswordResult>(MismatchResultKey);
        Check(result.Outcome == ChangePasswordOutcome.Mismatch,
            $"Expected the password mismatch message, got {result.Outcome}: {Show(result.Message)}");
    }

    // ---------- Change password: special characters end to end ----------

    [When("user changes password and logs in again with each special character password")]
    public void WhenChangeToEachSpecialPassword(DataTable table)
    {
        var account = Fresh!;
        foreach (var row in table.Rows)
        {
            var password = row["password"].Replace("{space}", " ");
            var previous = account.Password;
            if (!ChangePasswordTo(password, out var problem))
            {
                Failures.Add($"{Show(password)}: {problem}");
                continue;
            }

            if (AccountFlows.TryLogin(account.Email, previous, out _))
            {
                Failures.Add($"{Show(password)}: the previous password {Show(previous)} still logs in");
            }

            if (!AccountFlows.TryLogin(account.Email, password, out var detail))
            {
                Failures.Add($"{Show(password)}: login with the new password failed ({detail})");
                break;
            }

            Console.WriteLine($"Password changed to {Show(password)} and used to log in");
            if (row != table.Rows.Last())
            {
                AccountFlows.OpenChangePassword();
            }
        }
    }

    /// <summary>
    /// Changes the fresh account's password from its current one; on success confirms the alert and
    /// checks the forced sign-out. Returns false with a reason when the change was not accepted.
    /// </summary>
    private bool ChangePasswordTo(string password, out string problem)
    {
        var account = Fresh!;
        var page = EnsureOnChangePassword();
        var kept = page.FillForm(account.Password, password, password)
            .Select(f => $"{f} field holds {Show(page.GetValue(f))} instead of {Show(f == PasswordField.Old ? account.Password : password)}")
            .ToList();
        if (kept.Count > 0)
        {
            problem = "not submitted: " + string.Join("; ", kept);
            return false;
        }

        var result = page.SubmitAndWait(30);
        if (result.Outcome != ChangePasswordOutcome.Success)
        {
            page.DismissAlert(1);
            problem = $"change was not accepted: {result.Outcome} {Show(result.Message)}";
            return false;
        }

        account.Password = password;
        page.DismissAlert(5);
        if (!PageFactory.Login().IsLoginScreenVisible(20) && !PageFactory.Welcome().IsWelcomeVisible(2))
        {
            problem = "user was not signed out after the password change";
            return false;
        }

        problem = "";
        return true;
    }

    [Then("every special character password should be accepted and work for login")]
    public void ThenEverySpecialPasswordWorked() =>
        Assert.That(Failures, Is.Empty, "Special character passwords did not work end to end");

    // ---------- Change password: after forgot password ----------

    private const string ResetRequestedAtKey = "settings_reset_requested_at";
    private const string PasswordBeforeResetKey = "settings_password_before_reset";
    private const string TemporaryPasswordKey = "settings_temporary_password";

    [When("user requests a password reset email")]
    public void WhenRequestPasswordReset()
    {
        var account = Fresh!;
        var requestedAt = AccountFlows.RequestPasswordReset(account.Email);
        Assert.That(requestedAt, Is.Not.Null, $"The password reset for {account.Email} could not be requested");
        _context[ResetRequestedAtKey] = requestedAt!.Value;
        _context[PasswordBeforeResetKey] = account.Password;
    }

    /// <summary>Runs while the reset email is on its way, so it costs no extra time.</summary>
    [Then("the current password should still log in after the reset request")]
    public void ThenPasswordBeforeResetStillLogsIn()
    {
        var account = Fresh!;
        var before = _context.Get<string>(PasswordBeforeResetKey);
        Check(AccountFlows.TryLogin(account.Email, before, out var detail),
            $"After the reset request the current password {Show(before)} no longer logs in: {detail}");
    }

    [When("user logs in with the emailed temporary password")]
    public void WhenLoginWithTemporaryPassword()
    {
        var account = Fresh!;
        var temporary = AccountFlows.FetchTemporaryPassword(account.Email, _context.Get<DateTime>(ResetRequestedAtKey));
        Assert.That(temporary, Is.Not.Null.And.Not.Empty,
            $"Temporary password email for {account.Email} was not received or could not be parsed");
        account.Password = temporary!;
        _context[TemporaryPasswordKey] = temporary!;
        Console.WriteLine($"Temporary password received: {Show(temporary!)}");
        AccountFlows.LoginAs(account.Email, temporary!);
    }

    [When(@"user changes password from the temporary password to ""(.*)""")]
    public void WhenChangeFromTemporaryPassword(string password) =>
        Assert.That(ChangePasswordTo(password, out var problem), Is.True, $"Password change from the temporary password failed: {problem}");

    /// <summary>
    /// The rejected logins run before the successful one, so the account's failed-login count is reset right away (the
    /// stage backend locks an account for 5 minutes after about three failed logins).
    /// </summary>
    [Then(@"user should be signed out and only ""(.*)"" should log in")]
    public void ThenSignedOutAndOnlyNewPasswordLogsIn(string password)
    {
        var account = Fresh!;
        Check(PageFactory.Login().IsLoginScreenVisible(5) || PageFactory.Welcome().IsWelcomeVisible(2),
            "User was not signed out after changing the password");

        foreach (var (name, old) in new[]
                 {
                     ("temporary password", _context.Get<string>(TemporaryPasswordKey)),
                     ("password from before the reset", _context.Get<string>(PasswordBeforeResetKey)),
                 })
        {
            Check(!AccountFlows.TryLogin(account.Email, old, out var detail, reactivate: false),
                $"The {name} {Show(old)} still logs in after the password was changed to {Show(password)}");
            Check(detail.Contains("incorrect email or password", StringComparison.OrdinalIgnoreCase),
                $"The {name} {Show(old)}: expected the invalid credentials alert, got {Show(detail)}");
        }

        AccountFlows.LoginAs(account.Email, password);
        AssertDeferredChecks();
    }
}
