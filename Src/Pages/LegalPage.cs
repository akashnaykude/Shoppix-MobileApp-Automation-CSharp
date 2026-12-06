using System.Text.RegularExpressions;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages;

public enum LegalDocument
{
    Terms,
    Privacy,
}

/// <summary>
/// Menu -> Terms and Conditions / Privacy Policy: a web page inside the app with a version selector (current version
/// marked "Current"; an older version shows "Version N.N") (artifacts/discovery/ma/m20-m24, m51-m53, mi/i13-i14).
/// </summary>
public abstract class LegalPage : BasePage
{
    private static readonly Regex VersionValue = new(@"^V(\d+(?:\.\d+)?) ");

    protected LegalPage(AppiumDriver driver, LegalDocument document) : base(driver) => Document = document;

    public LegalDocument Document { get; }

    public static LegalDocument FromMenuRow(string row) => row switch
    {
        "Terms and Conditions" => LegalDocument.Terms,
        "Privacy Policy" => LegalDocument.Privacy,
        _ => throw new ArgumentException($"Not a legal page: {row}"),
    };

    public string Title => Document == LegalDocument.Terms ? "Terms and Conditions" : "Privacy Policy";

    public string Heading => Document == LegalDocument.Terms
        ? "SHOPPIX MEMBERSHIP TERMS AND CONDITIONS"
        : "Privacy Policy of Shoppix Participation";

    protected abstract By BackButton { get; }

    protected abstract By VersionSelector { get; }

    /// <summary>The "Shoppix" link at the top of the web page.</summary>
    protected abstract By ShoppixLink { get; }

    /// <summary>Selected version, e.g. "V3.0 23 September 2025"; empty when the selector is not shown.</summary>
    public abstract string SelectedVersion();

    /// <summary>Opens the version selector and picks the version below the selected one; returns it, empty when none.</summary>
    public abstract string SelectOlderVersion();

    /// <summary>The page with its heading (the web content loads in ~5-8s on Android).</summary>
    public bool IsDisplayed(double timeout = 20) => IsVisible(ByText(Heading), timeout) && Present(ByText(Title));

    public bool IsCurrentVersionLabelShown() => Present(ByText("Current"));

    /// <summary>"Version 2.0" for "V2.0 21 June 2017".</summary>
    public static string VersionLabel(string version) =>
        VersionValue.Match(version) is { Success: true } m ? $"Version {m.Groups[1].Value}" : "";

    public bool IsVersionLabelShown(string label, double timeout = 8) => IsVisible(ByText(label), timeout);

    /// <summary>True when the page shows a paragraph of text (not an empty or error page).</summary>
    public bool HasBodyText() => PageTexts().Any(t => t.Length > 150);

    public void TapShoppixLink() => FindClickable(ShoppixLink, 8).Click();

    public void TapBack() => FindClickable(BackButton, 8).Click();
}
