using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Receipts;

/// <summary>
/// Android: History, details, Online are Jetpack Compose (texts, accessibility labels and bounds); the scanner flow,
/// Home and the bottom tabs have resource ids (probe artifacts/discovery/rc, Android 14.0.0 (1797582205)). The gallery is
/// the system document picker (com.google.android.documentsui), the permission prompt com.android.permissioncontroller.
/// </summary>
public sealed class ReceiptsPageAndroid : ReceiptsPage
{
    private const string P = "com.kantarworldpanel.shoppix:id/";

    private static readonly Dictionary<ScanControl, string> Ids = new()
    {
        [ScanControl.ScannerBack] = P + "camera_preview_back",
        [ScanControl.Shutter] = P + "scanner_camera_button_take_picture",
        [ScanControl.Flash] = P + "menu_action_toggle_flash",
        [ScanControl.Info] = P + "menu_action_info",
        [ScanControl.Done] = P + "menu_action_done",
        [ScanControl.ModeStandard] = P + "scanner_camera_button_standard_mode",
        [ScanControl.ModeLong] = P + "scanner_camera_button_long_mode",
        [ScanControl.ModeA4] = P + "scanner_camera_button_a4_mode",
        [ScanControl.Tooltip] = P + "scanner_camera_tooltip_message",
        [ScanControl.PreviewBack] = P + "gallery_preview_back",
        [ScanControl.PreviewHeader] = P + "tv_header",
        [ScanControl.PreviewMessage] = P + "scanner_preview_remember_message",
        [ScanControl.Additional] = P + "scanner_preview_action_take_additional_photo",
        [ScanControl.Retake] = P + "scanner_preview_action_retake",
        [ScanControl.Finish] = P + "scanner_preview_action_continue",
        [ScanControl.GalleryFinish] = P + "gallery_preview_continue",
        [ScanControl.DialogYes] = P + "dialog_button_positive",
        [ScanControl.DialogCancel] = P + "dialog_button_negative",
        [ScanControl.DontForgetYes] = P + "camera_preview_action_continue",
        [ScanControl.DontForgetNo] = P + "camera_preview_action_back",
        [ScanControl.DontForgetNeverAgain] = P + "camera_preview_action_checkbox",
        [ScanControl.NearlyDoneGo] = P + "scanner_almost_done_close_button",
        [ScanControl.NearlyDoneNeverAgain] = P + "scanner_almost_done_dont_show_checkbox",
        [ScanControl.SurveyNext] = P + "scanner_receipt_survey_action_next",
        [ScanControl.ThanksTitle] = P + "tvThankyou",
        [ScanControl.SeeReceipts] = P + "scanner_receipt_completed_button_see_receipts",
        [ScanControl.New] = P + "scanner_receipt_completed_button_new",
        [ScanControl.ThanksDone] = P + "scanner_receipt_completed_button_done",
        [ScanControl.ThanksEmail] = P + "txtEmail",
        [ScanControl.ThanksCopy] = P + "imgCopy",
        [ScanControl.PermissionAllow] = "com.android.permissioncontroller:id/permission_allow_button",
        // Android 11+: "While using the app".
        [ScanControl.PermissionAllowForeground] = "com.android.permissioncontroller:id/permission_allow_foreground_only_button",
        [ScanControl.PermissionDeny] = "com.android.permissioncontroller:id/permission_deny_button",
        [ScanControl.PermissionDenyForever] = "com.android.permissioncontroller:id/permission_deny_and_dont_ask_again_button",
    };

    private static readonly Dictionary<string, string> TabIds = new()
    {
        ["Home"] = P + "main_button_action_home_layout",
        ["History"] = P + "main_button_action_receipt_layout",
        ["Receipt"] = P + "mainButtonCameraScanner",
        ["Online"] = P + "main_button_action_ereceipt_layout",
        ["Surveys"] = P + "main_button_action_survey_layout",
    };

    public ReceiptsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    private static string A(XElement e, string name) => e.Attribute(name)?.Value ?? "";

    /// <summary>
    /// Android 14.0.0 (1798614205) puts test ids in content-desc instead of the accessibility labels the pages match
    /// (run rg_L_receipts, 31/12/2026: receipt_history_button_info instead of "Info"): the ids are read as those labels.
    /// </summary>
    private static string Label(string desc) => desc switch
    {
        "receipt_history_button_info" => "Info",
        "receipt_history_button_clear_search" => "Clear search",
        _ when desc.StartsWith("receipt_detail_image_", StringComparison.Ordinal) => "Receipt image",
        _ when desc.EndsWith("_button_back", StringComparison.Ordinal) => "Back",
        _ => desc,
    };

    /// <summary>14.0.0 (1798614205) names the image receipt_detail_image_* (no "Receipt image" accessibility id any more):
    /// the parsed node is tapped (run fx1_L_receipts: ClickLabel timed out).</summary>
    public override void TapReceiptImage(ReceiptsSnapshot s)
    {
        if (ReceiptImage(s) is { } image)
        {
            Tap(image);
            return;
        }

        base.TapReceiptImage(s);
    }

    /// <summary>14.0.0 (1798614205): the full screen viewer is receipt_image_viewer_image_receipt (run fx3_L_receipts).</summary>
    protected override bool IsImageFull(ReceiptsSnapshot s) =>
        s.Nodes.Any(n => n.Desc == "receipt_image_viewer_image_receipt") || base.IsImageFull(s);

    protected override List<RcNode> ParseNodes(string source)
    {
        try
        {
            var list = new List<RcNode>();
            foreach (var e in XDocument.Parse(source).Descendants())
            {
                var b = ParseBounds(A(e, "bounds"));
                if (b is null)
                {
                    continue;
                }

                list.Add(new RcNode(Html(A(e, "text")), Label(Html(A(e, "content-desc"))), A(e, "resource-id"), A(e, "class"),
                    b.Value.X1, b.Value.Y1, b.Value.X2, b.Value.Y2, A(e, "clickable") == "true", A(e, "enabled") != "false"));
            }

            return list;
        }
        catch (System.Xml.XmlException)
        {
            return new List<RcNode>();
        }
    }

    public override RcNode? Control(ScanControl control, ReceiptsSnapshot s)
    {
        if (control == ScanControl.PermissionAllow)
        {
            return s.Nodes.FirstOrDefault(n => n.Id == Ids[ScanControl.PermissionAllow]) ??
                   s.Nodes.FirstOrDefault(n => n.Id == Ids[ScanControl.PermissionAllowForeground]);
        }

        if (control == ScanControl.Gallery)
        {
            // Labelled "Navigate up" (bottom-left of the scanner).
            return s.Nodes.FirstOrDefault(n => n.Desc == "Navigate up" && n.Y1 > ScreenHeight() / 2);
        }

        return Ids.TryGetValue(control, out var id) ? s.Nodes.FirstOrDefault(n => n.Id == id) : null;
    }

    // Android 10: DocumentsUI; Android 13+: the system photo picker (Photos / Albums, images only).
    protected override bool IsPicker(ReceiptsSnapshot s) => s.Source.Contains("com.google.android.documentsui", StringComparison.Ordinal) ||
                                                             IsPhotoPicker(s);

    // Android 16 (Realme 7342ffa0, run sanity_v14_1229c): Google Photos picker with "Photos" / "Collections".
    public static bool IsPhotoPicker(ReceiptsSnapshot s) =>
        s.Nodes.Any(n => n.Id.EndsWith(":id/picker_tab_recyclerview", StringComparison.Ordinal)) ||
        (s.Has("Photos") && (s.Has("Albums") || s.Has("Collections")) && s.Nodes.Any(n => n.Desc.StartsWith("Photo taken on ", StringComparison.Ordinal)));

    protected override bool IsPermissionPrompt(ReceiptsSnapshot s) =>
        s.Source.Contains("com.android.permissioncontroller:id/permission_deny_button", StringComparison.Ordinal);

    protected override bool IsHome(List<RcNode> nodes) => nodes.Any(n => n.Id == P + "img_header");

    public override void TapTab(string tab, ReceiptsSnapshot? s = null)
    {
        var node = (s ?? Read()).Nodes.FirstOrDefault(n => n.Id == TabIds[tab]);
        if (node is not null)
        {
            Tap(node);
            return;
        }

        FindClickable(AppiumBy.Id(TabIds[tab]), 8).Click();
    }

    /// <summary>Android: only the first and the last row on screen can be cut by the list edge (then lower than the others).</summary>
    public override bool FullyShown(ReceiptRow row, ReceiptsSnapshot s) =>
        (s.Rows.Count > 2 && row != s.Rows[0] && row != s.Rows[^1]) ||
        row.Node.Height >= s.Rows.Select(r => r.Node.Height).DefaultIfEmpty(0).Max() * 9 / 10;

    protected override RcNode? SearchField(ReceiptsSnapshot s) => s.Nodes.FirstOrDefault(n => n.Class == "android.widget.EditText");

    protected override By SearchLocator => By.XPath("//android.widget.EditText");

    public override RcNode? FindInPicker(string fileName)
    {
        // Recent images lists the newest images first; a file pushed just before is there. The picker opens in the folder
        // it showed last (e.g. Downloads after the PDF check of an earlier run): Recent is opened then.
        var s = WaitFor(x => x.Nodes.Any(n => n.Desc.StartsWith(fileName + ",", StringComparison.Ordinal)) || x.Has("RECENT IMAGES") ||
                             x.Texts.Any(t => t.EndsWith("IN DOWNLOADS", StringComparison.Ordinal)) || IsPhotoPicker(x), 8) ?? Read();
        if (IsPhotoPicker(s))
        {
            // The photo picker shows no file names: the newest photo (the file pushed just before) is the first tile.
            return s.Nodes.Where(n => n.Desc.StartsWith("Photo taken on ", StringComparison.Ordinal)).OrderBy(n => n.Y1).ThenBy(n => n.X1).FirstOrDefault();
        }

        var tile = s.Nodes.FirstOrDefault(n => n.Desc.StartsWith(fileName + ",", StringComparison.Ordinal));
        if (tile is null && !s.Has("RECENT IMAGES"))
        {
            PickerRecent();
            s = WaitFor(x => x.Nodes.Any(n => n.Desc.StartsWith(fileName + ",", StringComparison.Ordinal)), 6) ?? Read();
            tile = s.Nodes.FirstOrDefault(n => n.Desc.StartsWith(fileName + ",", StringComparison.Ordinal));
        }

        return tile;
    }

    /// <summary>Lists the picker's Downloads folder and tells whether <paramref name="fileName"/> is offered there.</summary>
    public override bool DownloadsOffers(string fileName)
    {
        var s = Read();
        if (IsPhotoPicker(s))
        {
            // The photo picker lists images only: no PDF can be offered.
            Console.WriteLine("PDF check: the Android photo picker lists images only");
            return s.Texts.Any(t => t.Contains(fileName, StringComparison.Ordinal));
        }

        if (s.Text("Show roots") is { } roots)
        {
            Tap(roots);
            var drawer = WaitFor(x => x.Has("Downloads"), 5);
            if (drawer?.Text("Downloads") is { } downloads)
            {
                Tap(downloads);
                WaitFor(x => x.Has("IMAGES IN DOWNLOADS") || x.Texts.Any(t => t.EndsWith("IN DOWNLOADS", StringComparison.Ordinal)), 6);
            }
        }

        return Read().Nodes.Any(n => n.Desc.StartsWith(fileName, StringComparison.Ordinal) || n.Text == fileName);
    }

    /// <summary>Back to the picker's Recent list (after <see cref="DownloadsOffers"/>).</summary>
    public override void PickerRecent()
    {
        var s = Read();
        if (s.Text("Show roots") is { } roots)
        {
            Tap(roots);
            var drawer = WaitFor(x => x.Has("Recent") && x.Has("Downloads"), 5);
            var recent = drawer?.Nodes.FirstOrDefault(n => n.Text == "Recent" && n.Id.EndsWith(":id/title", StringComparison.Ordinal));
            if (recent is not null)
            {
                Tap(recent);
                Thread.Sleep(800);
            }
        }
    }

    public override void Click(ScanControl control, ReceiptsSnapshot s)
    {
        if (Ids.TryGetValue(control, out var id))
        {
            FindClickable(AppiumBy.Id(id), 5).Click();
            return;
        }

        TapControl(control, s);
    }

    public override void Back(ReceiptsSnapshot? s = null) => SafeBack();

    // Session id that has waitForIdleTimeout 0 (null: the default 10 s).
    private static string? _noIdleSession;

    /// <summary>
    /// UiAutomator2 waits for the app to be idle (up to 10 s) before every read; History and the camera keep animating, so
    /// reads took 664 ms on average (run rc_and_f4, 760 reads). The Receipts steps wait for their own conditions, so they
    /// read without that wait; <see cref="EndSession"/> puts the default back for other features.
    /// </summary>
    public override void StartSession()
    {
        var id = Driver.SessionId?.ToString();
        if (id is null || id == _noIdleSession)
        {
            return;
        }

        try
        {
            ((OpenQA.Selenium.Appium.Android.AndroidDriver)Driver).SetSetting("waitForIdleTimeout", 0);
            _noIdleSession = id;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"waitForIdleTimeout 0 not set: {ex.Message.Split('\n')[0]}");
        }
    }

    public override void EndSession()
    {
        if (_noIdleSession is null || _noIdleSession != Driver.SessionId?.ToString())
        {
            _noIdleSession = null;
            return;
        }

        try
        {
            ((OpenQA.Selenium.Appium.Android.AndroidDriver)Driver).SetSetting("waitForIdleTimeout", 10000);
        }
        catch
        {
            // the session is gone
        }

        _noIdleSession = null;
    }
}
