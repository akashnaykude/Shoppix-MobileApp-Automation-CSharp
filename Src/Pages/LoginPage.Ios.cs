using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS locators for the Login screen, authored from
/// artifacts/ios-pagesource/02_login.xml.
/// </summary>
public sealed class LoginPageIos : LoginPage
{
    public LoginPageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override By AppLogo => IosText("shoppix_logo_auth");

    protected override By WelcomeTitle => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(@name='Welcome back!' or @label='Welcome back!') or (@name='Welcome Back!' or @label='Welcome Back!')]");

    protected override By Subtitle => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'Submit receipts') or contains(@label,'Submit receipts')) and (contains(@name,'earn rewards') or contains(@label,'earn rewards'))]");

    protected override By EmailInput => AppiumBy.XPath("//XCUIElementTypeTextField");

    protected override By PasswordInput => AppiumBy.XPath("//XCUIElementTypeSecureTextField");

    protected override By PasswordToggle => AppiumBy.XPath("//XCUIElementTypeButton[(@name='eye' or @label='eye') or (@name='eye.slash' or @label='eye.slash') or @label='Show' or @label='Hide' or (@name='Show' or @label='Show') or (@name='Hide' or @label='Hide') or @label='Show password' or @label='Hide password']");

    protected override By LoginText => AppiumBy.XPath("//XCUIElementTypeButton[(@name='Login' or @label='Login')]");

    protected override By LoginContainer => AppiumBy.XPath("//XCUIElementTypeButton[(@name='Login' or @label='Login')]");

    protected override By WelcomeLoginCta => new ByIosNSPredicate("label == 'Login as existing user'");

    protected override By AlertTitle => AppiumBy.XPath("//XCUIElementTypeStaticText[(@name='Sorry' or @label='Sorry')]");

    protected override By AlertOk => AppiumBy.XPath("//XCUIElementTypeButton[(@name='OK' or @label='OK')]");

    protected override By EmailPlaceholder => AppiumBy.XPath("//XCUIElementTypeTextField[@value='Enter your email']");

    protected override By PasswordPlaceholder => AppiumBy.XPath("//XCUIElementTypeSecureTextField[@value='Enter your password']");

    protected override By EmailLabel => AppiumBy.XPath("//XCUIElementTypeStaticText[(@name='Email' or @label='Email')]");

    protected override By PasswordLabel => AppiumBy.XPath("//XCUIElementTypeStaticText[(@name='Password' or @label='Password')]");

    protected override By ForgotPassword => IosText("Forgot Password?");

    protected override By ForgotPasswordHeading => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'Forgot your password') or contains(@label,'Forgot your password'))]");

    protected override By ForgotPasswordDescription => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'reset your password') or contains(@label,'reset your password'))]");

    protected override By BackButton => AppiumBy.XPath("//XCUIElementTypeButton[(@name='chevron.left' or @label='chevron.left') or @label='Back' or (@name='Back' or @label='Back')]");

    protected override By SocialLoginText => IosText("or login with:");

    protected override By FacebookLogin => IosText("Continue with Facebook");

    // 13.0.0: "Don't have an account?, Sign up"; 13.1.0: "Don't have an account? Sign up".
    protected override By SignUpLink => new ByIosNSPredicate("label BEGINSWITH \"Don't have an account\" OR name BEGINSWITH \"Don't have an account\"");

    protected override By SignUpCta => SignUpLink;

    protected override By EmailRequiredError => AppiumBy.XPath("//XCUIElementTypeStaticText[(contains(@name,'enter an email') or contains(@label,'enter an email'))]");

    protected override By PasswordRequiredError => AppiumBy.XPath("//XCUIElementTypeStaticText[(contains(@name,'enter a password') or contains(@label,'enter a password'))]");

    protected override By InvalidEmailError => AppiumBy.XPath(
        "//XCUIElementTypeStaticText[(contains(@name,'valid email') or contains(@label,'valid email')) or (contains(@name,'Invalid') or contains(@label,'Invalid'))]");

    protected override By OopsOk => AppiumBy.XPath("//XCUIElementTypeButton[(@name='OK' or @label='OK')]");

    // iOS secure-field behaviour: a masked password is an XCUIElementTypeSecureTextField;
    // tapping "Show" turns it into a plain XCUIElementTypeTextField with the visible value.
    public override bool IsPasswordMasked() => Present(PasswordInput);

    public override bool IsPasswordVisibleNow() => !Present(PasswordInput);

    public override bool IsPasswordVisibleAs(string expectedPassword)
    {
        if (Present(PasswordInput))
        {
            return false;
        }

        return FindAll(AppiumBy.XPath("//XCUIElementTypeTextField"))
            .Any(e => (Attr(e, "value") ?? "").Trim() == expectedPassword);
    }

    public override bool IsPasswordHiddenFrom(string plainPassword)
    {
        if (Present(PasswordInput))
        {
            return true;
        }

        return !FindAll(AppiumBy.XPath("//XCUIElementTypeTextField"))
            .Any(e => (Attr(e, "value") ?? "").Trim() == plainPassword);
    }

    public override (string Title, string Message) GetInvalidAlert(IReadOnlyList<string> allowedMessages, double timeout = 15)
    {
        Find(AlertTitle, timeout);
        var src = PageSource();
        foreach (var message in allowedMessages)
        {
            // iOS drops the trailing full-stop that the Android copy includes.
            if (src.Contains(message) || src.Contains(message.TrimEnd('.', ' ')))
            {
                return ("Sorry", message);
            }
        }

        return ("Sorry", "");
    }

    public override bool IsSocialLoginTextVisible(double timeout = 6) => Present(SocialLoginText) || IsVisible(SocialLoginText, timeout);

    public override bool IsLoginButtonVisible(double timeout = 6) => Present(LoginText) || IsVisible(LoginText, timeout);

    public override bool IsFacebookLoginButtonVisible(double timeout = 6) => Present(FacebookLogin) || IsVisible(FacebookLogin, timeout);

    public override bool IsSignUpLinkVisible(double timeout = 6) => Present(SignUpLink) || IsVisible(SignUpLink, timeout);

    public override void TapFacebookLogin() => Find(FacebookLogin, 8).Click();

    // The base version scrolls by Android bounds, which iOS elements do not have; OpenWelcome is the iOS sign up tap.
    public override void TapSignUp() => OpenWelcome();

    // After logout the login screen opens with the keyboard up on the email field (return key "Next",
    // which WDA cannot use to hide it), covering the "Sign up" link that leads to the welcome screen.
    // The link reports visible="false" and its button also holds "Don't have an account?", so its
    // trailing "Sign up" word is tapped by coordinates.
    public override void OpenWelcome()
    {
        HideKeyboard();
        var rect = Find(SignUpLink, 5).Rect;
        TapXy(rect.Right - 35, rect.Y + (rect.Height / 2));
    }

    // The keyboard scrolls the screen up so the heading and logo report visible="false". Focusing the empty password field
    // turns the return key into "Done", which closes the keyboard without submitting (verified on BrowserStack, 13.0.0).
    public override void HideKeyboard()
    {
        if (!KeyboardShown())
        {
            return;
        }

        var password = Find(PasswordInput, 5);
        password.Click();
        password.Clear();
        var done = Driver.FindElements(new ByIosNSPredicate(
            "type IN {'XCUIElementTypeButton', 'XCUIElementTypeKey'} AND name ==[c] 'Done'"));
        if (done.Count > 0)
        {
            done[0].Click();
        }

        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (KeyboardShown() && sw.Elapsed.TotalSeconds < 3)
        {
            Thread.Sleep(300);
        }
    }

    public override string GetEmailValue()
    {
        try
        {
            return (Attr(Find(EmailInput, 5), "value") ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }
}
