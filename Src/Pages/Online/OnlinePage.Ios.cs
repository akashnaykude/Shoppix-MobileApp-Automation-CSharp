using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;

namespace Shoppix.MobileApp.Automation.Pages.Online;

/// <summary>
/// iOS: texts are StaticTexts, the row buttons (Connect / View / Reconnect) Buttons; a link inside a text is the last line
/// of its StaticText ("...\nInformation about account connection"). The sign-in sheet has a TextField, a SecureTextField
/// (a TextField once the eye shows the password) and the eye Button (name "eye"). The first Online visit after a login
/// shows "Send your email receipts" with "Get Tokens". Discovery artifacts/discovery/oi (iPhone 17 / iOS 26, 13.0.0).
/// </summary>
public sealed class OnlinePageIos : OnlinePage
{
    private const string EmailPlaceholder = "Enter your email id";
    private const string PasswordPlaceholder = "Enter your password";

    public OnlinePageIos(AppiumDriver driver) : base(driver)
    {
    }

    public override string OnlineTitle => "Shoppix online";

    public override string? NulinkIcon => "nulink_receipt_icon";

    public override bool TypeField(int index, string text)
    {
        try
        {
            IWebElement? field = null;
            for (var i = 0; i < 20 && field is null; i++)
            {
                var plain = Driver.FindElements(By.XPath("//XCUIElementTypeTextField"));
                var secure = Driver.FindElements(By.XPath("//XCUIElementTypeSecureTextField"));
                field = index == 0 ? plain.FirstOrDefault() : secure.FirstOrDefault() ?? plain.ElementAtOrDefault(1);
                if (field is null)
                {
                    Thread.Sleep(250);
                }
            }

            if (field is null)
            {
                return false;
            }

            field.Click();
            field.Clear();
            if (text.Length > 0)
            {
                field.SendKeys(text);
            }

            return true;
        }
        catch (WebDriverException)
        {
            return false;
        }
    }

    public override (string Email, string Password) FieldValues(OlSnapshot s)
    {
        static string V(RcNode? n, string placeholder) => n is null ? "" : (n.Value.Length > 0 ? n.Value : n.Text) is var v && v == placeholder ? "" : (n.Value.Length > 0 ? n.Value : n.Text);

        var plain = s.Nodes.Where(n => n.Class == "TextField").OrderBy(n => n.Y1).ToList();
        var secure = s.Nodes.FirstOrDefault(n => n.Class == "SecureTextField");
        return (V(plain.ElementAtOrDefault(0), EmailPlaceholder), V(secure ?? plain.ElementAtOrDefault(1), PasswordPlaceholder));
    }

    public override void CloseSheet()
    {
        var s = Read();
        var title = s.Nodes.FirstOrDefault(n => Norm(n.Label).StartsWith("Use the same details", StringComparison.Ordinal));
        var size = Driver.Manage().Window.Size;
        if (title is null || title.Y1 > size.Height / 3)
        {
            base.CloseSheet();
            return;
        }

        // After typing the sheet grows to the full screen: it is dragged down by its handle (SwiftUI ignores W3C drags).
        var top = Math.Max(title.Y1 - 60, 60);
        Driver.ExecuteScript("mobile: dragFromToForDuration", new Dictionary<string, object>
        {
            ["duration"] = 0.2, ["fromX"] = size.Width / 2, ["fromY"] = top, ["toX"] = size.Width / 2, ["toY"] = size.Height - 40,
        });
    }

    public override bool ConnectEnabled(OlSnapshot s) => s.Nodes.Any(n => n.Class == "Button" && Norm(n.Label) == "Connect" && n.Enabled);

    public override RcNode? PasswordEye(OlSnapshot s) =>
        s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Desc.StartsWith("eye", StringComparison.Ordinal));

    public override void Back(OlSnapshot s)
    {
        var back = s.Nodes.FirstOrDefault(n => n.Class == "Button" && (n.Text == "Back" || n.Desc == "chevron.left") && n.Y2 < 160);
        if (back is not null)
        {
            Tap(back);
            return;
        }

        R.Back(s.Raw);
    }

    protected override bool IsHome(ReceiptsSnapshot raw) =>
        raw.Nodes.Any(n => n.Class == "Button" && n.Text == "Menu") && raw.Nodes.Any(n => n.Class == "Button" && n.Text == "Rewards") &&
        raw.Nodes.All(n => !(n.Class == "Button" && n.Text == "Back"));
}
