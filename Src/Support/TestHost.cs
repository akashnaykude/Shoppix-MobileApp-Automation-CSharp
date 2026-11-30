using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>Mobile platform under test for the current run.</summary>
public enum MobilePlatform
{
    Android,
    Ios,
}

/// <summary>
/// Session-scoped shared state, equivalent to the pytest session fixtures
/// (driver, env_setup, login_data). Created once per test run in <see cref="Hooks"/>.
/// </summary>
public static class TestHost
{
    public static AppiumDriver Driver { get; set; } = null!;
    public static MobilePlatform Platform { get; set; } = MobilePlatform.Android;
    public static string AppPackage { get; set; } = "";
    public static string Email { get; set; } = "";
    public static string Password { get; set; } = "";
    public static string GmailAddress { get; set; } = "";
    public static string GmailAppPassword { get; set; } = "";
    public static Core.LoginData LoginData { get; set; } = null!;
}
