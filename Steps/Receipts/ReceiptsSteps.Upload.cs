using System.Text.RegularExpressions;
using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Receipts;

/// <summary>Receipt tab: scanner, photos, gallery, checks before upload, trip survey, Thanks, permission and Online.</summary>
public sealed partial class ReceiptsSteps
{
    private string? _jpg;
    private string? _pdf;
    private int? _pendingBefore;
    private string? _orientation;

    private ReceiptsSnapshot Scanner(string what = "The scanner") =>
        Current.Screen == ReceiptScreen.Scanner ? Current : Wait(what, 10, ReceiptScreen.Scanner);

    private string? ControlText(ScanControl control, ReceiptsSnapshot s) => R.Control(control, s)?.Text;

    // ---------- Scanner ----------

    [Then("^the scanner should show \"Standard\", \"Long\", \"A4\", the shutter, \"Gallery\", \"Flash\" and \"Info\"$")]
    public void ThenScannerControls()
    {
        var s = Scanner();
        var missing = new[] { ScanControl.ModeStandard, ScanControl.ModeLong, ScanControl.ModeA4, ScanControl.Shutter, ScanControl.Gallery,
            ScanControl.Flash, ScanControl.Info }.Where(c => R.Control(c, s) is null).ToList();
        Check(missing.Count == 0, () => $"The scanner lacks {string.Join(", ", missing)} (evidence {Evidence("scanner_controls")})");
        Check(ControlText(ScanControl.ModeStandard, s) == "Standard" && ControlText(ScanControl.ModeLong, s) == "Long" &&
              ControlText(ScanControl.ModeA4, s) == "A4", () => $"Mode names differ (evidence {Evidence("scanner_modes")})");
    }

    [When("^user picks the \"(Standard|Long|A4)\" mode$")]
    public void WhenPicksMode(string mode)
    {
        var s = Scanner();
        var before = ControlText(ScanControl.Tooltip, s);
        var control = mode switch { "Long" => ScanControl.ModeLong, "A4" => ScanControl.ModeA4, _ => ScanControl.ModeStandard };
        R.TapControl(control, s);
        _current = R.WaitFor(x => ControlText(ScanControl.Tooltip, x) != before, 3);
        if (_current is null && before is not null && mode == "Long")
        {
            // The tap went in while the scanner was still setting up (e.g. the tilt message appearing): once more.
            Console.WriteLine($"Mode {mode} tapped again (the tip did not change)");
            R.TapControl(control, R.Read());
            _current = R.WaitFor(x => ControlText(ScanControl.Tooltip, x) != before, 3);
        }

        _current ??= R.Read();
    }

    [Then("^the \"(Standard|Long|A4)\" tip should be \"(.*)\"$")]
    public void ThenTip(string mode, string tip)
    {
        var shown = ControlText(ScanControl.Tooltip, Scanner());
        Check(shown?.TrimEnd('.') == tip.TrimEnd('.'), () => $"{mode} tip \"{shown}\", expected \"{tip}\" (evidence {Evidence("tip_" + mode)})");
    }

    [When("^user taps Flash (\\d+) times$")]
    public void WhenTapsFlash(int times)
    {
        var s = Scanner();
        var flash = R.Control(ScanControl.Flash, s);
        Require(flash is not null, () => $"The scanner has no Flash (evidence {Evidence("no_flash")})");
        var prints = new List<string> { R.FlashState(flash!) };
        for (var i = 0; i < times; i++)
        {
            R.Click(ScanControl.Flash, R.Read());
            Thread.Sleep(500);
            prints.Add(R.FlashState(flash!));
        }

        _scenarioPrints = prints;
    }

    private List<string>? _scenarioPrints;

    [Then("^the flash icon should change at every tap and be back to the first one after (\\d+) taps$")]
    public void ThenFlashCycles(int taps)
    {
        var p = _scenarioPrints!;
        for (var i = 1; i < p.Count; i++)
        {
            var at = i;
            Check(p[at] != p[at - 1], () => $"The flash icon did not change at tap {at} (evidence {Evidence("flash_" + at)})");
        }

        Check(p[taps] == p[0], () => $"The flash icon is not back to the first one after {taps} taps (evidence {Evidence("flash_cycle")})");
    }

    [When("^user taps Info on the scanner$")]
    public void WhenTapsInfo()
    {
        R.TapControl(ScanControl.Info, Scanner());
        _current = R.WaitFor(x => x.Screen != ReceiptScreen.Scanner, 8) ?? R.Read();
    }

    [Then("^the camera tips \"Get the perfect shot\" should show \"([^\"]*)\", \"([^\"]*)\", \"([^\"]*)\", \"([^\"]*)\" and \"([^\"]*)\"$")]
    public void ThenCameraTips(string a, string b, string c, string d, string e)
    {
        var s = Wait("The camera tips", 8, ReceiptScreen.CameraTips);
        var missing = new[] { "Get the perfect shot", a, b, c, d, e }.Where(t => !s.Has(t)).ToList();
        Check(missing.Count == 0, () => $"The camera tips lack {string.Join(", ", missing)} (evidence {Evidence("tips")})");
    }

    [Then("^the scanner should be shown$")]
    public void ThenScannerShown() => Wait("The scanner", 10, ReceiptScreen.Scanner);

    [When("^user rotates the device to landscape$")]
    public void WhenRotates() => _orientation = StepHelpers.RotateToLandscape();

    [Then("^the scanner should still be shown in portrait$")]
    public void ThenStillPortrait()
    {
        var s = R.WaitFor(x => x.Screen == ReceiptScreen.Scanner, 6);
        Console.WriteLine($"Orientation after the rotation request: {_orientation}");
        Check(s is not null, () => $"The scanner is not shown after the rotation (evidence {Evidence("rotated")})");
        Check(_orientation is null || !_orientation.Equals("Landscape", StringComparison.OrdinalIgnoreCase),
            () => $"The scanner turned to landscape (evidence {Evidence("landscape")})");
        StepHelpers.RotateToPortrait();
    }

    // ---------- Photos and preview ----------

    [When("^user snaps a photo$")]
    public void WhenSnaps()
    {
        // A device that is not flat (the BrowserStack phones stand upright) takes no photo: iOS disables the shutter,
        // Android ignores it. Checked before the camera image injection (on Android BrowserStack the app closed on the
        // shutter with an injected image, runs rc_abs_s2 / s3).
        var s = R.WaitFor(x => x.Screen == ReceiptScreen.Scanner && Tilted(x), 1.5) ?? Scanner();
        if (Tilted(s))
        {
            ScenarioEvidence.AttachScreen("Device not flat: no photo can be taken");
            Assert.Ignore("This device is not held flat (BrowserStack phones stand upright): the scanner asks to keep it flat and " +
                          "takes no photo. Covered by the Tilt scenario; the upload is covered by the gallery scenario.");
        }

        ReceiptFiles.InjectCameraImage();
        R.TapControl(ScanControl.Shutter, s);
        var preview = R.WaitFor(x => x.Screen == ReceiptScreen.Preview || (x.Screen == ReceiptScreen.Unknown && !x.Source.Contains(TestHost.AppPackage, StringComparison.Ordinal)), 30);
        if (preview is { Screen: ReceiptScreen.Unknown })
        {
            ScenarioEvidence.AttachScreen("Result: Shoppix closed after the shutter");
            Require(false, () => $"Shoppix closed when the photo was taken (shutter; BrowserStack camera image injection: {!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BS_CAMERA_MEDIA"))}) (evidence {Evidence("app_closed_on_shutter")})");
        }

        Require(preview is not null, () => $"The photo preview was not shown (evidence {Evidence("The_photo_preview")})");
        _current = preview;
    }

    /// <summary>The scanner's tilt message is shown (Android: one text with "Please try again").</summary>
    private static bool Tilted(ReceiptsSnapshot s) => s.Texts.Any(t => t.Contains(TiltText, StringComparison.Ordinal));
    private const string TiltText = "You need to keep your device flat to take a clear picture";

    [Given("^the device is not held flat$")]
    public void GivenNotFlat()
    {
        var s = R.WaitFor(Tilted, 4);
        if (s is null)
        {
            Assert.Ignore("The device lies flat: the scanner shows no tilt message here (BrowserStack iPhone / an emulator with a tilted accelerometer show it)");
        }

        _current = s;
    }

    [Then("^the scanner should show \"([^\"]*)\" and \"([^\"]*)\"$")]
    public void ThenScannerShows(string a, string b)
    {
        var s = Scanner();
        ScenarioEvidence.AttachScreen("Result: scanner on a device that is not flat");
        Check(s.Texts.Any(t => t.Contains(a, StringComparison.Ordinal)) && Tilted(s), () => $"The scanner does not show \"{a}\" / \"{b}\" (evidence {Evidence("tilt_text")})");
    }

    [Then("^the shutter should be disabled$")]
    public void ThenShutterDisabled()
    {
        var shutter = R.Control(ScanControl.Shutter, Current);
        if (TestHost.Platform == MobilePlatform.Android)
        {
            // Android keeps the shutter enabled; the next steps check that it takes no photo.
            Console.WriteLine($"Android: shutter enabled={shutter?.Enabled} (no photo is checked next)");
            return;
        }

        Check(shutter is not null && !shutter.Enabled, () => $"The shutter is enabled on a device that is not flat (evidence {Evidence("shutter_enabled")})");
    }

    [When("^user taps the shutter$")]
    public void WhenTapsShutter() => R.TapControl(ScanControl.Shutter, Current);

    [Then("^the scanner should still be shown without a photo$")]
    public void ThenNoPhoto()
    {
        var preview = R.WaitFor(x => x.Screen == ReceiptScreen.Preview, 3);
        Check(preview is null && R.Read().Screen == ReceiptScreen.Scanner, () => $"A photo was taken on a device that is not flat (evidence {Evidence("tilt_photo")})");
    }

    private ReceiptsSnapshot Preview(string header)
    {
        // iOS names a gallery image "Photo 1 of 1".
        var s = R.WaitFor(x => x.Screen == ReceiptScreen.Preview && ControlText(ScanControl.PreviewHeader, x)?.Replace("Photo ", "Page ") == header, 10);
        Check(s is not null, () => $"The preview does not show \"{header}\" (shows \"{ControlText(ScanControl.PreviewHeader, R.Read())}\"; evidence {Evidence("preview_header")})");
        return _current = s ?? R.Read();
    }

    [Then("^the preview should show \"(Page \\d of \\d)\"$")]
    public void ThenPreviewHeader(string header) => Preview(header);

    [Then("^the preview should show \"(Page \\d of \\d)\" and \"(.*)\"$")]
    public void ThenPreviewHeaderMessage(string header, string message)
    {
        var s = Preview(header);
        var shown = ControlText(ScanControl.PreviewMessage, s);
        Check(shown == message, () => $"Preview message \"{shown}\", expected \"{message}\" (evidence {Evidence("preview_message")})");
    }

    [Then("^the preview should offer \"Additional photo needed\\?\", \"Retake\" and \"Finish\"$")]
    public void ThenPreviewButtons()
    {
        var s = Current;
        Check(ControlText(ScanControl.Additional, s) == "Additional photo needed?" && ControlText(ScanControl.Retake, s) == "Retake" &&
              ControlText(ScanControl.Finish, s) == "Finish", () => $"Preview buttons differ (evidence {Evidence("preview_buttons")})");
        Check(R.Control(ScanControl.Additional, s)?.Enabled == true, () => $"\"Additional photo needed?\" is disabled on page 1 (evidence {Evidence("additional_disabled")})");
    }

    [When("^user adds (\\d+) more photos?$")]
    public void WhenAddsPhotos(int count)
    {
        for (var i = 0; i < count; i++)
        {
            var s = Wait("The photo preview", 8, ReceiptScreen.Preview);
            R.TapControl(ScanControl.Additional, s);
            R.TapControl(ScanControl.Shutter, Wait("The scanner", 8, ReceiptScreen.Scanner));
            var header = $"Page {i + 2} of {i + 2}";
            Require(R.WaitFor(x => x.Screen == ReceiptScreen.Preview && ControlText(ScanControl.PreviewHeader, x) == header, 30) is not null,
                () => $"The preview did not show \"{header}\" (evidence {Evidence("add_photo")})");
        }

        _current = R.Read();
    }

    [Then("^\"Additional photo needed\\?\" should be disabled$")]
    public void ThenAdditionalDisabled()
    {
        var node = R.Control(ScanControl.Additional, Current);
        Check(node is not null && !node.Enabled, () => $"\"Additional photo needed?\" is not disabled at the limit (evidence {Evidence("additional_enabled")})");
    }

    [When("^user retakes the photo$")]
    public void WhenRetakes()
    {
        R.TapControl(ScanControl.Retake, Wait("The photo preview", 8, ReceiptScreen.Preview));
        R.TapControl(ScanControl.Shutter, Wait("The scanner", 8, ReceiptScreen.Scanner));
        Wait("The photo preview", 30, ReceiptScreen.Preview);
    }

    [When("^user taps back on the preview$")]
    public void WhenBackOnPreview()
    {
        R.TapControl(ScanControl.PreviewBack, Wait("The photo preview", 8, ReceiptScreen.Preview));
        _current = R.WaitFor(x => x.Screen != ReceiptScreen.Preview, 6) ?? R.Read();
    }

    [Then("^the dialog \"Retake\" should ask \"(.*)\" with \"Yes\" and \"Cancel\"$")]
    public void ThenRetakeDialog(string message)
    {
        var s = Wait("The Retake dialog", 6, ReceiptScreen.RetakeDialog);
        Check(s.Has("Retake") && s.Has(message) && ControlText(ScanControl.DialogYes, s) == "Yes" && ControlText(ScanControl.DialogCancel, s) == "Cancel",
            () => $"The Retake dialog differs (evidence {Evidence("retake_dialog")})");
    }

    [When("^user taps \"(Yes|Cancel)\" on the dialog$")]
    public void WhenDialog(string button)
    {
        var s = R.WaitFor(x => x.Screen == ReceiptScreen.RetakeDialog, 6) ?? R.Read();
        R.TapControl(button == "Yes" ? ScanControl.DialogYes : ScanControl.DialogCancel, s);
        _current = R.WaitFor(x => x.Screen != ReceiptScreen.RetakeDialog, 6) ?? R.Read();
    }

    [Then("^the scanner should be shown without photos$")]
    public void ThenScannerEmpty()
    {
        var s = Wait("The scanner", 8, ReceiptScreen.Scanner);
        Check(R.Control(ScanControl.Done, s) is null, () => $"The scanner still has DONE (photos kept) (evidence {Evidence("photos_kept")})");
    }

    // ---------- Checks, survey and Thanks ----------

    [When("^user taps \"Finish\" on the preview$")]
    public void WhenFinish()
    {
        var s = Wait("The photo preview", 8, ReceiptScreen.Preview);
        Require(R.TapControl(ScanControl.Finish, s) || R.TapControl(ScanControl.GalleryFinish, s),
            () => $"The preview has no Finish (evidence {Evidence("no_finish")})");
        Wait("The checks before the upload", 10, ReceiptScreen.DontForget, ReceiptScreen.NearlyDone, ReceiptScreen.Survey);
    }

    [Then("^\"Don't forget!\" should list \"([^\"]*)\", \"([^\"]*)\", \"([^\"]*)\" and \"([^\"]*)\" when it is shown$")]
    public void ThenDontForget(string a, string b, string c, string d)
    {
        var s = Current;
        if (s.Screen != ReceiptScreen.DontForget)
        {
            // Turned off with "Don't show me this again" on this device earlier.
            Console.WriteLine("\"Don't forget!\" was not shown (turned off earlier on this device)");
            return;
        }

        // Android: one text per line; iOS: the list and the question are one text.
        var all = string.Join("\n", s.Texts);
        var missing = new[] { "Don't forget!", "- " + a, "- " + b, "- " + c, "- " + d, "Does it show all of this?", "No, go back", "Yes, it does" }
            .Where(t => !s.Has(t) && !all.Contains(t, StringComparison.Ordinal)).ToList();
        Check(missing.Count == 0, () => $"\"Don't forget!\" lacks {string.Join(", ", missing)} (evidence {Evidence("dont_forget")})");
    }

    [When("^user confirms the receipt shows all of it$")]
    public void WhenConfirms()
    {
        var s = R.WaitForAny(10, ReceiptScreen.DontForget, ReceiptScreen.NearlyDone, ReceiptScreen.Survey) ?? R.Read();
        if (s.Screen == ReceiptScreen.DontForget)
        {
            R.TapControl(ScanControl.DontForgetYes, s);
            s = Wait("The trip survey", 10, ReceiptScreen.NearlyDone, ReceiptScreen.Survey);
        }

        if (s.Screen == ReceiptScreen.NearlyDone)
        {
            Check(s.Has("Nearly done") && s.HasStarting("Lastly, before uploading, please share a few more details to get tokens for this receipt"),
                () => $"\"Nearly done\" texts differ (evidence {Evidence("nearly_done")})");
            R.TapControl(ScanControl.NearlyDoneGo, s);
        }

        Wait("The trip survey", 10, ReceiptScreen.Survey);
    }

    [Then("^the trip survey should ask \"Who paid for this trip\\?\" with \"Me\" and the recommend scale 0 to 10$")]
    public void ThenSurvey()
    {
        // The answers load a moment after the survey (iOS: "In progress" spinner and no "Me" yet, runs rr4/fx1_I_sanity);
        // a lost "Let's go" tap leaves "Nearly done" on top: tapped again.
        var s = R.WaitFor(x => x.Has("Me"), 8) ?? R.Read();
        if (!s.Has("Me") && s.Has("Let's go") && R.TapControl(ScanControl.NearlyDoneGo, s))
        {
            s = R.WaitFor(x => x.Has("Me"), 8) ?? R.Read();
        }

        _current = s;
        var texts = TestHost.Platform == MobilePlatform.Ios
            ? new[] { "Who paid for this trip?", "Me", "Not at all Likely", "Extremely Likely" }
            : new[] { "Who paid for this trip?", "Choose one:", "Me", "Not at all Likely", "Extremely Likely" };
        var missing = texts
            .Concat(Enumerable.Range(0, 11).Select(i => i.ToString())).Where(t => !s.Has(t)).ToList();
        Check(missing.Count == 0, () => $"The trip survey lacks {string.Join(", ", missing)} (evidence {Evidence("survey")})");
        Check(s.HasStarting("Based on this trip, how likely is it you would recommend this store"),
            () => $"The trip survey has no recommend question (evidence {Evidence("survey_question")})");
    }

    private bool NextEnabled() => R.Control(ScanControl.SurveyNext, R.Read())?.Enabled == true;

    [Then("^\"Next\" should stay disabled until who paid and a score are both picked$")]
    public void ThenNextDisabled()
    {
        Check(!NextEnabled(), () => $"Next is enabled with nothing answered (evidence {Evidence("next_empty")})");
        R.TapChoice("Me", Current);
        Check(!NextEnabled(), () => $"Next is enabled with only who paid (evidence {Evidence("next_who")})");
        R.TapText("8", R.Read());
        Check(NextEnabled(), () => $"Next is disabled with both answered (evidence {Evidence("next_both")})");
    }

    [When("^user answers the trip survey$")]
    public void WhenAnswersSurvey()
    {
        var s = Wait("The trip survey", 10, ReceiptScreen.Survey);
        for (var attempt = 0; attempt < 2 && !NextEnabled(); attempt++)
        {
            // Who paid (radio, else its text on the second try) and a score.
            if (attempt == 0)
            {
                R.TapChoice("Me", s);
            }
            else
            {
                R.TapText("Me", R.Read());
            }

            R.TapText("8", R.Read());
            R.WaitFor(x => R.Control(ScanControl.SurveyNext, x)?.Enabled == true, 3);
        }

        R.TapControl(ScanControl.SurveyNext, R.Read());
        if (R.WaitFor(x => x.Screen == ReceiptScreen.Thanks, 10) is null && R.Read() is { Screen: ReceiptScreen.Survey } again)
        {
            Console.WriteLine("Next tapped again (the first tap did nothing)");
            R.TapControl(ScanControl.SurveyNext, again);
        }

        Wait("Thanks for your receipt", 30, ReceiptScreen.Thanks);
    }

    [Then("^\"Thanks for your receipt!\" should show \"([^\"]*)\", \"See receipts\", \"New\", \"Done\" and the account's forward address$")]
    public void ThenThanks(string pending)
    {
        var s = Wait("Thanks for your receipt", 10, ReceiptScreen.Thanks);
        ScenarioEvidence.AttachScreen("Result: Thanks for your receipt");
        Check(ControlText(ScanControl.ThanksTitle, s) == "Thanks for your receipt!", () => $"Thanks title differs (evidence {Evidence("thanks_title")})");
        Check(s.HasStarting(pending), () => $"Thanks has no \"{pending}...\" (evidence {Evidence("thanks_text")})");
        Check(ControlText(ScanControl.SeeReceipts, s) == "See receipts" && ControlText(ScanControl.New, s) == "New" &&
              ControlText(ScanControl.ThanksDone, s) == "Done", () => $"Thanks buttons differ (evidence {Evidence("thanks_buttons")})");
        var address = ControlText(ScanControl.ThanksEmail, s);
        Check(address is not null && ReceiptsPage.ForwardAddress.IsMatch(address),
            () => $"Thanks shows no forward address (\"{address}\"; evidence {Evidence("thanks_address")})");
        _forwardAddress ??= address;
    }

    [When("^user taps the copy icon of the forward address$")]
    public void WhenCopyThanks() => R.TapControl(ScanControl.ThanksCopy, Current);

    [Then("^the clipboard should hold the account's forward address$")]
    public void ThenClipboard()
    {
        Thread.Sleep(500);
        var clip = R.Clipboard();
        if (ReceiptFiles.IsCloud && clip.Length == 0)
        {
            // BrowserStack: a real iPhone's clipboard reads empty while the app is in front (XCUITest), and so does Android 13+
            // (clipboard privacy); verified on Android local.
            Console.WriteLine("NOT VERIFIABLE on BrowserStack: the device clipboard reads empty while the app is in front");
            return;
        }

        Check(_forwardAddress is not null && clip == _forwardAddress, () => $"Clipboard \"{clip}\", expected \"{_forwardAddress}\"");
    }

    [When("^user taps \"(See receipts|New|Done)\" on Thanks$")]
    public void WhenThanksButton(string button)
    {
        var s = Wait("Thanks for your receipt", 6, ReceiptScreen.Thanks);
        R.TapControl(button switch { "See receipts" => ScanControl.SeeReceipts, "New" => ScanControl.New, _ => ScanControl.ThanksDone }, s);
        _current = R.WaitFor(x => x.Screen != ReceiptScreen.Thanks, 10) ?? R.Read();
        if (_current.Screen == ReceiptScreen.History)
        {
            _chips = new List<string> { "All" };
        }

        if (_current.Screen == ReceiptScreen.CameraTips)
        {
            _current = StartSnapping(_current);
        }
    }

    // ---------- Pending count ----------

    /// <summary>
    /// Receipts of the last 24 hours (Pending chip, or All, + Last 24 hours; set only when not set yet), the list pulled
    /// to reload first when asked.
    /// </summary>
    private int CountToday(bool pendingOnly, bool refresh)
    {
        if (pendingOnly && !_chips.SequenceEqual(new[] { "Pending" }))
        {
            WhenOnlyChip("Pending");
        }

        if (R.SelectedRange(History) != "Last 24 hours")
        {
            WhenPicksRange("Last 24 hours");
        }

        var s = History;
        if (refresh)
        {
            s = R.PullToRefresh(R.ScrollToTop(s));
        }

        return R.CountRows(s);
    }

    [Given("^the receipts of the last 24 hours are counted$")]
    public void GivenAllCounted() => CountBefore(false);

    [Given("^the pending receipts of the last 24 hours are counted$")]
    public void GivenPendingCounted() => CountBefore(true);

    private void CountBefore(bool pendingOnly)
    {
        _pendingOnly = pendingOnly;
        _pendingBefore = CountToday(_pendingOnly, false);
        Console.WriteLine($"{(_pendingOnly ? "Pending receipts" : "Receipts")} of the last 24 hours: {_pendingBefore}");
    }

    private bool _pendingOnly = true;

    /// <summary>
    /// Sanity: a new account's History lists only the receipt just uploaded, as pending (no chip or date filter needed:
    /// the list has nothing else). Reloaded with a pull while the upload finishes in the background.
    /// </summary>
    internal void CheckOnlyReceiptPending()
    {
        var s = Current.Screen == ReceiptScreen.History ? Current : OpenHistory();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var within = TimeSpan.FromSeconds(ReceiptFiles.IsCloud ? 60 : 15);
        // The "N awaiting upload…" card is a row until the background upload ends (run sanity_v14_1229bs2: >15 s on the S23).
        static bool Uploading(ReceiptsSnapshot x) => x.Rows.Count == 0 || x.Rows.Any(r => r.Key.Contains("awaiting upload", StringComparison.OrdinalIgnoreCase));
        while (Uploading(s) && sw.Elapsed < within)
        {
            Thread.Sleep(1500);
            s = R.PullToRefresh(R.Read());
        }

        _current = s;
        ScenarioEvidence.AttachScreen($"After: History of the new account ({s.Rows.Count} receipt(s))");
        Check(s.Rows.Count == 1 && s.Rows[0].Status == ReceiptStatus.Pending,
            () => $"History of the new account lists {Show(s.Rows)}, expected only the new receipt as pending (evidence {Evidence("sanity_history")})");
    }

    [Then("^History should show (\\d+) more pending receipts? of the last 24 hours$")]
    public void ThenMorePending(int more) => ExpectMore(more, TimeSpan.FromSeconds(ReceiptFiles.IsCloud ? 40 : 15));

    private void ExpectMore(int more, TimeSpan within)
    {
        if (Current.Screen != ReceiptScreen.History)
        {
            OpenHistory();
        }

        // The upload finishes in the background: the new receipt can need a reload (discovery r18 / r19).
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var count = CountToday(_pendingOnly, false);
        while (count < _pendingBefore + more && sw.Elapsed < within)
        {
            Thread.Sleep(within.TotalMinutes > 1 ? 20000 : 1500);
            count = CountToday(_pendingOnly, true);
        }

        ScenarioEvidence.AttachScreen($"After: History, {(_pendingOnly ? "Pending" : "All")} in the last 24 hours ({count})");
        Check(count >= _pendingBefore + more,
            () => $"{(_pendingOnly ? "Pending receipts" : "Receipts")} of the last 24 hours: {count}, before {_pendingBefore}, expected {more} more (evidence {Evidence("no_new_receipt")})");
        _current = R.ScrollToTop();
    }

    // ---------- Gallery ----------

    [Given("^a new receipt JPG and a PDF are on the device$")]
    public void GivenFilesOnDevice()
    {
        if (ReceiptFiles.IsCloud)
        {
            // BrowserStack: the JPG of this run (Tools/Receipts/bs_media.py, already marked used) is in the gallery /
            // camera roll from the session start; Android also gets it and a PDF pushed by name.
            _jpg = ReceiptFiles.CloudGalleryFile;
            Require(_jpg is not null, () => "No receipt media for this BrowserStack run: run it with Tools/BrowserStack/run_bs.ps1");
            if (TestHost.Platform == MobilePlatform.Android)
            {
                _pdf = ReceiptFiles.NextUnused(".pdf");
                ReceiptFiles.PushToDevice(_jpg!);
                ReceiptFiles.PushToDevice(_pdf);
            }

            Console.WriteLine($"On the device: {Path.GetFileName(_jpg!)}{(_pdf is null ? "" : ", " + Path.GetFileName(_pdf))}");
            return;
        }

        _jpg = ReceiptFiles.NextUnused(".jpg");
        _pdf = ReceiptFiles.NextUnused(".pdf");
        ReceiptFiles.PushToDevice(_jpg);
        ReceiptFiles.PushToDevice(_pdf);
        Console.WriteLine($"On the device: {Path.GetFileName(_jpg)}, {Path.GetFileName(_pdf)}");
    }

    [When("^user opens the Gallery of the scanner$")]
    public void WhenOpensGallery()
    {
        var s = Current.Screen is ReceiptScreen.Scanner or ReceiptScreen.CameraTips or ReceiptScreen.Permission ? PassToScanner(Current) : Scanner();
        Require(R.TapControl(ScanControl.Gallery, s), () => $"The scanner has no Gallery (evidence {Evidence("no_gallery")})");
        if (R.WaitFor(x => x.Screen == ReceiptScreen.Picker, 5) is null && R.Read() is { Screen: ReceiptScreen.Scanner } again)
        {
            // The tap went in while the scanner was still setting up (e.g. the tilt message appearing): once more.
            Console.WriteLine("Gallery tapped again (the first tap did nothing)");
            R.TapControl(ScanControl.Gallery, again);
        }

        Wait("The picker", 10, ReceiptScreen.Picker);
    }

    [Then("^the picker should offer the receipt JPG and not the PDF$")]
    public void ThenPickerOffers()
    {
        var name = Path.GetFileName(_jpg!);
        Check(R.FindInPicker(name) is not null, () => $"The picker does not offer {name} (evidence {Evidence("no_jpg")})");
        if (_pdf is null)
        {
            // iOS: the picker is the photo library, which cannot hold a PDF.
            Console.WriteLine("PDF check: not applicable (iOS photo library picker)");
            return;
        }

        var pdf = Path.GetFileName(_pdf!);
        Check(!R.DownloadsOffers(pdf), () => $"The picker offers the PDF {pdf} (evidence {Evidence("pdf_offered")})");
        R.PickerRecent();
    }

    [When("^user picks the receipt JPG$")]
    public void WhenPicksJpg()
    {
        var tile = R.FindInPicker(Path.GetFileName(_jpg!));
        Require(tile is not null, () => $"The picker does not offer {Path.GetFileName(_jpg!)} (evidence {Evidence("no_jpg")})");
        R.Tap(tile!);
        ReceiptFiles.MarkUsed(_jpg!);
        // Android 16 Google Photos picker (Realme 7342ffa0, run sanity_v14_1229d) selects several photos: the tap ticks the
        // photo and "Done" at the bottom bar sends it.
        var next = R.WaitFor(x => x.Screen == ReceiptScreen.Preview || (x.Screen == ReceiptScreen.Picker && x.Text("Done") is not null), 6);
        if (next is { Screen: ReceiptScreen.Picker } && next.Text("Done") is { } done)
        {
            R.Tap(done);
        }

        Wait("The gallery preview", 15, ReceiptScreen.Preview);
    }

    [Then("^the preview should show \"Page 1 of 1\" and only \"Finish\"$")]
    public void ThenGalleryPreview()
    {
        var s = Preview("Page 1 of 1");
        Check(R.Control(ScanControl.GalleryFinish, s) is not null, () => $"The gallery preview has no Finish (evidence {Evidence("gallery_finish")})");
        Check(R.Control(ScanControl.Additional, s) is null && R.Control(ScanControl.Retake, s) is null,
            () => $"The gallery preview offers more photos / Retake (evidence {Evidence("gallery_buttons")})");
    }

    [When("^user cancels the picker$")]
    public void WhenCancelsPicker()
    {
        R.Back();
        _current = R.WaitFor(x => x.Screen != ReceiptScreen.Picker, 6) ?? R.Read();
    }

    // ---------- Permission ----------

    [Given("^the camera permission of Shoppix is taken away$")]
    public void GivenPermissionTaken()
    {
        _permissionTaken = true;
        if (ReceiptFiles.CameraPermissionFixed())
        {
            // An earlier "Deny & don't ask again" (USER_FIXED) keeps Android from asking again after a revoke: only a data
            // clear resets it (probe dk / run kd_L1, 02/01/2027). The account logs in again afterwards.
            Console.WriteLine("The camera permission is fixed by an earlier 'Deny & don't ask again': clearing the app data");
            ReceiptFiles.ClearAppData();
            StepHelpers.ActivateApp();
            AccountFlows.EnsureLoggedInAs(_account.Email, _account.Password);
        }

        ReceiptFiles.SetCameraPermission(false);
        Thread.Sleep(1500);
        StepHelpers.ActivateApp();
        AccountFlows.ReturnToHomeAfterRelaunch();
        _current = Wait("Home", 15, ReceiptScreen.Home);
    }

    [When("^user (denies|allows) the camera permission$")]
    public void WhenPermission(string answer) => AnswerPermission(answer == "allows" ? ScanControl.PermissionAllow : ScanControl.PermissionDeny);

    private void AnswerPermission(ScanControl control)
    {
        var s = Wait("The camera permission prompt", 8, ReceiptScreen.Permission);
        Require(R.TapControl(control, s), () => $"The permission prompt has no {control} (evidence {Evidence("no_" + control)})");
        if (control == ScanControl.PermissionAllow)
        {
            _permissionTaken = false;
            ReceiptFiles.SetCameraPermission(true);
        }
    }

    [Then("^the toast \"([^\"]*)\" should show and the scanner should not open$")]
    public void ThenToast(string toast)
    {
        var s = R.WaitFor(x => x.Source.Contains(toast, StringComparison.Ordinal), 4) ?? R.Read();
        ScenarioEvidence.AttachScreen("Result: camera permission denied");
        Check(s.Source.Contains(toast, StringComparison.Ordinal), () => $"No toast \"{toast}\" (evidence {Evidence("no_toast")})");
        Check(s.Screen is not (ReceiptScreen.Scanner or ReceiptScreen.CameraTips), () => $"The scanner opened without the permission (evidence {Evidence("scanner_without_permission")})");
    }

    [Then("^the scanner or its camera tips should open$")]
    public void ThenScannerOrTips() => Wait("The scanner", 12, ReceiptScreen.Scanner, ReceiptScreen.CameraTips);

    // ---------- Online ----------

    [Then("^Online should show \"\\+25\" \"Tokens per receipt\" and \"\\+5\" \"Same-day bonus\"$")]
    public void ThenOnlineTokens()
    {
        var s = Current;
        var missing = new[] { "+25", "Tokens per receipt", "+5", "Same-day bonus" }.Where(t => !s.Has(t)).ToList();
        Check(missing.Count == 0, () => $"Online lacks {string.Join(", ", missing)} (evidence {Evidence("online_tokens")})");
    }

    [When("^user taps Copy on Online$")]
    public void WhenCopyOnline()
    {
        var copy = Current.Nodes.FirstOrDefault(n => n.Label == "Copy");
        Require(copy is not null, () => $"Online has no Copy (evidence {Evidence("no_copy")})");
        R.Tap(copy!);
    }

    // ---------- Email forward (ATS) ----------

    /// <summary>The receipt system (ATS) runs Monday-Friday 9:00-21:00 India time (user, 19/12/2026).</summary>
    private static bool AtsRunning(DateTime now) =>
        now.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && now.Hour >= 9 && now.Hour < 21;

    [Given("^the receipt system \\(ATS\\) is running$")]
    public void GivenAtsRunning()
    {
        var india = TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"));
        if (!AtsRunning(india))
        {
            Assert.Ignore($"Not verifiable now: ATS runs Monday-Friday 9:00-21:00 IST (now {india:ddd HH:mm} IST)");
        }
    }

    [When("^a new receipt PDF is mailed from the test Gmail address to the account's forward address$")]
    public void WhenMailsPdf()
    {
        if (_forwardAddress is null)
        {
            // The address is on Online; History is opened again for the count. The count can leave the date filter sheet
            // open, which hides the tab bar on iOS (runs fx1/fx2_I_receipts: the Online tab was not found).
            var now = R.Read();
            if (now.Screen == ReceiptScreen.DateFilterPopup)
            {
                R.Back(now);
                now = R.WaitFor(x => x.Screen != ReceiptScreen.DateFilterPopup, 6) ?? R.Read();
            }

            if (now.Screen is not (ReceiptScreen.Home or ReceiptScreen.History or ReceiptScreen.Online))
            {
                GoHome();
                now = R.Read();
            }

            R.TapTab("Online", now);
            ThenOnlineAddress();
            OpenHistory();
            WhenPicksRange("Last 24 hours");
        }

        Require(_forwardAddress is not null, () => "The account's forward address is not known");
        var pdf = ReceiptFiles.NextUnused(".pdf");
        var (code, output) = ReceiptFiles.MailReceipt(pdf, _forwardAddress!);
        Require(code == 0, () => $"The receipt mail was not sent: {output}");
        ReceiptFiles.MarkUsed(pdf);
        Console.WriteLine($"Mailed {Path.GetFileName(pdf)} to {_forwardAddress}: {output.Trim()}");
    }

    [Then("^History should show (\\d+) more receipts? of the last 24 hours within (\\d+) minutes$")]
    public void ThenMoreWithin(int more, int minutes) => ExpectMore(more, TimeSpan.FromMinutes(minutes));

    // ---------- Known defects ----------

    [Then("^\"Thanks for your receipt!\" should say \"(.*)\"$")]
    public void ThenThanksSays(string text)
    {
        var s = Wait("Thanks for your receipt", 10, ReceiptScreen.Thanks);
        Check(s.Has(text), () => $"Thanks does not say \"{text}\" (evidence {Evidence("thanks_text")})");
    }

    [Then("^the newest pending receipt should not say \"(.*)\"$")]
    public void ThenNewestPendingNot(string text)
    {
        if (!_chips.SequenceEqual(new[] { "Pending" }))
        {
            WhenOnlyChip("Pending");
        }

        var row = History.Rows.FirstOrDefault();
        Check(row is not null && row.Reason != ReceiptsPage.Norm(text),
            () => $"The newest pending receipt says \"{row?.Reason}\" (evidence {Evidence("pending_text")})");
    }
}
