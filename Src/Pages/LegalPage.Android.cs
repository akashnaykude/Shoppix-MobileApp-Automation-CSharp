using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

/// <summary>
/// Android Terms / Privacy (WebView, artifacts/discovery/ma/m20-m24, m51-m53). The version selector
/// (TC_selector / privacySelect) opens a list dialog of CheckedTextViews, newest first.
/// </summary>
public sealed class LegalPageAndroid : LegalPage
{
    public LegalPageAndroid(AppiumDriver driver, LegalDocument document) : base(driver, document)
    {
    }

    protected override By BackButton => AppiumBy.AndroidUIAutomator("new UiSelector().className(\"android.widget.ImageView\").descriptionMatches(\"Back|.*_button_back\")");

    protected override By VersionSelector => AppiumBy.XPath(
        Document == LegalDocument.Terms ? "//*[@resource-id='TC_selector']" : "//*[@resource-id='privacySelect']");

    protected override By ShoppixLink => AppiumBy.XPath(
        "//android.view.View[@clickable='true'][@text='Shoppix' or @content-desc='Shoppix' or ./android.widget.TextView[@text='Shoppix']]");

    private static readonly By VersionOptions = AppiumBy.XPath("//android.widget.CheckedTextView[@resource-id='android:id/text1']");

    public override string SelectedVersion() => FindAll(VersionSelector).FirstOrDefault()?.Text ?? "";

    public override string SelectOlderVersion()
    {
        FindClickable(VersionSelector, 8).Click();
        if (!IsVisible(VersionOptions, 6))
        {
            return "";
        }

        var options = FindAll(VersionOptions).ToList();
        var current = options.FindIndex(o => AttrLower(o, "checked") == "true");
        var older = options.ElementAtOrDefault(Math.Max(current, 0) + 1);
        if (older is null)
        {
            SafeBack();
            return "";
        }

        var text = older.Text;
        older.Click();
        return text;
    }
}
