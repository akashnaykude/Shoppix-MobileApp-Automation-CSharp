using Allure.Net.Commons;
using OpenQA.Selenium;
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

    private static bool _isBrowserStack;
    private static string? _localUdid;

    /// <summary>The udid of the local Android device of the run (null on BrowserStack).</summary>
    public static string? LocalUdid => _localUdid;
    private static string _platformLabel = "";
    private static readonly List<string> _failedScenarios = new();

    /// <summary>When the Appium session started (BrowserStack's session video starts then).</summary>
    public static DateTime SessionStartedUtc { get; private set; } = DateTime.UtcNow;

    // Feature -> sections (scenario title prefix before " - ") that ran, in order, for the session name.
    private static readonly List<(string Feature, List<string> Sections)> _executed = new();

    [BeforeTestRun]
    public static void BeforeTestRun()
    {
        var root = FindProjectRoot();

        LoadEnvironment(root);
        TestHost.Email = Environment.GetEnvironmentVariable("SHOPPIX_LOGIN_EMAIL") ?? "";
        TestHost.Password = Environment.GetEnvironmentVariable("SHOPPIX_LOGIN_PASSWORD") ?? "";
        TestHost.GmailAddress = Environment.GetEnvironmentVariable("GMAIL_ADDRESS") ?? "";
        TestHost.GmailAppPassword = Environment.GetEnvironmentVariable("GMAIL_APP_PASSWORD") ?? "";
        if (Environment.GetEnvironmentVariable("REFERRAL_CODE") is { Length: > 0 } referral)
        {
            TestHost.ReferralCode = referral.Trim();
        }

        var loginDataPath = Path.Combine(root, LoginDataRelativePath.Replace('/', Path.DirectorySeparatorChar));
        TestHost.LoginData = LoginData.Load(loginDataPath);

        var profile = LoadRunProfile(root);
        UseProfileLoginAccount();
        TestHost.Platform = profile.Platform.Equals("ios", StringComparison.OrdinalIgnoreCase)
            ? MobilePlatform.Ios
            : MobilePlatform.Android;

        var isBrowserStack = profile.Execution.Equals("browserstack", StringComparison.OrdinalIgnoreCase);
        _isBrowserStack = isBrowserStack;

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
            _localUdid = profile.Capabilities.TryGetValue("appium:udid", out var localUdid) ? localUdid?.ToString() : null;
            DeviceRotation.DisableAutoRotate(_localUdid);
            // A killed / crashed run skips AfterTestRun: still leave the device with auto-rotate OFF.
            AppDomain.CurrentDomain.ProcessExit += (_, _) => DeviceRotation.DisableAutoRotate(_localUdid);
            FacebookApp.Restore(_localUdid);
            AppDomain.CurrentDomain.ProcessExit += (_, _) => FacebookApp.Restore(_localUdid);
            // Two local devices at once (Tools\Local\run_local.ps1 -Port): own Appium server and own host systemPort.
            var serverOverride = Environment.GetEnvironmentVariable("APPIUM_SERVER");
            serverUrl = string.IsNullOrWhiteSpace(serverOverride) ? profile.AppiumServer : serverOverride;
            if (int.TryParse(Environment.GetEnvironmentVariable("ANDROID_SYSTEM_PORT"), out var systemPort))
            {
                profile.Capabilities["appium:systemPort"] = systemPort;
            }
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
        SessionStartedUtc = DateTime.UtcNow;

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
            var driver = TestHost.Driver;
            if (_isBrowserStack && driver is not null)
            {
                SetBrowserStackSessionName(driver, BuildSessionName());
                if (_failedScenarios.Count == 0)
                {
                    SetBrowserStackSessionStatus(driver, "passed", "All scenarios passed");
                }
                else
                {
                    var names = string.Join(", ", _failedScenarios.Take(10));
                    SetBrowserStackSessionStatus(
                        driver,
                        "failed",
                        $"{_failedScenarios.Count} scenario(s) failed: {names}");
                }
            }
        }
        catch
        {
            // never let status reporting break teardown
        }

        try
        {
            TestHost.Driver?.Quit();
        }
        catch
        {
            // best-effort teardown
        }

        DeviceRotation.DisableAutoRotate(_localUdid);
        FacebookApp.Restore(_localUdid);
    }

    /// <summary>
    /// A rotation scenario that fails before its own "back to portrait" step must not leave the device in landscape
    /// with auto-rotate ON. Order 15000: after the failure screenshot (10000), before navigation teardowns (20000).
    /// </summary>
    [AfterScenario(Order = 15000)]
    public void RestorePortraitAfterRotation()
    {
        if (!StepHelpers.RotatedInScenario)
        {
            return;
        }

        StepHelpers.RotatedInScenario = false;
        if (TestHost.Driver is not null)
        {
            StepHelpers.RotateToPortrait();
            try
            {
                Console.WriteLine($"[rotation] restored after scenario: {((IRotatable)TestHost.Driver).Orientation}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[rotation] restore check failed: {ex.Message.Split('\n')[0]}");
            }
        }

        DeviceRotation.DisableAutoRotate(_localUdid);
    }

    /// <summary>
    /// Start time of every step (UTC, the clock of the Appium logs) so a speed audit can count the Appium commands of
    /// each step (artifacts/tools/bslog.py).
    /// </summary>
    [BeforeStep]
    public void NoteStepStart(ScenarioContext scenario) =>
        Console.WriteLine($"@step {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff} {scenario.StepContext.StepInfo.Text}");

    /// <summary>
    /// An app crash (e.g. iOS Deactivate show-password toggle, BrowserStack run da_ios_bs_run1) must not fail every
    /// later scenario: bring the app back when it is not in the foreground.
    /// </summary>
    [BeforeScenario(Order = 0)]
    public void EnsureAppInForeground(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        // Local device: the Facebook app only for the tests that need a real Facebook login (FacebookApp).
        var tags = scenarioContext.ScenarioInfo.CombinedTags.Concat(featureContext.FeatureInfo.Tags);
        FacebookApp.SetEnabled(_localUdid, tags.Contains("continue_with_email"));

        var driver = TestHost.Driver;
        if (driver is null || string.IsNullOrEmpty(TestHost.AppPackage))
        {
            return;
        }

        try
        {
            var state = driver.GetAppState(TestHost.AppPackage);
            if (state != OpenQA.Selenium.Appium.Enums.AppState.RunningInForeground)
            {
                Console.WriteLine($"App was not in the foreground ({state}), e.g. after a crash: activating it");
                driver.ActivateApp(TestHost.AppPackage);
                Thread.Sleep(1500);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"App state check failed: {ex.Message}");
        }
    }

    [AfterScenario]
    public void AfterScenario(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        RecordExecuted(featureContext.FeatureInfo.Title, scenarioContext.ScenarioInfo.Title);

        // Assert.Ignore/Inconclusive (e.g. backend registration throttle) are skips, not failures.
        if (scenarioContext.TestError is null or NUnit.Framework.IgnoreException or NUnit.Framework.InconclusiveException)
        {
            return;
        }

        lock (_failedScenarios)
        {
            _failedScenarios.Add(scenarioContext.ScenarioInfo.Title);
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

    private static void RecordExecuted(string feature, string scenarioTitle)
    {
        var dash = scenarioTitle.IndexOf(" - ", StringComparison.Ordinal);
        var section = dash > 0 ? scenarioTitle[..dash] : null;
        lock (_executed)
        {
            var entry = _executed.FirstOrDefault(e => e.Feature == feature);
            if (entry.Feature is null)
            {
                entry = (feature, new List<string>());
                _executed.Add(entry);
            }

            if (section is not null && !entry.Sections.Contains(section))
            {
                entry.Sections.Add(section);
            }
        }
    }

    /// <summary>
    /// Session name describing what actually ran, e.g. "iOS - Settings screen: Change password" or
    /// "iOS - Welcome screen, Login screen" (falls back to "Full Regression Suite" for wide runs).
    /// </summary>
    private static string BuildSessionName()
    {
        lock (_executed)
        {
            string scope;
            if (_executed.Count == 0)
            {
                scope = "No scenarios executed";
            }
            else if (_executed.Count > 4)
            {
                scope = "Full Regression Suite";
            }
            else
            {
                scope = string.Join(", ", _executed.Select(e =>
                    e.Sections.Count == 0 ? e.Feature : $"{e.Feature}: {string.Join(", ", e.Sections)}"));
            }

            var name = $"{_platformLabel} - {scope}";
            return name.Length > 250 ? name[..250] : name;
        }
    }

    private static void SetBrowserStackSessionName(AppiumDriver driver, string name)
    {
        try
        {
            var payload = $"{{\"action\": \"setSessionName\", \"arguments\": {{\"name\": \"{JsonEscape(name)}\"}}}}";
            ((IJavaScriptExecutor)driver).ExecuteScript("browserstack_executor: " + payload);
        }
        catch
        {
            // best-effort; naming must never fail the run
        }
    }

    private static string JsonEscape(string value) => value
        .Replace("\\", "\\\\")
        .Replace("\"", "\\\"")
        .Replace("\r", " ")
        .Replace("\n", " ");

    /// <summary>
    /// Reports the final pass/fail status (and reason) of the BrowserStack session
    /// via the browserstack_executor JS hook. Without this every session shows as
    /// "Unknown" with no name/status on the dashboard.
    /// </summary>
    private static void SetBrowserStackSessionStatus(AppiumDriver driver, string status, string reason)
    {
        try
        {
            var safeReason = JsonEscape(reason);
            if (safeReason.Length > 500)
            {
                safeReason = safeReason.Substring(0, 500);
            }

            var payload =
                $"{{\"action\": \"setSessionStatus\", \"arguments\": {{\"status\": \"{status}\", \"reason\": \"{safeReason}\"}}}}";
            ((IJavaScriptExecutor)driver).ExecuteScript("browserstack_executor: " + payload);
        }
        catch
        {
            // best-effort; status reporting must never fail the run
        }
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
            IosSourceMode.Full(driver);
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

    /// <summary>
    /// A run target may have its own login account, so the three targets can run login / menu / settings tests at the same
    /// time: .env SHOPPIX_LOGIN_EMAIL__&lt;RUN_PROFILE, dots as _, upper case&gt; (+ _PASSWORD), e.g.
    /// SHOPPIX_LOGIN_EMAIL__STAGE_IOS_BROWSERSTACK. Without it the shared SHOPPIX_LOGIN_EMAIL is used.
    /// </summary>
    private static void UseProfileLoginAccount()
    {
        var profileName = Environment.GetEnvironmentVariable("RUN_PROFILE");
        var key = (string.IsNullOrWhiteSpace(profileName) ? DefaultRunProfile : profileName).Trim().Replace('.', '_').ToUpperInvariant();
        if (Environment.GetEnvironmentVariable($"SHOPPIX_LOGIN_EMAIL__{key}") is { Length: > 0 } email &&
            Environment.GetEnvironmentVariable($"SHOPPIX_LOGIN_PASSWORD__{key}") is { Length: > 0 } password)
        {
            TestHost.Email = email.Trim();
            TestHost.Password = password;
            Console.WriteLine($"Login account of {key}: {TestHost.Email}");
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

        // BROWSERSTACK_APP (bs://...) runs another uploaded build without editing the profile.
        var app = Environment.GetEnvironmentVariable("BROWSERSTACK_APP");
        if (string.IsNullOrWhiteSpace(app))
        {
            app = profile.App;
        }

        if (!string.IsNullOrEmpty(app))
        {
            caps["appium:app"] = app;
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

            if (!string.IsNullOrEmpty(profile.BrowserStack.AppiumVersion))
            {
                bstackOptions["appiumVersion"] = profile.BrowserStack.AppiumVersion;
            }
        }

        // Optional per-run build name (e.g. "Shoppix iOS - Change password") so a targeted run gets its own build.
        var buildOverride = Environment.GetEnvironmentVariable("BROWSERSTACK_BUILD_NAME");
        if (!string.IsNullOrWhiteSpace(buildOverride))
        {
            bstackOptions["buildName"] = buildOverride.Trim();
        }

        // Name the session so the dashboard never shows "Untitled Test ..."; AfterTestRun renames it to
        // what actually ran (feature + sections). The driver is session-scoped (one session per run).
        _platformLabel = profile.Platform.Equals("ios", StringComparison.OrdinalIgnoreCase) ? "iOS" : "Android";
        bstackOptions["sessionName"] = $"{_platformLabel} - Automation run";

        // BrowserStack's W3C protocol expects device/OS selection inside bstack:options. BS_DEVICE / BS_OS_VERSION pick another
        // device for one run (e.g. a 32-bit capable Galaxy S22 for the Facebook app of the Continue with email tests).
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

        if (Environment.GetEnvironmentVariable("BS_DEVICE") is { Length: > 0 } device)
        {
            bstackOptions["deviceName"] = device.Trim();
            if (Environment.GetEnvironmentVariable("BS_OS_VERSION") is { Length: > 0 } os)
            {
                bstackOptions["osVersion"] = os.Trim();
            }
        }

        // BS_LOCAL=<identifier>: the device's traffic goes through a BrowserStackLocal --force-local tunnel on this machine, so
        // sites see the office network instead of a cloud IP (Facebook web login asked a human challenge from the cloud).
        if (Environment.GetEnvironmentVariable("BS_LOCAL") is { Length: > 0 } localId)
        {
            bstackOptions["local"] = true;
            bstackOptions["localIdentifier"] = localId.Trim();
        }

        // Apps installed next to Shoppix (bs:// ids), e.g. the Facebook app so the Facebook login runs in the app, not in a
        // Chrome tab that gets a human challenge (Android BrowserStack, 31/12/2026). BrowserStack takes it as a top-level
        // appium capability (inside bstack:options it is refused as BROWSERSTACK_INVALID_CAPS).
        if (Environment.GetEnvironmentVariable("BS_OTHER_APPS") is { Length: > 0 } otherApps)
        {
            caps["appium:otherApps"] = otherApps.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        caps["bstack:options"] = bstackOptions;

        // Receipts runs (Tools/BrowserStack/run_bs.ps1 + Tools/Receipts/bs_media.py): a receipt image in the gallery /
        // camera roll, and camera image injection so the scanner photographs a generated receipt.
        var media = Environment.GetEnvironmentVariable("BS_UPLOAD_MEDIA");
        if (!string.IsNullOrWhiteSpace(media))
        {
            bstackOptions["uploadMedia"] = media.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BS_CAMERA_MEDIA")))
        {
            bstackOptions["enableCameraImageInjection"] = true;
        }

        return ("https://hub-cloud.browserstack.com/wd/hub", caps);
    }

    private static void PrepareLocalAndroidProfile(RunProfile profile)
    {
        if (profile.Devices.Count > 0)
        {
            var device = DeviceSelector.Select(profile.Devices, Environment.GetEnvironmentVariable("ANDROID_UDID"));
            profile.Capabilities["appium:udid"] = device.Udid;
            profile.Capabilities["appium:platformVersion"] = device.PlatformVersion;
            Console.WriteLine($"[device] Using {device.Udid} (Android {device.PlatformVersion}) {device.Name}".TrimEnd());
        }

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

    internal static string FindProjectRoot()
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
