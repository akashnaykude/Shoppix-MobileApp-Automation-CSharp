using Reqnroll;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps;

/// <summary>Login password steps (the login password is never validated or filtered on the device).</summary>
public sealed partial class SettingsSteps
{
    private const string WrongLoginResultsKey = "settings_wrong_login_results";

    // A wrong password, one with spaces (also leading/trailing) and one breaking every new-password rule: all must
    // reach the server and get its invalid-credentials answer, not a format validation.
    private static readonly string[] WrongLoginPasswords = { "Wrong*Pass9", " Wr ong*Pass9~ ", "a b~" };

    [Given("user is on login screen")]
    public void GivenOnLoginScreen() => AccountFlows.EnsureLoginScreen();

    [Then("login password field should keep every character typed")]
    public void ThenLoginPasswordKeepsEveryCharacter()
    {
        var login = PageFactory.Login();
        foreach (var (name, text) in CharacterGroups.Append(("leading and trailing spaces", " Ab1* x ")))
        {
            Check(login.TypePasswordVerified(text), $"Login password field, {name}: typed {Show(text)}, field holds {Show(BasePage.LastTypedValue)}");
        }

        login.ResetForm();
        AssertDeferredChecks();
    }

    [When("user logs in with a wrong password containing special characters and spaces")]
    public void WhenWrongLoginPasswords()
    {
        var results = new List<(string Password, bool LoggedIn, string Detail)>();
        foreach (var password in WrongLoginPasswords)
        {
            // A new unregistered address per attempt: the backend disables an account for 5 minutes after about three
            // failed logins ("too many failed login attempts"), which would lock the accounts later scenarios use.
            var email = AccountFlows.FreshEmail("nx");
            var ok = AccountFlows.TryLogin(email, password, out var detail, reactivate: false);
            Console.WriteLine($"Login {email} with wrong password {Show(password)} -> ok={ok} {detail}");
            results.Add((password, ok, detail));
        }

        _context[WrongLoginResultsKey] = results;
    }

    [Then("invalid credentials message should be displayed")]
    public void ThenInvalidCredentialsShown()
    {
        foreach (var (password, loggedIn, detail) in _context.Get<List<(string, bool, string)>>(WrongLoginResultsKey))
        {
            Check(!loggedIn, $"Wrong password {Show(password)} logged in");
            Check(detail.Contains("incorrect email or password", StringComparison.OrdinalIgnoreCase),
                $"Wrong password {Show(password)}: expected the server's invalid credentials alert, got {Show(detail)}");
        }

        AssertDeferredChecks();
    }
}
