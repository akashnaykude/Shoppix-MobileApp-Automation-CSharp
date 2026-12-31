using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages;
using Shoppix.MobileApp.Automation.Pages.Demographics;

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

    public static SettingsPage Settings() => Ios ? new SettingsPageIos(Driver) : new SettingsPageAndroid(Driver);

    public static ContinueWithEmailPage ContinueWithEmail() =>
        Ios ? new ContinueWithEmailPageIos(Driver) : new ContinueWithEmailPageAndroid(Driver);

    public static EmailForNotificationsPage EmailForNotifications() =>
        Ios ? new EmailForNotificationsPageIos(Driver) : new EmailForNotificationsPageAndroid(Driver);

    public static FacebookAuthPage FacebookAuth() => new(Driver);

    public static FacebookSignUpPage FacebookSignUp() => new(Driver);

    public static ChangePasswordPage ChangePassword() =>
        Ios ? new ChangePasswordPageIos(Driver) : new ChangePasswordPageAndroid(Driver);

    public static ChangeEmailPage ChangeEmail() =>
        Ios ? new ChangeEmailPageIos(Driver) : new ChangeEmailPageAndroid(Driver);

    public static DeactivateAccountPage DeactivateAccount() =>
        Ios ? new DeactivateAccountPageIos(Driver) : new DeactivateAccountPageAndroid(Driver);

    /// <summary>Settings -> Delete account: the deactivate screens with the delete texts.</summary>
    public static DeactivateAccountPage DeleteAccount() =>
        Ios ? new DeactivateAccountPageIos(Driver, AccountAction.Delete) : new DeactivateAccountPageAndroid(Driver, AccountAction.Delete);

    public static MenuPage Menu() => Ios ? new MenuPageIos(Driver) : new MenuPageAndroid(Driver);

    public static FaqPage Faq() => Ios ? new FaqPageIos(Driver) : new FaqPageAndroid(Driver);

    public static TutorialsPage Tutorials() => Ios ? new TutorialsPageIos(Driver) : new TutorialsPageAndroid(Driver);

    public static LegalPage Legal(LegalDocument document) =>
        Ios ? new LegalPageIos(Driver, document) : new LegalPageAndroid(Driver, document);

    public static MyProfilePage MyProfile() => Ios ? new MyProfilePageIos(Driver) : new MyProfilePageAndroid(Driver);

    public static YourDetailsPage YourDetails() => Ios ? new YourDetailsPageIos(Driver) : new YourDetailsPageAndroid(Driver);

    public static HouseholdPage Household() => Ios ? new HouseholdPageIos(Driver) : new HouseholdPageAndroid(Driver);

    public static EmploymentPage Employment() => Ios ? new EmploymentPageIos(Driver) : new EmploymentPageAndroid(Driver);

    public static PetsPage Pets() => Ios ? new PetsPageIos(Driver) : new PetsPageAndroid(Driver);

    public static ShoppingDetailsPage ShoppingDetails() => Ios ? new ShoppingDetailsPageIos(Driver) : new ShoppingDetailsPageAndroid(Driver);

    public static UpdateReminderPopup UpdateReminder() => Ios ? new UpdateReminderPopupIos(Driver) : new UpdateReminderPopupAndroid(Driver);

    public static Pages.Rewards.RewardsPage Rewards() =>
        Ios ? new Pages.Rewards.RewardsPageIos(Driver) : new Pages.Rewards.RewardsPageAndroid(Driver);

    public static Pages.Notifications.NotificationsPage Notifications() =>
        Ios ? new Pages.Notifications.NotificationsPageIos(Driver) : new Pages.Notifications.NotificationsPageAndroid(Driver);

    public static Pages.Receipts.ReceiptsPage Receipts() =>
        Ios ? new Pages.Receipts.ReceiptsPageIos(Driver) : new Pages.Receipts.ReceiptsPageAndroid(Driver);

    public static Pages.Challenge.ChallengePage Challenge() =>
        Ios ? new Pages.Challenge.ChallengePageIos(Driver) : new Pages.Challenge.ChallengePageAndroid(Driver);

    public static Pages.Passive.PassivePage Passive() =>
        Ios ? new Pages.Passive.PassivePageIos(Driver) : new Pages.Passive.PassivePageAndroid(Driver);

    public static Pages.Online.OnlinePage Online() =>
        Ios ? new Pages.Online.OnlinePageIos(Driver) : new Pages.Online.OnlinePageAndroid(Driver);

    public static Pages.Surveys.SurveysPage Surveys() =>
        Ios ? new Pages.Surveys.SurveysPageIos(Driver) : new Pages.Surveys.SurveysPageAndroid(Driver);
}
