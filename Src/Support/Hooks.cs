using Allure.Net.Commons;
using OpenQA.Selenium.Appium;
using Reqnroll;
using Shoppix.MobileApp.Automation.Core;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Session and scenario lifecycle, equivalent to conftest.py:
/// session-scoped driver creation, .env + run profile loading, APK/activity
/// resolution and failure artifact capture (screenshot + page source).
/// </summary>
[Binding]
public sealed class Hooks
{
    private const string DefaultRunProfile = "stage.android.local";
    private const string LoginDataRelativePath = "Data/Login/stage_login_data.json";

    [BeforeTestRun]
    public static void BeforeTestRun()
    {
        var root = FindProjectRoot();

        LoadEnvironment(root);
        TestHost.Email = Environment.GetEnvironmentVariable("SHOPPIX_LOGIN_EMAIL") ?? "";
        TestHost.Password = Environment.GetEnvironmentVariable("SHOPPIX_LOGIN_PASSWORD") ?? "";
        TestHost.GmailAddress = Environment.GetEnvironmentVariable("GMAIL_ADDRESS") ?? "";
        TestHost.GmailAppPassword = Environment.GetEnvironmentVariable("GMAIL_APP_PASSWORD") ?? "";

        var loginDataPath = Path.Combine(root, LoginDataRelativePath.Replace('/', Path.DirectorySeparatorChar));
        TestHost.LoginData = LoginData.Load(loginDataPath);

        var profile = LoadRunProfile(root);
        TestHost.Platform = profile.Platform.Equals("ios", StringComparison.OrdinalIgnoreCase)
            ? MobilePlatform.Ios
            : MobilePlatform.Android;

        var isBrowserStack = profile.Execution.Equals("browserstack", StringComparison.OrdinalIgnoreCase);

        string serverUrl;
        Dictionary<string, object?> capabilities;

        if (isBrowserStack)
        {
            TestHost.AppPackage = profile.Capabilities.TryGetValue("appium:appPackage", out var bsPkg) ? bsPkg?.ToString() ?? "" : "";
            if (string.IsNullOrEmpty(TestHost.AppPackage) && profile.Capabilities.TryGetValue("appium:bundleId", out var bsBundle))
            {
                TestHost.AppPackage = bsBundle?.ToString() ?? "";
            }

            (serverUrl, capabilities) = BuildBrowserStackProfile(profile);
        }
        else
        {
            PrepareLocalAndroidProfile(profile);
            serverUrl = profile.AppiumServer;
            capabilities = profile.Capabilities;
            TestHost.AppPackage = capabilities.TryGetValue("appium:appPackage", out var pkg) ? pkg?.ToString() ?? "" : "";
        }

        var driver = TestHost.Platform == MobilePlatform.Ios
            ? (AppiumDriver)DriverFactory.CreateIosDriver(serverUrl, capabilities)
            : DriverFactory.CreateAndroidDriver(serverUrl, capabilities);

        // Appium.NET can return a driver with an empty session when the remote
        // end rejects the request (e.g. BrowserStack invalid device/OS) without
        // throwing. Fail fast so the suite never runs against a dead session.
        if (driver.SessionId is null || string.IsNullOrEmpty(driver.SessionId.ToString()))
        {
            throw new InvalidOperationException(
                $"Appium session was not created for profile '{profile.Platform}/{profile.Execution}'. " +
                "Check device/OS capabilities and credentials.");
        }

        TestHost.Driver = driver;

        if (!isBrowserStack && !string.IsNullOrEmpty(TestHost.AppPackage))
        {
            try
            {
                driver.ActivateApp(TestHost.AppPackage);
            }
            catch
            {
                // Session may already be on the target app; keep startup resilient.
            }
        }
    }

    [AfterTestRun]
    public static void AfterTestRun()
    {
        try
        {
            TestHost.Driver?.Quit();
        }
        catch
        {
            // best-effort teardown
        }
    }

    [AfterScenario]
    public void AfterScenario(ScenarioContext scenarioContext)
    {
        if (scenarioContext.TestError is null)
        {
            return;
        }

        var driver = TestHost.Driver;
        if (driver is null)
        {
            return;
        }

        var safeName = scenarioContext.ScenarioInfo.Title
            .Replace(" ", "_")
            .Replace("/", "_")
            .Replace("\\", "_");

        AttachFailureArtifacts(driver, safeName);
    }

    private static void AttachFailureArtifacts(AppiumDriver driver, string testName)
    {
        var screenshotDir = Path.Combine(FindProjectRoot(), "artifacts", "screenshots");
        Directory.CreateDirectory(screenshotDir);

        try
        {
            var screenshot = driver.GetScreenshot();
            var pngPath = Path.Combine(screenshotDir, $"{testName}.png");
            screenshot.SaveAsFile(pngPath);
            try
            {
                AllureApi.AddAttachment($"{testName}_screenshot", "image/png", screenshot.AsByteArray, ".png");
            }
            catch
            {
                // Allure context may be unavailable; file is still saved on disk.
            }
        }
        catch
        {
            // Driver can be half-crashed on failure; never break reporting.
        }

        try
        {
            var source = driver.PageSource ?? "";
            var xmlPath = Path.Combine(screenshotDir, $"{testName}.xml");
            File.WriteAllText(xmlPath, source);
            try
            {
                AllureApi.AddAttachment(
                    $"{testName}_page_source",
                    "application/xml",
                    System.Text.Encoding.UTF8.GetBytes(source),
                    ".xml");
            }
            catch
            {
                // best-effort attach
            }
        }
        catch
        {
            // best-effort page source capture
        }
    }

    private static RunProfile LoadRunProfile(string root)
    {
        var profileName = Environment.GetEnvironmentVariable("RUN_PROFILE");
        if (string.IsNullOrWhiteSpace(profileName))
        {
            profileName = DefaultRunProfile;
        }

        var profilePath = Path.Combine(root, "Configs", "Profiles", profileName.Trim() + ".json");
        return ConfigLoader.LoadProfile(profilePath);
    }

    private static (string ServerUrl, Dictionary<string, object?> Capabilities) BuildBrowserStackProfile(RunProfile profile)
    {
        var user = Environment.GetEnvironmentVariable("BROWSERSTACK_USERNAME");
        var key = Environment.GetEnvironmentVariable("BROWSERSTACK_ACCESS_KEY");
        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException(
                "BrowserStack credentials missing. Set BROWSERSTACK_USERNAME and BROWSERSTACK_ACCESS_KEY in .env.");
        }

        var caps = new Dictionary<string, object?>(profile.Capabilities);

        // Launch is driven by the uploaded bs:// app; package/activity are only
        // needed by in-session app helpers (TestHost.AppPackage), not BrowserStack.
        caps.Remove("appium:appPackage");
        caps.Remove("appium:appActivity");

        if (!string.IsNullOrEmpty(profile.App))
        {
            caps["appium:app"] = profile.App;
        }

        var bstackOptions = new Dictionary<string, object>
        {
            ["userName"] = user,
            ["accessKey"] = key,
        };

        if (profile.BrowserStack is not null)
        {
            if (!string.IsNullOrEmpty(profile.BrowserStack.BuildName))
            {
                bstackOptions["buildName"] = profile.BrowserStack.BuildName;
            }

            if (!string.IsNullOrEmpty(profile.BrowserStack.ProjectName))
            {
                bstackOptions["projectName"] = profile.BrowserStack.ProjectName;
            }
        }

        // BrowserStack's W3C protocol expects device/OS selection inside bstack:options.
        if (caps.TryGetValue("appium:deviceName", out var deviceName) && deviceName is not null)
        {
            bstackOptions["deviceName"] = deviceName.ToString()!;
            caps.Remove("appium:deviceName");
        }

        if (caps.TryGetValue("appium:platformVersion", out var osVersion) && osVersion is not null)
        {
            bstackOptions["osVersion"] = osVersion.ToString()!;
            caps.Remove("appium:platformVersion");
        }

        caps["bstack:options"] = bstackOptions;

        return ("https://hub-cloud.browserstack.com/wd/hub", caps);
    }

    private static void PrepareLocalAndroidProfile(RunProfile profile)
    {
        if (profile.Apk is not null)
        {
            var resolvedApk = ApkResolver.ResolveLatestApk(profile.Apk.BaseFolder, profile.Apk.FixedApkName);
            profile.Capabilities["appium:app"] = resolvedApk;
        }

        var appPackage = profile.Capabilities.TryGetValue("appium:appPackage", out var pkg) ? pkg?.ToString() : null;
        var udid = profile.Capabilities.TryGetValue("appium:udid", out var u) ? u?.ToString() : null;

        if (!string.IsNullOrEmpty(appPackage) && !string.IsNullOrEmpty(udid))
        {
            var resolvedActivity = ActivityResolver.ResolveLaunchActivity(udid!, appPackage!);
            if (!string.IsNullOrEmpty(resolvedActivity))
            {
                profile.Capabilities["appium:appActivity"] = resolvedActivity!;
            }
        }

        if (!profile.Capabilities.ContainsKey("appium:appWaitActivity"))
        {
            profile.Capabilities["appium:appWaitActivity"] = "*";
        }

        if (!profile.Capabilities.ContainsKey("appium:appWaitDuration"))
        {
            profile.Capabilities["appium:appWaitDuration"] = 20000L;
        }
    }

    private static void LoadEnvironment(string root)
    {
        var envPath = Path.Combine(root, ".env");
        if (File.Exists(envPath))
        {
            DotNetEnv.Env.Load(envPath);
        }
    }

    private static string FindProjectRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Shoppix.MobileApp.Automation.csproj")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}
