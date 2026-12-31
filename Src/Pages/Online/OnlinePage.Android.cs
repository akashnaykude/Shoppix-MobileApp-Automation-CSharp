using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;

namespace Shoppix.MobileApp.Automation.Pages.Online;

/// <summary>
/// Android: the Online screens are Jetpack Compose (texts and bounds, no ids; the enabled state sits on the clickable
/// element around a text). The sign-in sheet has two EditTexts and an eye Button; Terms / Privacy are a WebView.
/// Discovery artifacts/discovery/oa (Redmi) and ob (Galaxy S23).
/// </summary>
public sealed class OnlinePageAndroid : OnlinePage
{
    private const string EditText = "android.widget.EditText";

    public OnlinePageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    public override string OnlineTitle => "Online";

    public override string? NulinkIcon => null;

    /// <summary>The smallest clickable element around <paramref name="text"/> (Compose puts enabled=false on it).</summary>
    private static RcNode? Around(RcNode text, OlSnapshot s) => s.Nodes
        .Where(n => n.Clickable && n.X1 <= text.CenterX && n.X2 >= text.CenterX && n.Y1 <= text.CenterY && n.Y2 >= text.CenterY)
        .OrderBy(n => n.Width * n.Height).FirstOrDefault();

    public override bool TypeField(int index, string text)
    {
        try
        {
            var fields = Driver.FindElements(By.XPath("//" + EditText));
            for (var i = 0; i < 20 && fields.Count <= index; i++)
            {
                Thread.Sleep(250);
                fields = Driver.FindElements(By.XPath("//" + EditText));
            }

            if (fields.Count <= index)
            {
                return false;
            }

            var field = fields[index];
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
        var fields = s.Nodes.Where(n => n.Class == EditText).OrderBy(n => n.Y1).ToList();
        return (fields.ElementAtOrDefault(0)?.Text ?? "", fields.ElementAtOrDefault(1)?.Text ?? "");
    }

    public override bool ConnectEnabled(OlSnapshot s)
    {
        var text = s.Nodes.LastOrDefault(n => Norm(n.Text) == "Connect");
        return text is not null && (Around(text, s)?.Enabled ?? false);
    }

    public override RcNode? PasswordEye(OlSnapshot s)
    {
        var password = s.Nodes.Where(n => n.Class == EditText).OrderBy(n => n.Y1).Skip(1).FirstOrDefault();
        return password is null
            ? null
            : s.Nodes.FirstOrDefault(n => n.Class == "android.widget.Button" && n.CenterY > password.Y1 && n.CenterY < password.Y2 && n.X1 > password.CenterX);
    }

    public override void Back(OlSnapshot s)
    {
        var back = s.Nodes.FirstOrDefault(n => n.Desc == "Back" && n.Y2 < ScreenTop(s));
        if (back is not null)
        {
            Tap(back);
            return;
        }

        SafeBack();
    }

    private int ScreenTop(OlSnapshot s) => Driver.Manage().Window.Size.Height / 6;

    protected override bool IsHome(ReceiptsSnapshot raw) =>
        raw.Nodes.Any(n => n.Id.EndsWith("id/img_header", StringComparison.Ordinal)) && raw.Nodes.All(n => n.Desc != "Back");
}
