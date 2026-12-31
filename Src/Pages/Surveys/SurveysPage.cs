using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenQA.Selenium.Appium;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Pages.Surveys;

/// <summary>Screens of the Surveys flow.</summary>
public enum SvScreen
{
    Unknown,
    Home,
    Tutorial,
    List,
    Survey,
    LeaveDialog,
    CompletedPopup,
    AlreadyCompleted,
    Scratchcards,
    SubmitSheet,
    Online,
    Camera,
    Notifications,
}

/// <summary>An Available survey card: chip "N days left", "N tokens", name, "Takes approximately N minute(s).".</summary>
public sealed record SvCard(string? DaysLeft, string? Tokens, string Name, string? Minutes, RcNode Card, RcNode? Chip);

/// <summary>A Completed survey card: name, "Earned N tokens", "Earned 1 scratchcard".</summary>
public sealed record SvDone(string Name, string? Earned, string? Scratchcard, RcNode Card);

/// <summary>One page source read of the Surveys flow.</summary>
public sealed class SvSnapshot
{
    public SvSnapshot(ReceiptsSnapshot raw, SvScreen screen, List<SvCard> cards, List<SvDone> done)
    {
        Raw = raw;
        Screen = screen;
        Cards = cards;
        Done = done;
        Texts = raw.Nodes.Select(n => SurveysPage.Norm(n.Label)).Where(t => t.Length > 0).ToList();
    }

    public ReceiptsSnapshot Raw { get; }

    public SvScreen Screen { get; }

    public List<SvCard> Cards { get; }

    public List<SvDone> Done { get; }

    public List<RcNode> Nodes => Raw.Nodes;

    public List<string> Texts { get; }

    public bool Has(string text) => Texts.Contains(SurveysPage.Norm(text));

    public string? Starting(string prefix) => Texts.FirstOrDefault(t => t.StartsWith(SurveysPage.Norm(prefix), StringComparison.Ordinal));

    public RcNode? Node(string text)
    {
        var wanted = SurveysPage.Norm(text);
        return Nodes.Where(n => SurveysPage.Norm(n.Label) == wanted).OrderBy(n => n.Clickable ? 0 : 1).FirstOrDefault();
    }

    /// <summary>"Available (NN)" / "Completed (NN)" as shown, null without the tabs.</summary>
    public string? AvailableTab => Starting("Available (");

    public string? CompletedTab => Starting("Completed (");

    public override string ToString() => $"{Screen}: {string.Join(" | ", Texts.Distinct().Take(18))}";
}

/// <summary>
/// Surveys tab (new UI, Android 14.0.0 (1798024540)): tutorial, list (Available / Completed), the survey (Tivian page in a
/// WebView), the Leave dialog, the "Survey completed!" popup and where its buttons go. Discovery Docs/Surveys/discovery.md,
/// artifacts/discovery/sv. One page source per read (the Receipts reader); taps go to the coordinates of that read.
/// </summary>
public abstract class SurveysPage : BasePage
{
    public const string TutorialSubtitle = "Share your opinion, earn tokens";
    public const string TutorialText = "Quick questions, quick rewards - answer a few and watch your token add up.";
    public static readonly string[] TutorialSteps = { "What are surveys?", "How do I get them?", "Where do I find mine?" };
    public const string ListTitle = "Survey";
    public const string EmptyTitle = "No surveys available!";
    public const string EmptyText = "Submit your receipts to see available surveys and get the chance to earn more tokens";
    public const string SubmitNow = "Submit receipt now";
    public const string SheetTitle = "Submit a receipt";
    public static readonly string[] SheetOptions = { "Snap your receipt", "Forward your e-receipt", "Connect retailer" };
    public const string LeaveTitle = "Leave survey?";
    public const string LeaveText = "Are you sure you want to exit the survey?";
    public const string DoneTitle = "Survey completed!";
    public const string ScratchNow = "Scratch now";
    public const string RemovalNote = "Completed surveys will be available for a limited time and will then be automatically removed.";
    public const string AlreadyCompleted = "This survey is already completed";
    public const string ListError = "Sorry, something went wrong. Please try again later.";
    public const string SurveyError = "Something went wrong";
    public const string Question = "Select data";
    public const string AnswerNote = "Note: One or more questions are important for the rest of the questionnaire.";

    public static readonly Regex DaysLeft = new(@"^\d+ days? left$");
    public static readonly Regex TokensChip = new(@"^\d+ tokens$");
    public static readonly Regex Minutes = new(@"^Takes approximately \d+ minutes?\.$");

    protected SurveysPage(AppiumDriver driver) : base(driver)
    {
        R = PageFactory.Receipts();
    }

    public ReceiptsPage R { get; }

    public static string Norm(string? text) => ReceiptsPage.Norm(text ?? "");

    // BrowserStack Galaxy S23 (Android 13) marks the Tivian WebView as not visible to the user: without
    // allowInvisibleElements its node and answers are missing from the source (probe svb 29/12/2026).
    private bool CloudAndroid => TestHost.Platform == MobilePlatform.Android && string.IsNullOrEmpty(Hooks.LocalUdid);

    /// <summary>Session settings of the Surveys steps: reads without the idle wait; Android cloud also with invisible elements.</summary>
    public void StartSession()
    {
        R.StartSession();
        if (CloudAndroid)
        {
            IncludeInvisibleElements(true);
        }
    }

    public void EndSession()
    {
        if (CloudAndroid && Shoppix.MobileApp.Automation.Core.Waits.InvisibleElementsIncluded)
        {
            try
            {
                IncludeInvisibleElements(false);
            }
            catch
            {
                // the session is gone
            }
        }

        R.EndSession();
    }

    // ---------- Platform parts ----------

    /// <summary>Home is shown (the token counter, no back arrow).</summary>
    protected abstract bool IsHome(ReceiptsSnapshot raw);

    /// <summary>The Home survey card (title, text, Begin button) of a read of Home, null when there is none.</summary>
    public abstract (string Title, string Text, RcNode Begin)? HomeSurveyCard(SvSnapshot s);

    /// <summary>The Tivian answer "Akash" and the CONTINUE button of a read (null when the page has not loaded in the tree).</summary>
    public abstract (RcNode? Answer, RcNode? Continue, bool Ticked) SurveyControls(SvSnapshot s);

    /// <summary>Home token balance and scratchcard count ("You have N scratchcards").</summary>
    public abstract (long? Tokens, int? Scratchcards) HomeCounts(SvSnapshot s);

    /// <summary>Switches the phone's network (Android local: adb Wi-Fi + data; BrowserStack: network profile API).</summary>
    public abstract bool SetNetwork(bool on);

    /// <summary>
    /// BrowserStack App Automate: network profile "no-network" / "reset" of this session (REST API
    /// https://www.browserstack.com/docs/app-automate/appium/test-real-user-conditions/simulate-network-conditions).
    /// False when the keys are missing or the API refused it.
    /// </summary>
    protected bool BrowserStackNetwork(bool on)
    {
        var user = Environment.GetEnvironmentVariable("BROWSERSTACK_USERNAME");
        var key = Environment.GetEnvironmentVariable("BROWSERSTACK_ACCESS_KEY");
        var session = Driver.SessionId?.ToString();
        if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(key) || session is null)
        {
            return false;
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(System.Text.Encoding.ASCII.GetBytes($"{user}:{key}")));
        var body = new StringContent($"{{\"networkProfile\":\"{(on ? "reset" : "no-network")}\"}}", System.Text.Encoding.UTF8, "application/json");
        var response = http.PutAsync($"https://api-cloud.browserstack.com/app-automate/sessions/{session}/update_network.json", body)
            .GetAwaiter().GetResult();
        Console.WriteLine($"BrowserStack network {(on ? "reset" : "no-network")}: {(int)response.StatusCode}");
        // No fixed wait for the profile to apply: the steps wait for the list / survey state and repeat the pull or Retry.
        return response.IsSuccessStatusCode;
    }

    /// <summary>The top-left back arrow of the screen (tutorial, list, survey, scratchcards), null when none.</summary>
    public virtual RcNode? BackArrow(SvSnapshot s) =>
        s.Nodes.Where(n => n.Y2 < ScreenHeight() / 6 && n.X2 < ScreenWidth() / 4 && n.Clickable &&
                           (n.Desc == "Back" || n.Desc.Contains("button_back", StringComparison.Ordinal) || n.Id.EndsWith("_back", StringComparison.Ordinal)))
            .OrderBy(n => n.X1).FirstOrDefault()
        ?? s.Nodes.FirstOrDefault(n => n.Desc == "Back" && n.Y2 < ScreenHeight() / 5);

    // ---------- Reads ----------

    public SvSnapshot Read()
    {
        var raw = R.Read();
        var screen = Classify(raw);
        return new SvSnapshot(raw, screen, screen == SvScreen.List ? ParseCards(raw) : new List<SvCard>(),
            screen == SvScreen.List ? ParseDone(raw) : new List<SvDone>());
    }

    public SvSnapshot? WaitFor(Func<SvSnapshot, bool> condition, double timeout)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            var s = Read();
            if (condition(s))
            {
                return s;
            }

            Thread.Sleep(PollMs);
        }
        while (sw.Elapsed.TotalSeconds < timeout);

        return null;
    }

    public SvSnapshot? WaitFor(SvScreen screen, double timeout) => WaitFor(s => s.Screen == screen, timeout);

    protected virtual SvScreen Classify(ReceiptsSnapshot raw)
    {
        bool Has(string t) => raw.Texts.Any(x => Norm(x) == Norm(t));
        if (Has(DoneTitle))
        {
            return SvScreen.CompletedPopup;
        }

        if (Has(LeaveTitle))
        {
            return SvScreen.LeaveDialog;
        }

        if (Has(AlreadyCompleted))
        {
            return SvScreen.AlreadyCompleted;
        }

        if (Has(SheetTitle))
        {
            return SvScreen.SubmitSheet;
        }

        if (Has(TutorialSubtitle) && Has(TutorialSteps[0]))
        {
            return SvScreen.Tutorial;
        }

        if (raw.Nodes.Any(n => n.Desc == "Info") && Has(ListTitle) &&
            (Has(EmptyTitle) || raw.Texts.Any(t => t.StartsWith("Available (", StringComparison.Ordinal))))
        {
            return SvScreen.List;
        }

        if (Has("Your scratchcards are here! 🎉") || Has("Scratchcard") || Has("Time to reveal your surprise!"))
        {
            return SvScreen.Scratchcards;
        }

        if (Has("Get even more tokens") || Has("Link your account"))
        {
            return SvScreen.Online;
        }

        if (Has("Get the perfect shot") || raw.Nodes.Any(n => n.Id.EndsWith("scanner_camera_button_take_picture", StringComparison.Ordinal) ||
                                                             n.Id.EndsWith("camera_preview_back", StringComparison.Ordinal)))
        {
            return SvScreen.Camera;
        }

        if (Has("Notifications") && raw.Nodes.Any(n => n.Id.Contains("notifications_", StringComparison.Ordinal) || n.Desc.Contains("notifications_", StringComparison.Ordinal)))
        {
            return SvScreen.Notifications;
        }

        if (raw.Nodes.Any(n => n.Class.Contains("WebView", StringComparison.Ordinal)) || Has(Question) || Has(SurveyError) ||
            Has("Tivian Survey Questionnaire") || Has(AnswerNote))
        {
            return SvScreen.Survey;
        }

        return IsHome(raw) ? SvScreen.Home : SvScreen.Unknown;
    }

    /// <summary>Available cards, top first: each starts at its "N days left" chip.</summary>
    protected virtual List<SvCard> ParseCards(ReceiptsSnapshot raw)
    {
        var cards = new List<SvCard>();
        var texts = raw.Nodes.Where(n => n.Label.Length > 0).ToList();
        foreach (var chip in texts.Where(n => DaysLeft.IsMatch(Norm(n.Label))))
        {
            var card = raw.Nodes.Where(n => n.Clickable && n.X1 <= chip.X1 && n.X2 >= chip.X2 && n.Y1 <= chip.Y1 && n.Y2 >= chip.Y2)
                .OrderBy(n => n.Width * n.Height).FirstOrDefault();
            if (card is null || card.Width < ScreenWidth() / 2)
            {
                continue;
            }

            var inside = texts.Where(n => n.CenterY > card.Y1 && n.CenterY < card.Y2 && n.CenterX > card.X1 && n.CenterX < card.X2).ToList();
            var tokens = inside.FirstOrDefault(n => TokensChip.IsMatch(Norm(n.Label)));
            var minutes = inside.FirstOrDefault(n => Minutes.IsMatch(Norm(n.Label)));
            var name = inside.Where(n => n != chip && n != tokens && n != minutes && n.Y1 > chip.Y2 - 4 &&
                                         (minutes is null || n.Y2 <= minutes.Y1 + 4))
                .Select(n => Norm(n.Label)).FirstOrDefault() ?? "";
            cards.Add(new SvCard(Norm(chip.Label), tokens is null ? null : Norm(tokens.Label), name,
                minutes is null ? null : Norm(minutes.Label), card, chip));
        }

        return cards;
    }

    /// <summary>Completed cards, top first: each holds "Earned N tokens".</summary>
    protected virtual List<SvDone> ParseDone(ReceiptsSnapshot raw)
    {
        var done = new List<SvDone>();
        var texts = raw.Nodes.Where(n => n.Label.Length > 0).ToList();
        foreach (var earned in texts.Where(n => Regex.IsMatch(Norm(n.Label), @"^Earned \d+ tokens$")))
        {
            var card = raw.Nodes.Where(n => n.Clickable && n.X1 <= earned.X1 && n.X2 >= earned.X2 && n.Y1 <= earned.Y1 && n.Y2 >= earned.Y2)
                .OrderBy(n => n.Width * n.Height).FirstOrDefault() ?? earned;
            var inside = texts.Where(n => n.CenterY > card.Y1 && n.CenterY < card.Y2).ToList();
            var name = inside.Where(n => n.Y2 <= earned.Y1 + 4 && n != earned).Select(n => Norm(n.Label)).LastOrDefault() ?? "";
            var card1 = inside.FirstOrDefault(n => Norm(n.Label).StartsWith("Earned ", StringComparison.Ordinal) && n != earned);
            done.Add(new SvDone(name, Norm(earned.Label), card1 is null ? null : Norm(card1.Label), card));
        }

        return done;
    }

    // ---------- Actions ----------

    public void Tap(RcNode node) => TapXy(node.CenterX, node.CenterY);

    /// <summary>A tap at the middle of the screen width, at <paramref name="y"/> (outside a dialog or sheet).</summary>
    public void TapOutside(int y) => TapXy(ScreenWidth() / 2, y);

    public bool TapText(string text, SvSnapshot s)
    {
        var node = s.Node(text);
        if (node is null)
        {
            return false;
        }

        Tap(node);
        return true;
    }

    public void TapTab(string tab, SvSnapshot? s = null) => R.TapTab(tab, s?.Raw);

    /// <summary>The screen's back arrow, else the phone's back.</summary>
    public void BackArrowOrPhone(SvSnapshot s)
    {
        if (BackArrow(s) is { } back)
        {
            Tap(back);
            return;
        }

        PhoneBack();
    }

    public void PhoneBack() => Driver.Navigate().Back();

    /// <summary>Pulls the list down from just under its tabs (or the title on an empty list).</summary>
    public void PullDown(SvSnapshot s)
    {
        var top = (s.Node(s.AvailableTab ?? ListTitle)?.Y2 ?? ScreenHeight() / 6) + 40;
        var x = ScreenWidth() / 2;
        R.Drag(x, top, x, top + (ScreenHeight() / 2), 450, 200);
    }

    /// <summary>Two taps on one point, 80 ms apart (one W3C action).</summary>
    public void DoubleTap(RcNode node)
    {
        var finger = new OpenQA.Selenium.Interactions.PointerInputDevice(OpenQA.Selenium.Interactions.PointerKind.Touch, "finger");
        var seq = new OpenQA.Selenium.Interactions.ActionSequence(finger, 0);
        seq.AddAction(finger.CreatePointerMove(OpenQA.Selenium.Interactions.CoordinateOrigin.Viewport, node.CenterX, node.CenterY, TimeSpan.Zero));
        for (var i = 0; i < 2; i++)
        {
            seq.AddAction(finger.CreatePointerDown(OpenQA.Selenium.Interactions.MouseButton.Left));
            seq.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(50)));
            seq.AddAction(finger.CreatePointerUp(OpenQA.Selenium.Interactions.MouseButton.Left));
            seq.AddAction(finger.CreatePause(TimeSpan.FromMilliseconds(80)));
        }

        Driver.PerformActions(new List<OpenQA.Selenium.Interactions.ActionSequence> { seq });
    }

    /// <summary>
    /// Waits for the Tivian question. The WebView puts its text into the tree late (or only after a touch, run sv_and1:
    /// 16 s with a long title): every 4 s without it the page is nudged by a small scroll.
    /// </summary>
    public SvSnapshot? WaitQuestion(double timeout = 15)
    {
        var sw = Stopwatch.StartNew();
        var nudged = 0.0;
        while (sw.Elapsed.TotalSeconds < timeout)
        {
            var s = Read();
            if (SurveyControls(s).Answer is not null)
            {
                return s;
            }

            if (sw.Elapsed.TotalSeconds - nudged >= 4 && s.Screen == SvScreen.Survey && !s.Has(SurveyError))
            {
                var x = ScreenWidth() / 2;
                var y = ScreenHeight() * 2 / 3;
                R.Drag(x, y, x, y - 60, 200, 50);
                R.Drag(x, y - 60, x, y, 200, 50);
                nudged = sw.Elapsed.TotalSeconds;
            }

            Thread.Sleep(250);
        }

        return null;
    }

    /// <summary>
    /// The answer "Akash" is ticked. Android: the tree always says checked="false" (also when ticked, discovery p13), so
    /// the box left of the label is read from one screenshot (dark fill = ticked).
    /// </summary>
    public bool IsTicked(SvSnapshot s)
    {
        var answer = SurveyControls(s).Answer;
        if (answer is null)
        {
            return false;
        }

        if (TestHost.Platform == MobilePlatform.Ios)
        {
            return SurveyControls(s).Ticked;
        }

        var image = PngImage.Decode(Driver.GetScreenshot().AsByteArray);
        var sx = (double)image.Width / ScreenWidth();
        var sy = sx; // tree bounds are screen pixels; the window height leaves out the nav bar (S23)
        var dark = 0;
        var total = 0;
        // The box sits at x 100-122 of a 720 wide screen (Redmi); other widths scale (S23 1080: 150-183).
        var k = ScreenWidth() / 720.0;
        for (var x = (int)(100 * k); x <= (int)(122 * k); x += 3)
        {
            for (var y = answer.CenterY - 10; y <= answer.CenterY + 10; y += 3)
            {
                var (r, g, b) = image.Pixel((int)(x * sx), (int)(y * sy));
                dark += r + g + b < 360 ? 1 : 0;
                total++;
            }
        }

        return dark > total / 2;
    }

    private bool TapAndWaitTick(RcNode answer)
    {
        Tap(answer);
        var sw = Stopwatch.StartNew();
        do
        {
            Thread.Sleep(300);
            if (IsTicked(Read()))
            {
                return true;
            }
        }
        while (sw.Elapsed.TotalSeconds < 2.5);

        return false;
    }

    /// <summary>
    /// Waits for the Tivian question, then taps the answer (unless already ticked) and CONTINUE, scrolling the page up
    /// when CONTINUE is below the screen (long names).
    /// </summary>
    public bool Answer(bool tick = true, bool submit = true, double timeout = 15)
    {
        var s = WaitQuestion(timeout);
        if (s is null)
        {
            return false;
        }

        var (answer, cont, _) = SurveyControls(s);
        if (tick && answer!.Y2 > ScreenHeight() * 4 / 5)
        {
            // The answer sits at the WebView's bottom edge (the "Note" pushed it down, run sv_abs6): bring it up first.
            var x = ScreenWidth() / 2;
            R.Drag(x, ScreenHeight() * 3 / 4, x, ScreenHeight() / 3, 350, 120);
            Thread.Sleep(300);
            s = Read();
            (answer, cont, _) = SurveyControls(s);
            if (answer is null)
            {
                return false;
            }
        }

        if (tick)
        {
            // Tap, then wait for the tick (the cloud WebView draws it later than 400 ms, run sv_abs5/6); still none: the
            // answer was ticked before and the tap unticked it, tap once more.
            if (!TapAndWaitTick(answer!) && !TapAndWaitTick(answer!))
            {
                return false;
            }
        }

        if (!submit)
        {
            return true;
        }

        // Off screen: below the screen, or (S23 with invisible elements) squeezed to zero height at the WebView's bottom.
        static bool Hidden(RcNode? c, int screen) => c is null || c.Y2 > screen - 40 || c.Height < 20;
        for (var i = 0; i < 3 && Hidden(cont, ScreenHeight()); i++)
        {
            var x = ScreenWidth() / 2;
            R.Drag(x, ScreenHeight() * 3 / 4, x, ScreenHeight() / 3, 350, 120);
            Thread.Sleep(300);
            cont = SurveyControls(Read()).Continue;
        }

        if (Hidden(cont, ScreenHeight()))
        {
            return false;
        }

        Tap(cont!);
        return true;
    }

    // ---------- Colours (the tree does not tell them) ----------

    /// <summary>
    /// Background and text colour of a chip from one screenshot: the most frequent colour is the background, the most
    /// frequent clearly different one is the text.
    /// </summary>
    public ((int R, int G, int B) Background, (int R, int G, int B) Text) ChipColours(RcNode chip)
    {
        var image = PngImage.Decode(Driver.GetScreenshot().AsByteArray);
        var sx = (double)image.Width / ScreenWidth();
        var sy = sx; // tree bounds are screen pixels; the window height leaves out the nav bar (S23)
        var counts = new Dictionary<(int, int, int), int>();
        for (var y = chip.Y1 + 3; y < chip.Y2 - 3; y += 2)
        {
            for (var x = chip.X1 + 6; x < chip.X2 - 6; x += 2)
            {
                var (r, g, b) = image.Pixel((int)(x * sx), (int)(y * sy));
                var key = (r / 16 * 16, g / 16 * 16, b / 16 * 16);
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
        }

        var ordered = counts.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).ToList();
        var bg = ordered[0];
        var text = ordered.FirstOrDefault(c => Math.Abs(c.Item1 - bg.Item1) + Math.Abs(c.Item2 - bg.Item2) + Math.Abs(c.Item3 - bg.Item3) > 200, bg);
        return (bg, text);
    }

    public static bool IsLight((int R, int G, int B) c) => c.R + c.G + c.B > 600;

    public static bool IsLightBlue((int R, int G, int B) c) => IsLight(c) && c.B >= c.R + 8;

    public static bool IsRed((int R, int G, int B) c) => c.R > 160 && c.G < 90 && c.B < 90;

    public static bool IsNavy((int R, int G, int B) c) => c.R < 70 && c.G < 100 && c.B > 60 && c.B > c.R + 30;

    private static (object Driver, int Width, int Height)? s_size;

    private (int Width, int Height) Size()
    {
        if (s_size is not { } size || !ReferenceEquals(size.Driver, Driver))
        {
            var w = Driver.Manage().Window.Size;
            s_size = size = (Driver, w.Width, w.Height);
        }

        return (size.Width, size.Height);
    }

    protected int ScreenWidth() => Size().Width;

    protected int ScreenHeight() => Size().Height;
}
