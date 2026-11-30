using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Creates platform-specific page objects based on <see cref="TestHost.Platform"/>.
/// Step bindings resolve pages through this factory so step logic stays shared
/// while only the locators differ per platform.
/// </summary>
public static class PageFactory
{
    private static AppiumDriver Driver => TestHost.Driver;

    private static bool Ios => TestHost.Platform == MobilePlatform.Ios;

    public static WelcomePage Welcome() => Ios ? new WelcomePageIos(Driver) : new WelcomePageAndroid(Driver);

    public static LoginPage Login() => Ios ? new LoginPageIos(Driver) : new LoginPageAndroid(Driver);

    public static ForgotPasswordPage ForgotPassword() =>
        Ios ? new ForgotPasswordPageIos(Driver) : new ForgotPasswordPageAndroid(Driver);

    public static RegistrationPage Registration() =>
        Ios ? new RegistrationPageIos(Driver) : new RegistrationPageAndroid(Driver);

    public static WaitingListPage WaitingList() =>
        Ios ? new WaitingListPageIos(Driver) : new WaitingListPageAndroid(Driver);

    public static HomePage Home() => Ios ? new HomePageIos(Driver) : new HomePageAndroid(Driver);
}
