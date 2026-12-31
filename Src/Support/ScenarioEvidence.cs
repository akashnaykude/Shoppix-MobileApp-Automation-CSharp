using Allure.Net.Commons;
using OpenQA.Selenium.Appium.Android;
using Reqnroll;
using Shoppix.MobileApp.Automation.Core;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Allure evidence of every scenario, passed or failed: a screenshot of its last screen and its video. Android local:
/// an Appium screen recording per scenario, always for @sanity (SANITY_VIDEO=0 turns it off) and for other scenarios with
/// TEST_VIDEO=1 (run_local.ps1 -Video; off by default: ~1-2 s a scenario). BrowserStack records the whole session itself
/// (Appium recording is not available there): each scenario gets the link to that video and the time it starts in it.
/// A failed scenario's screenshot and page source come from <see cref="Hooks"/>.
/// </summary>
[Binding]
public sealed class ScenarioEvidence
{
    // Low bit rate: the videos are embedded in the single-file Allure report (mostly still screens, ~1-3 MB a scenario).
    private const int VideoBitRate = 800_000;

    private static readonly bool IsBrowserStack =
        (Environment.GetEnvironmentVariable("RUN_PROFILE") ?? "").Contains("browserstack", StringComparison.OrdinalIgnoreCase);

    private static bool RecordVideo(ScenarioContext scenario) =>
        !IsBrowserStack && TestHost.Platform == MobilePlatform.Android &&
        (scenario.ScenarioInfo.CombinedTags.Contains("sanity")
            ? Environment.GetEnvironmentVariable("SANITY_VIDEO") != "0"
            : Environment.GetEnvironmentVariable("TEST_VIDEO") == "1");

    private bool _recording;
    private TimeSpan _startInSession;

    /// <summary>
    /// Attaches the current screen to the running Allure step (e.g. an alert before it is dismissed). The test reports
    /// show it next to the scenario's last screen. Never fails the test.
    /// </summary>
    public static void AttachScreen(string label)
    {
        try
        {
            if (TestHost.Driver is { } driver)
            {
                AllureApi.AddAttachment(label, "image/png", driver.GetScreenshot().AsByteArray, ".png");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Screenshot '{label}' could not be attached: {ex.Message.Split('\n')[0]}");
        }
    }

    [BeforeScenario(Order = 1)]
    public void StartEvidence(ScenarioContext scenario)
    {
        _startInSession = DateTime.UtcNow - Hooks.SessionStartedUtc;
        if (!RecordVideo(scenario) || TestHost.Driver is not AndroidDriver android || s_recordingBroken)
        {
            return;
        }

        try
        {
            android.StartRecordingScreen(AndroidStartScreenRecordingOptions.GetAndroidStartScreenRecordingOptions()
                .WithTimeLimit(TimeSpan.FromMinutes(3))
                .WithBitRate(VideoBitRate));
            _recording = true;
        }
        catch (Exception ex)
        {
            // A device that refuses screenrecord (Realme 7342ffa0 / ColorOS: "Permission denied" until Developer options >
            // "Disable permission monitoring" is on) refuses it every time: not tried again in this run (5.5 s the first try).
            s_recordingBroken = ex.Message.Contains("does not exist after", StringComparison.Ordinal);
            Console.WriteLine($"Screen recording could not start (no videos in this run): {ex.Message.Split('\n')[0]}");
        }
    }

    private static bool s_recordingBroken;

    [AfterScenario(Order = 1)]
    public void AttachEvidence(ScenarioContext scenario)
    {
        var name = scenario.ScenarioInfo.Title.Split(" - ")[0];
        var driver = TestHost.Driver;
        if (driver is null)
        {
            return;
        }

        if (scenario.TestError is null)
        {
            try
            {
                AllureApi.AddAttachment($"{name} - last screen", "image/png", driver.GetScreenshot().AsByteArray, ".png");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Screenshot for Allure failed: {ex.Message.Split('\n')[0]}");
            }
        }

        if (_recording && driver is AndroidDriver android)
        {
            _recording = false;
            try
            {
                var video = Convert.FromBase64String(android.StopRecordingScreen());
                AllureApi.AddAttachment($"{name} - video", "video/mp4", video, ".mp4");
                Console.WriteLine($"Scenario video attached ({video.Length / 1024} KB)");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Screen recording could not be attached: {ex.Message.Split('\n')[0]}");
            }
        }

        if (IsBrowserStack && driver.SessionId is { } session)
        {
            var url = $"https://app-automate.browserstack.com/dashboard/v2/sessions/{session}";
            Console.WriteLine($"SANITY_VIDEO_URL: {url}");
            var text = $"BrowserStack session video (whole run): {url}\nThis scenario starts at about {_startInSession:mm\\:ss} in the video.";
            AllureApi.AddAttachment($"{name} - BrowserStack video link", "text/plain", System.Text.Encoding.UTF8.GetBytes(text), ".txt");
        }
    }
}
