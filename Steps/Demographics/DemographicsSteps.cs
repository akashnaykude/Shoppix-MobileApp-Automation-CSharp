using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Pages.Demographics;
using Shoppix.MobileApp.Automation.Support;
using static Shoppix.MobileApp.Automation.Support.StepHelpers;

namespace Shoppix.MobileApp.Automation.Steps.Demographics;

/// <summary>
/// My Profile (Demographics) steps, one partial file per section. This file: accounts, navigation, relaunch, sign out,
/// background and the restore of every answer a scenario changed. Scenarios use the My Profile account of the run target
/// (<see cref="ProfileAccount"/>), never the .env account, so Android and iOS can run at the same time. Checks are recorded
/// (<see cref="SoftChecks"/>) and the last step of a scenario reports them.
/// </summary>
[Binding]
[Scope(Tag = "my_profile")]
public sealed partial class DemographicsSteps
{
    private const string Sections = "Your details|Household|Employment|Pets|Shopping details";

    private const string FreshPassword = "Fresh*Pass1";

    private readonly SoftChecks _checks;

    private (string Email, string Password) _account;

    // Account registered by the scenario (deleted after it).
    private FreshAccount? _newAccount;

    // Answers a scenario saved that differ from the account's answers: put back after the scenario, in this order.
    private readonly List<(string Section, Action Restore)> _restores = new();

    // What the last persistence check follows; after a new login it is the scenario's last check.
    private string _persistenceContext = "After saving";
    private bool _afterNewLogin;

    public DemographicsSteps(SoftChecks checks) => _checks = checks;

    private static MyProfilePage Profile => PageFactory.MyProfile();

    private static HomePage Home => PageFactory.Home();

    private static MenuPage Menu => PageFactory.Menu();

    private static bool IsAndroid => TestHost.Platform == MobilePlatform.Android;

    /// <summary>The page of a section.</summary>
    private static DemographicsPage Section(string section) => section switch
    {
        "Your details" => PageFactory.YourDetails(),
        "Household" => PageFactory.Household(),
        "Employment" => PageFactory.Employment(),
        "Pets" => PageFactory.Pets(),
        "Shopping details" => PageFactory.ShoppingDetails(),
        _ => throw new ArgumentException($"Unknown My Profile section '{section}'"),
    };

    /// <summary>Stops the scenario when <paramref name="passed"/> is false; the message (with evidence) is only built then.</summary>
    private static void Require(bool passed, Func<string> failure)
    {
        if (!passed)
        {
            Assert.Fail(failure());
        }
    }

    /// <summary>Registers how to put a section back once (the first change of a section counts).</summary>
    private void NeedsRestore(string section, Action restore)
    {
        if (_restores.All(r => r.Section != section))
        {
            _restores.Add((section, restore));
        }
    }

    /// <summary>The app was seen showing the section's original answers again: nothing has to be put back.</summary>
    private void NoRestoreNeeded(string section)
    {
        if (_restores.RemoveAll(r => r.Section == section) > 0)
        {
            Console.WriteLine($"{section}: the saved answers are the original ones again, nothing to put back");
        }
    }

    /// <summary>
    /// After the last persistence check (new login) with the section still open: its original answers are put back from
    /// the open screen (no leaving and opening again for the restore after the scenario). <paramref name="apply"/> saves
    /// them and returns false when it could not (the restore after the scenario then does it).
    /// </summary>
    private void RestoreInPlaceAfterLastCheck(string section, Func<bool> apply)
    {
        if (!_afterNewLogin || _restores.All(r => r.Section != section))
        {
            return;
        }

        if (apply())
        {
            NoRestoreNeeded(section);
        }
    }

    // ---------- Accounts and navigation ----------

    private void UseProfileAccount()
    {
        _account = ProfileAccount.Load();
        _newAccount = null;
    }

    /// <summary>Opens My Profile from wherever the app is (logging in with the scenario's account when needed).</summary>
    private void OpenMyProfile()
    {
        LeaveSections();
        if (string.Equals(AccountFlows.LoggedInEmail, _account.Email, StringComparison.OrdinalIgnoreCase) && Profile.IsDisplayed(1))
        {
            return;
        }

        AccountFlows.EnsureLoggedInAs(_account.Email, _account.Password);
        Require(AccountFlows.ReturnToHome(), () => "Home screen could not be reached to open the menu");
        Home.OpenMenuFromHome();
        Require(Menu.IsDisplayed(12), () => $"Menu was not displayed (evidence {Menu.SaveEvidence("menu")})");
        Menu.Open("My Profile");
        Require(Profile.IsDisplayed(15), () => $"My Profile was not displayed (evidence {Profile.SaveEvidence("my_profile")})");
    }

    /// <summary>Opens a section from My Profile and waits for its screen.</summary>
    private void OpenSection(string section)
    {
        OpenMyProfile();
        PageFactory.YourDetails().ForgetKeyboardState();
        Profile.Open(section);
        WaitForSection(section);
    }

    private void WaitForSection(string section)
    {
        var page = Section(section);
        YourDetailsPage.ForgetFocusedField();
        if (section == "Your details")
        {
            // A form opened from My Profile shows the saved answers.
            _unsavedDetails.Clear();
        }

        Require(page.IsDisplayed(12), () => $"{section} did not open from My Profile (evidence {page.SaveEvidence("section_open")})");
        Require(page.WaitUntilLoaded(25), () => $"{section} kept showing its loading placeholders (evidence {page.SaveEvidence("section_loading")})");
    }

    /// <summary>
    /// Leaves any open section screen for My Profile without saving: a completed dialog is closed with Continue, the
    /// leave question is answered with Leave.
    /// </summary>
    private static void LeaveSections()
    {
        var reader = PageFactory.YourDetails();
        for (var i = 0; i < 4; i++)
        {
            var (section, leaveQuestion, completed) = reader.SurveyState();
            if (completed is not null)
            {
                // The button that is shown: "Continue" from My Profile, "Done" from the update reminder; none when the
                // dialog is already closing (Galaxy S23 animations, run fx1_B_myprofile: Continue not found in 8 s).
                var dialog = Section(completed);
                var button = dialog.CompletedDialogButton();
                if (button.Length > 0)
                {
                    try
                    {
                        dialog.TapDialog(button);
                    }
                    catch (OpenQA.Selenium.WebDriverTimeoutException)
                    {
                        Console.WriteLine($"The \"{completed} completed\" dialog closed before its {button} was tapped");
                    }
                }
                else
                {
                    Thread.Sleep(800);
                }

                continue;
            }

            if (leaveQuestion)
            {
                reader.TapDialog("Leave");
                continue;
            }

            if (section is null)
            {
                return;
            }

            var page = Section(section);
            page.TapTopBack();
            if (page.AsksToLeave(3))
            {
                page.TapDialog("Leave");
            }
        }
    }

    /// <summary>Back on My Profile; when not, records it with evidence and opens My Profile so the next check can run.</summary>
    private void CheckOnMyProfile(string context, double timeout = 8)
    {
        if (Profile.IsDisplayed(timeout))
        {
            return;
        }

        _checks.Fail($"{context}: My Profile was not displayed (evidence {Profile.SaveEvidence("not_my_profile")})");
        OpenMyProfile();
    }

    /// <summary>Opens My Profile with an account of the caller (Sanity); nothing is put back or deleted by this class.</summary>
    internal void OpenMyProfileAs(string email, string password)
    {
        _account = (email, password);
        _newAccount = null;
        OpenMyProfile();
    }

    [Given("^user is logged in with the profile account and on My Profile$")]
    public void GivenOnMyProfile()
    {
        UseProfileAccount();
        OpenMyProfile();
    }

    [Given($"^user is logged in with the profile account and on ({Sections})$")]
    public void GivenOnSection(string section)
    {
        UseProfileAccount();
        OpenSection(section);
        OnSectionOpened(section);
    }

    /// <summary>Reads what a scenario compares against later (the saved answers of the section).</summary>
    private void OnSectionOpened(string section)
    {
        if (section == "Your details")
        {
            RememberSavedDetails();
        }
        else if (section == "Household")
        {
            RememberHousehold();
        }
        else if (section == "Employment")
        {
            RememberEmployment();
        }
        else if (section == "Pets")
        {
            RememberPets();
        }
        else if (section == "Shopping details")
        {
            RememberShopping();
        }
    }

    [When($"^user opens \"({Sections})\" from My Profile$")]
    public void WhenOpenFromMyProfile(string section)
    {
        Profile.Open(section);
        WaitForSection(section);
    }

    [When($"^app is relaunched and user opens ({Sections})$")]
    public void WhenRelaunchAndOpen(string section)
    {
        _persistenceContext = "After relaunching the app";
        SoftRelaunchApp();
        Require(AccountFlows.ReturnToHomeAfterRelaunch(), () => "Home was not displayed after relaunching the app (logged out?)");
        OpenSection(section);
    }

    [When($"^user signs out, logs in again and opens ({Sections})$")]
    public void WhenSignOutLoginAndOpen(string section)
    {
        LeaveSections();
        Require(AccountFlows.ReturnToHome(), () => "Home screen could not be reached to sign out");
        Home.LogoutFromMenu();
        Require(AccountFlows.WaitForLoggedOutScreen(20), () => "Sign Out did not log out");
        AccountFlows.NoteLoggedOut();
        AccountFlows.LoginAs(_account.Email, _account.Password);
        _persistenceContext = "After signing out and logging in again";
        _afterNewLogin = true;
        OpenSection(section);
    }

    /// <summary>Reports the checks when this was the last persistence check of the scenario (after a new login).</summary>
    private void AssertIfLastPersistenceCheck()
    {
        if (_afterNewLogin)
        {
            _checks.AssertAll();
        }
    }

    [When("^app is sent to background$")]
    public void WhenAppBackground() => SendAppToBackground();

    [When("^app is brought to foreground$")]
    public void WhenAppForeground()
    {
        ResumeAppFromRecents();
        PageFactory.YourDetails().ForgetKeyboardState();
    }

    // ---------- Completed dialog and leave question ----------

    [Then($"^\"({Sections}) completed\" should be shown and Continue should return to My Profile$")]
    public void ThenCompletedAndContinue(string section)
    {
        CheckCompletedDialog(section);
        var page = Section(section);
        if (page.IsCompletedDialogShown(0))
        {
            page.TapDialog("Continue");
        }

        CheckOnMyProfile($"Continue on '{section} completed'", 12);
    }

    /// <summary>Checks the "&lt;Section&gt; completed" dialog and its thanks line (true when it is shown).</summary>
    private bool CheckCompletedDialog(string section)
    {
        var page = Section(section);
        if (!page.IsCompletedDialogShown(DemographicsPage.SaveTimeout))
        {
            _checks.Fail($"'{section} completed' was not shown after Done (evidence {page.SaveEvidence("completed_dialog")})");
            return false;
        }

        var thanks = page.CompletedDialogText();
        _checks.Check(DemographicsPage.Same(thanks, DemographicsPage.ThanksText), () =>
            $"'{section} completed' says '{thanks}' instead of '{DemographicsPage.ThanksText}'");
        _checks.Check(page.ShowsText("Continue"), $"'{section} completed' has no Continue button");
        return true;
    }

    /// <summary>Taps Done and closes the completed dialog; false (with evidence) when the section was not saved.</summary>
    private static bool SaveSection(DemographicsPage page, string section, out string failure)
    {
        failure = "";
        page.Tap("Done");
        if (!page.IsCompletedDialogShown(DemographicsPage.SaveTimeout))
        {
            failure = $"{section} was not saved: no '{section} completed' after Done (evidence {page.SaveEvidence("save_failed")})";
            return false;
        }

        page.TapDialog("Continue");
        return true;
    }

    /// <summary>Checks the leave question of a section with its texts; answers it with Continue (stays on the section).</summary>
    private void CheckLeaveQuestion(DemographicsPage page, string how)
    {
        if (!page.IsLeaveDialogShown(4))
        {
            _checks.Fail($"{how} with unsaved changes did not ask '{DemographicsPage.LeaveTitle}' (evidence {page.SaveEvidence("leave_question")})");
            return;
        }

        _checks.Check(page.LeaveDialogHasItsTexts(), () =>
            $"{how}: the leave question does not show '{DemographicsPage.LeaveText}' with Leave and Continue (evidence {page.SaveEvidence("leave_texts")})");
        page.TapDialog("Continue");
    }

    // ---------- Cleanup ----------

    /// <summary>
    /// Reports checks recorded after the last report of a passing scenario (e.g. when it ends on a shared step that does
    /// not report), once its answers were put back.
    /// </summary>
    [AfterScenario(Order = 9500)]
    public void ReportRemainingChecks(ScenarioContext scenario)
    {
        if (scenario.TestError is null)
        {
            _checks.AssertAll();
        }
    }

    /// <summary>Puts back every answer the scenario changed (also after a failure) and deletes a registered account.</summary>
    [AfterScenario(Order = 9000)]
    public void RestoreAnswers(ScenarioContext scenario)
    {
        if (_newAccount is { } account)
        {
            _newAccount = null;
            DeleteNewAccount(account);
            return;
        }

        if (_restores.Count == 0)
        {
            // A failed check can leave a section open with unsaved changes; the next scenario (any feature) then cannot
            // reach login (run rt_ios: Shopping details left open, 7 Rewards scenarios failed).
            if (scenario.TestError is not null || _checks.HasFailures)
            {
                try
                {
                    LeaveSections();
                }
                catch (Exception)
                {
                    // the next scenario opens its screen from wherever the app is
                }
            }

            return;
        }

        foreach (var (section, restore) in _restores)
        {
            try
            {
                // Your details reuses its open form (RestoreDetails leaves it itself when it cannot).
                if (section != "Your details")
                {
                    LeaveSections();
                }

                restore();
                Console.WriteLine($"{section}: the answers the scenario changed were put back");
            }
            catch (Exception ex)
            {
                var message = $"{section}: the answers of {_account.Email} could not be put back ({ex.Message.Split('\n')[0]})";
                Console.WriteLine("WARNING: " + message);
                Assert.Warn(message);
            }
        }

        _restores.Clear();
        try
        {
            LeaveSections();
        }
        catch (Exception)
        {
            // the next scenario opens its screen from wherever the app is
        }
    }

    private static void DeleteNewAccount(FreshAccount account)
    {
        try
        {
            LeaveSections();
        }
        catch (Exception)
        {
            // the delete flow starts from home itself
        }

        if (AccountFlows.DeleteAccount(account, out var detail))
        {
            Console.WriteLine($"New account deleted: {account.Email}");
            return;
        }

        var message = $"New account {account.Email} (password {account.Password}) could not be deleted: {detail}";
        Console.WriteLine("WARNING: " + message);
        Assert.Warn(message);
    }

    // ---------- New account ----------

    /// <summary>Registers a new account (skipped while the waiting list is on) and opens My Profile with it.</summary>
    private void RegisterNewAccountAndOpenMyProfile()
    {
        Assert.That(string.IsNullOrEmpty(TestHost.GmailAddress), Is.False,
            "Missing GMAIL_ADDRESS in .env: new accounts are Gmail aliases");
        LeaveSections();
        AccountFlows.RegisterFreshAccount("mp", FreshPassword, account => _newAccount = account);
        _account = (_newAccount!.Email, _newAccount.Password);
        OpenMyProfile();
    }

    [Given("^user is logged in with a new account and on My Profile$")]
    public void GivenNewAccountOnMyProfile() => RegisterNewAccountAndOpenMyProfile();

    [Given($"^user is logged in with a new account and on ({Sections})$")]
    public void GivenNewAccountOnSection(string section)
    {
        RegisterNewAccountAndOpenMyProfile();
        OpenSection(section);
    }
}
