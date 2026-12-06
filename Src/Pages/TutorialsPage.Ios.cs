using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// iOS Tutorials (artifacts/discovery/mi/howto, mi/cta, i17-i21). The camera buttons show the app's own "Camera access
/// required" sheet (Allow Camera / Cancel) before iOS is asked; videos are embedded YouTube players.
/// </summary>
public sealed class TutorialsPageIos : TutorialsPage
{
    public TutorialsPageIos(AppiumDriver driver) : base(driver)
    {
    }

    protected override By BackButton => new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND label == 'Back'");

    // The iOS system alert reads '"Shoppix" would like to access the Camera.' (run menu_ios_bs_run1, iOS 26).
    protected override bool IsCameraFlow(string source, List<string> texts) =>
        texts.Contains("Camera access required for receipt scanning") ||
        texts.Any(t => t.Contains("would like to access the camera", StringComparison.OrdinalIgnoreCase));

    protected override By CameraPermissionCancel => new ByIosNSPredicate(
        "type == 'XCUIElementTypeButton' AND (label == 'Cancel' OR label == 'Don\\'t Allow' OR label == 'Don\u2019t Allow')");

    protected override By VideoPlayer => new ByIosNSPredicate("label CONTAINS 'YouTube'");
}
