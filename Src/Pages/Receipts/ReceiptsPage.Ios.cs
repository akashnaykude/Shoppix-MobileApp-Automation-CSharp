using System.Text.RegularExpressions;
using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Core;

namespace Shoppix.MobileApp.Automation.Pages.Receipts;

/// <summary>
/// iOS (discovery 19/12/2026 on BrowserStack iPhone 17 / iOS 26, Shoppix 13.0.0 (261209114313); Docs/Receipts/discovery_ios.md,
/// artifacts/discovery/ri). Every element has its text in its label; many share the name "receiptHistory.screen". History
/// rows are buttons labelled "&lt;store&gt;, &lt;date&gt;, &lt;total&gt;, +N tokens" with a type icon (paper_receipt_icon,
/// digital_receipt_icon, forward_email_receipt_icon, Passive_receipt_icon); the selected chip is 34 pt high (others 22).
/// The source leaves out visible/accessible/index/traits (unused here, and "visible" is false for some texts on screen,
/// e.g. "No Results Found!"); History rows are kept by the list frame.
/// </summary>
public sealed class ReceiptsPageIos : ReceiptsPage
{
    private const string ExcludedAttributes = "visible,accessible,index,traits";

    private static readonly Dictionary<ScanControl, string[]> Labels = new()
    {
        [ScanControl.ScannerBack] = new[] { "backArrowWhite" },
        [ScanControl.Shutter] = new[] { "takePhoto" },
        [ScanControl.Gallery] = new[] { "Gallery" },
        [ScanControl.Info] = new[] { "infoIcon" },
        [ScanControl.Done] = new[] { "DONE", "Done" },
        [ScanControl.ModeStandard] = new[] { "Standard" },
        [ScanControl.ModeLong] = new[] { "Long" },
        [ScanControl.ModeA4] = new[] { "A4" },
        [ScanControl.PreviewBack] = new[] { "backArrow" },
        [ScanControl.Additional] = new[] { "Additional photo needed?" },
        [ScanControl.Retake] = new[] { "Retake" },
        [ScanControl.Finish] = new[] { "Finish" },
        [ScanControl.GalleryFinish] = new[] { "Finish" },
        [ScanControl.DialogYes] = new[] { "Yes" },
        [ScanControl.DialogCancel] = new[] { "Cancel" },
        [ScanControl.DontForgetYes] = new[] { "Yes, it does" },
        [ScanControl.DontForgetNo] = new[] { "No, go back" },
        [ScanControl.DontForgetNeverAgain] = new[] { "checkbox" },
        [ScanControl.NearlyDoneGo] = new[] { "Let's go", "Let’s go" },
        [ScanControl.SurveyNext] = new[] { "Next" },
        [ScanControl.ThanksTitle] = new[] { "Thanks for your receipt!" },
        [ScanControl.SeeReceipts] = new[] { "See receipts" },
        [ScanControl.New] = new[] { "New" },
        [ScanControl.ThanksDone] = new[] { "Done" },
        [ScanControl.ThanksCopy] = new[] { "copy" },
        [ScanControl.PermissionAllow] = new[] { "Allow", "OK" },
        [ScanControl.PermissionDeny] = new[] { "Don’t Allow", "Don't Allow" },
    };

    private static readonly string[] RowIcons =
        { "paper_receipt_icon", "digital_receipt_icon", "forward_email_receipt_icon", "Passive_receipt_icon", "nulink_receipt_icon" };

    public ReceiptsPageIos(AppiumDriver driver) : base(driver)
    {
    }

    private static string A(XElement e, string name) => e.Attribute(name)?.Value ?? "";

    private static int I(XElement e, string name) => int.TryParse(A(e, name), out var v) ? v : 0;

    protected override string ReadSource()
    {
        IosSourceMode.Lean(Driver, ExcludedAttributes);
        try
        {
            return Driver.PageSource ?? "";
        }
        catch
        {
            return "";
        }
    }

    protected override List<RcNode> ParseNodes(string source)
    {
        try
        {
            var list = new List<RcNode>();
            foreach (var e in XDocument.Parse(source).Descendants())
            {
                var (x, y, w, h) = (I(e, "x"), I(e, "y"), I(e, "width"), I(e, "height"));
                // Off-screen nodes are kept (a scrolled details page still has its header texts); rows are cut to the list.
                if (w <= 0 || h <= 0)
                {
                    continue;
                }

                var type = e.Name.LocalName.Replace("XCUIElementType", "");
                var label = Html(A(e, "label"));
                if (label.Length == 0 && type is "TextField" or "SearchField")
                {
                    label = Html(A(e, "value"));
                }

                list.Add(new RcNode(label, Html(A(e, "name")), A(e, "name"), type, x, y, x + w, y + h,
                    type is "Button" or "Cell", A(e, "enabled") != "false") { Value = Html(A(e, "value")) });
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
        switch (control)
        {
            case ScanControl.PreviewHeader:
                return s.Nodes.FirstOrDefault(n => n.Class == "StaticText" && Regex.IsMatch(n.Text, @"^(Page|Photo) \d of \d$"));
            case ScanControl.ThanksEmail:
                return s.Nodes.FirstOrDefault(n => ForwardAddress.IsMatch(n.Text));
            case ScanControl.Flash:
                return s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Desc.Contains("lash", StringComparison.Ordinal));
            case ScanControl.Tooltip:
                var tip = s.Nodes.FirstOrDefault(n => n.Desc == "toolTip");
                return tip is null ? null : s.Nodes.FirstOrDefault(n => n.Class == "StaticText" && n.CenterY > tip.Y1 && n.CenterY < tip.Y2);
            case ScanControl.PreviewMessage:
                return s.Nodes.FirstOrDefault(n => n.Class == "StaticText" &&
                                                   (n.Text.StartsWith("For receipts of more than one page", StringComparison.Ordinal) ||
                                                    n.Text.StartsWith("You have reached the limit", StringComparison.Ordinal)));
        }

        if (!Labels.TryGetValue(control, out var labels))
        {
            return null;
        }

        // Buttons first (a button's text is also a StaticText inside it).
        return s.Nodes.FirstOrDefault(n => n.Class == "Button" && (labels.Contains(n.Text) || labels.Contains(n.Desc))) ??
               s.Nodes.FirstOrDefault(n => labels.Contains(n.Text) || labels.Contains(n.Desc));
    }

    protected override bool IsPicker(ReceiptsSnapshot s) =>
        s.Nodes.Any(n => n.Desc == "photosView_content_scroll_view") || (s.Has("Photos") && s.Has("Collections") && s.Has("Cancel"));

    protected override bool IsPermissionPrompt(ReceiptsSnapshot s) =>
        s.Texts.Any(t => t.Contains("like to access the Camera", StringComparison.OrdinalIgnoreCase));

    protected override bool IsHome(List<RcNode> nodes) =>
        nodes.Any(n => n.Class == "Button" && (n.Text == "Notifications" || n.Desc is "Notifications" or "bell.fill") && n.Y2 < 200);

    protected override bool IsImageFull(ReceiptsSnapshot s) =>
        s.Nodes.Any(n => n.Desc == "Shoppix.SingleReceiptPreviewView" || (n.Class == "Button" && n.Desc == "iconX"));

    public override RcNode? ReceiptImage(ReceiptsSnapshot s) =>
        s.Nodes.Where(n => n.Class == "Image" && n.Text == "Receipt image preview").OrderByDescending(n => n.Height).FirstOrDefault();

    public override void TapReceiptImage(ReceiptsSnapshot s)
    {
        var image = ReceiptImage(s);
        if (image is not null)
        {
            // The part of the image on screen.
            TapXy(image.CenterX, (Math.Max(image.Y1, 120) + Math.Min(image.Y2, ScreenHeight() - 120)) / 2);
        }
    }

    public override string? HomeBalance(ReceiptsSnapshot s)
    {
        foreach (var t in s.Texts)
        {
            var m = Regex.Match(t, @"got ([\d,]+) tokens");
            if (m.Success)
            {
                return m.Groups[1].Value.Replace(",", "");
            }
        }

        return null;
    }

    public override string FlashState(RcNode flash)
    {
        var now = Control(ScanControl.Flash, Read());
        return now?.Desc ?? "";
    }

    public override RcNode? HistoryBackArrow(ReceiptsSnapshot s) =>
        s.Nodes.FirstOrDefault(n => n.Class == "Button" && (n.Text == "Back" || n.Desc == "chevron.left") && n.Y2 < 200);

    public override RcNode? DateFilterIcon(ReceiptsSnapshot s) => s.Nodes.FirstOrDefault(n => n.Text == "filter-icon");

    public override RcNode? PopupReset(ReceiptsSnapshot popup) => popup.Nodes.FirstOrDefault(n => n.Desc == "date_filter_reset_icon");

    public override List<string> SelectedChips(ReceiptsSnapshot s) =>
        Chips.Where(c => s.Nodes.Any(n => n.Class == "Button" && n.Text == c && n.Height >= 30 && n.Y2 < ListTop(s))).ToList();

    /// <summary>The receipts list (the tall scroll view; the chips are a short one).</summary>
    private static RcNode? List(ReceiptsSnapshot s) =>
        s.Nodes.Where(n => n.Class == "ScrollView" && n.Height > 150).OrderByDescending(n => n.Height).FirstOrDefault();

    public override int FullRowHeight => 60;

    // iOS gives a row its whole frame even when the list clips it.
    public override bool FullyShown(ReceiptRow row, ReceiptsSnapshot s) =>
        List(s) is not { } list || (row.Node.Y1 >= list.Y1 - 2 && row.Node.Y2 <= list.Y2 + 2);

    // The list can reach under the tab bar (run fx3_I_receipts: a drag from y 849 hit the Receipt tab and opened the camera):
    // the list bottom is above the tab bar.
    public override int ListBottom(ReceiptsSnapshot s)
    {
        var bottom = (List(s)?.Y2 ?? ScreenHeight() - 110) - 5;
        var bar = s.Nodes.Where(n => n.Class == "TabBar" || (n.Class == "Button" && n.Text is "Home" or "History" && n.Y1 > ScreenHeight() * 3 / 4))
            .Select(n => n.Y1).DefaultIfEmpty(int.MaxValue).Min();
        return bar == int.MaxValue ? bottom : Math.Min(bottom, bar - 15);
    }

    protected override List<ReceiptRow> ParseRows(ReceiptsSnapshot s)
    {
        var list = List(s);
        var top = list?.Y1 ?? ListTop(s);
        var bottom = list?.Y2 ?? ListBottom(s);
        var rows = new List<ReceiptRow>();
        foreach (var card in s.Nodes.Where(n => n.Class == "Button" && n.Width > 300 && n.Text.Contains(", ", StringComparison.Ordinal) &&
                                                n.CenterY > top && n.CenterY < bottom).OrderBy(n => n.Y1))
        {
            var inside = s.Nodes.Where(n => n != card && n.X1 >= card.X1 && n.X2 <= card.X2 && n.CenterY >= card.Y1 && n.CenterY <= card.Y2).ToList();
            var texts = inside.Where(n => n.Class == "StaticText" && n.Text.Length > 0).OrderBy(n => n.Y1).ThenBy(n => n.X1).Select(n => n.Text).ToList();
            if (texts.Count == 0)
            {
                continue;
            }

            rows.Add(MakeRow(texts, card) with { Icon = inside.FirstOrDefault(n => RowIcons.Contains(n.Desc))?.Desc });
        }

        return rows;
    }

    public override void TapTab(string tab, ReceiptsSnapshot? s = null)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var node = (s ?? Read()).Nodes.LastOrDefault(n => n.Class == "Button" && n.Text == tab && n.Y1 > ScreenHeight() * 3 / 4);
            if (node is not null)
            {
                Tap(node);
                return;
            }

            // 13.1.0 tab buttons may carry a test id as name and the tab name only as label (run fx1_I_receipts: not found).
            var byLabel = Driver.FindElements(new ByIosNSPredicate($"type == 'XCUIElementTypeButton' AND (label == '{tab}' OR name == '{tab}')"))
                .Where(e => e.Displayed && e.Location.Y > ScreenHeight() * 3 / 4).ToList();
            if (byLabel.Count > 0)
            {
                byLabel[^1].Click();
                return;
            }

            // A screen without the tab bar (e.g. the History date filter) is left with its back button first.
            var back = Driver.FindElements(new ByIosNSPredicate("type == 'XCUIElementTypeButton' AND (label == 'Back' OR name == 'chevron.left')"));
            if (back.Count == 0)
            {
                break;
            }

            back[0].Click();
            Thread.Sleep(600);
            s = null;
        }

        try
        {
            FindClickable(AppiumBy.AccessibilityId(tab), 8).Click();
        }
        catch (WebDriverTimeoutException)
        {
            throw new InvalidOperationException($"The \"{tab}\" tab is not shown (evidence {SaveEvidence("no_tab_" + tab)})");
        }
    }

    protected override RcNode? SearchField(ReceiptsSnapshot s) => s.Nodes.FirstOrDefault(n => n.Class is "TextField" or "SearchField");

    protected override By SearchLocator => By.XPath("//XCUIElementTypeTextField");

    /// <summary>The photo picker lists the newest photo first (the run's receipt image is uploaded at session start).</summary>
    public override RcNode? FindInPicker(string fileName)
    {
        var s = WaitFor(x => x.Nodes.Any(n => n.Text.StartsWith("Photo, ", StringComparison.Ordinal)), 8) ?? Read();
        return s.Nodes.Where(n => n.Text.StartsWith("Photo, ", StringComparison.Ordinal)).OrderBy(n => n.Y1).ThenBy(n => n.X1).FirstOrDefault();
    }

    public override bool DownloadsOffers(string fileName) => false;

    public override void PickerRecent()
    {
    }

    public override void Back(ReceiptsSnapshot? s = null)
    {
        s ??= Read();
        if (IsPicker(s) && s.Text("Cancel") is { } cancel)
        {
            Tap(cancel);
            return;
        }

        // The full screen image is a modal over the details: its close button first.
        var back = s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Desc == "iconX") ?? s.Nodes.FirstOrDefault(n => n.Class == "Button" && n.Y2 < 200 &&
                                               (n.Desc is "chevron.left" or "backArrowWhite" or "backArrow" or "iconX" || n.Text == "Back"));
        if (back is not null)
        {
            Tap(back);
            return;
        }

        IosTapNavBack();
    }

    public override void EndSession() => IosSourceMode.Full(Driver);
}
