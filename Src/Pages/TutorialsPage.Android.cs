using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Android Tutorials (Compose, artifacts/discovery/ma/howto, ma/cta, m40). The camera buttons ask for the camera with
/// Android's own permission dialog; Back closes it without counting as a refusal.
/// </summary>
public sealed class TutorialsPageAndroid : TutorialsPage
{
    // Devices that grant the camera up front (e.g. autoGrantPermissions) open the camera preview directly.
    private static readonly Regex CameraPreview = new("class=\"[^\"]*(TextureView|SurfaceView|PreviewView)\"");

    public TutorialsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    // 14.0.0 (1798455111) names it by test id (tutorials_button_back, tutorial_step_list_button_back); "Back" before.
    protected override By BackButton => AppiumBy.AndroidUIAutomator(
        "new UiSelector().className(\"android.widget.ImageView\").descriptionMatches(\"Back|.*_button_back\")");

    // The receipt scanner also counts: on 14.0.0 (1798614205) its preview view is not always in the source yet (run
    // rg_L_menu, walkthrough_snapping_221000.xml: Standard / Long / A4 and Toggle Flash only).
    protected override bool IsCameraFlow(string source, List<string> texts) =>
        (source.Contains("permissioncontroller") && texts.Any(t => t.Contains("take pictures"))) || CameraPreview.IsMatch(source) ||
        (texts.Contains("Standard") && texts.Contains("A4") && source.Contains("Toggle Flash")) ||
        // 14.0.0 (1798614205): the first camera use after a login shows the camera tips first (run fx1_L_menu).
        source.Contains("tutorial_camera_text_heading") || texts.Contains("Get the perfect shot");

    protected override By CameraPermissionCancel => AppiumBy.AndroidUIAutomator(
        "new UiSelector().packageNameMatches(\".*permissioncontroller\")");

    protected override By VideoPlayer => AppiumBy.XPath("//android.webkit.WebView");
}
