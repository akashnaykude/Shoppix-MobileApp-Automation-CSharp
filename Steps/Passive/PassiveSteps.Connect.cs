using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Passive;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Passive;

/// <summary>Passive steps: the provider screens, the connect form, the connection and the limits.</summary>
public sealed partial class PassiveSteps
{
    [Then("^the 2-Step verification screen should show \"([^\"]*)\", its text and the steps Password, Verification code and Gmail$")]
    public void ThenTwoStepScreen(string title)
    {
        var s = Wait("The 2-Step verification screen", 8, PvScreen.TwoStep);
        foreach (var text in new[]
                 {
                     title, "To securely connect your Gmail account, Google requires 2-Step verification to be turned on.", "Password",
                     "Verification code", "Gmail", "This is a Google security requirement and helps protect your account.",
                     "View Google step-by-step guide", "Set up 2-step verification", "Already enabled!",
                 })
        {
            Check(s.Has(text), () => $"The 2-Step verification screen has no \"{text}\" (evidence {Evidence("2sv")})");
        }
    }

    [Then("^the app password screen should show \"([^\"]*)\" and its 3 steps for (Gmail|Yahoo)$")]
    public void ThenAppPasswordScreen(string title, string provider)
    {
        var s = Wait("The app password screen", 8, PvScreen.AppPassword);
        var texts = provider == "Gmail"
            ? new[]
            {
                title, "Create an app password for Shoppix to securely access your receipt emails. It's different from your usual Gmail password.",
                "Sign in to your Google Account", "Tap the button below and sign in to your Google Account.",
                "Enter Shoppix as the app name and generate your 16-character app password.", "Copy and save your password",
                "Copy and save the password, as you won't be able to view it again. Paste it into Shoppix.",
                "View Google step-by-step guide", "Generate Gmail app password", "I have my app password!",
            }
            : new[]
            {
                title, "Create an app password for Shoppix to securely access your receipt emails. It's different from your usual Yahoo password.",
                "Sign in to your Yahoo Account", "Log in to the Yahoo Mail account you want to connect and open the Account Security page.",
                "Under \"External connections,\" select Create app password, enter Shoppix as the app name, and click Generate password.",
                "Copy and save your password", "Click Generate password to create your one-time app password.", "View Yahoo step-by-step guide",
                "Generate Yahoo app password", "I have my app password!",
            };
        foreach (var text in texts)
        {
            Check(s.Has(text), () => $"The {provider} app password screen has no \"{text}\" (evidence {Evidence("ap_" + provider)})");
        }
    }

    // ---------- Form ----------

    /// <summary>The form after an email was entered: the message under the field, an error alert or the next step.</summary>
    private (string? Message, PvSnapshot Shown) TryEmail(string email, string provider)
    {
        var p = P;
        var s = p.Read();
        if (s.Screen != PvScreen.Form || p.HasPasswordField(s))
        {
            // A form that took an address locks it: a new form from the app password screen.
            s = ReopenForm(s);
        }

        if (!p.TypeField(0, email))
        {
            s = ReopenForm(p.Read());
            Require(p.TypeField(0, email), () => $"The email field could not be set to '{email}' (evidence {Evidence("email_field")})");
        }

        p.HideKeyboard();
        s = p.Read();
        if (s.Node("Connect inbox") is { } connect && p.ConnectEnabled(s))
        {
            p.Tap(connect);
        }

        var shown = p.WaitFor(x => x.Screen == PvScreen.ErrorAlert || p.HasPasswordField(x) || FieldMessage(x) is not null, 10) ?? p.Read();
        string? message = shown.Screen == PvScreen.ErrorAlert ? AlertMessage(shown) : FieldMessage(shown);
        if (shown.Screen == PvScreen.ErrorAlert)
        {
            ScenarioEvidence.AttachScreen($"Result: {provider} form, '{email}'");
            p.TapText("OK", shown);
            p.WaitFor(x => x.Screen == PvScreen.Form, 5);
        }

        return (message, shown);
    }

    /// <summary>The message of an error alert: the text right after its title (iOS keeps the form's texts in the tree).</summary>
    private static string? AlertMessage(PvSnapshot s)
    {
        var titles = new[] { "Something went wrong", "We couldn't verify this email", "We couldn't connect this mailbox" };
        var i = s.Texts.FindIndex(t => titles.Contains(t));
        return i >= 0 && i + 1 < s.Texts.Count ? s.Texts[i + 1] : null;
    }

    /// <summary>The message under the email field (iOS shows it on the form).</summary>
    private static string? FieldMessage(PvSnapshot s) => s.Texts.FirstOrDefault(t =>
        t.StartsWith("Please", StringComparison.Ordinal) || t.StartsWith("Add the", StringComparison.Ordinal) ||
        t.StartsWith("Enter valid", StringComparison.Ordinal));

    private PvSnapshot ReopenForm(PvSnapshot s)
    {
        var p = P;
        p.Back(s);
        var ap = p.WaitFor(x => x.Screen == PvScreen.AppPassword, 8);
        Require(ap is not null, () => $"Back from the form did not show the app password screen: {p.Read()}");
        p.TapText("I have my app password!", ap!);
        return Wait("The connect form", 8, PvScreen.Form);
    }

    [Then("^the Gmail form should refuse an empty email and \"([^\"]*)\"$")]
    public void ThenEmptyAndInvalid(string invalid)
    {
        var p = P;
        var s = Wait("The Gmail form", 8, PvScreen.Form);
        Check(s.Has("Connect your Gmail") && s.Has("Enter your Gmail address and the app password you created."),
            () => $"The Gmail form has no title/text: {s}");
        if (Ios)
        {
            p.TapText("Connect inbox", s);
            var msg = p.WaitFor(x => FieldMessage(x) is not null, 5);
            Check(msg is not null && FieldMessage(msg) == "Add the Gmail address you want to connect before continuing.",
                () => $"An empty email shows '{(msg is null ? null : FieldMessage(msg))}' instead of \"Add the Gmail address you want to connect before continuing.\"");
        }
        else
        {
            Check(!p.ConnectEnabled(s), () => "\"Connect inbox\" can be tapped with an empty email");
        }

        var (message, shown) = TryEmail(invalid, "Gmail");
        var expected = Ios ? "Please enter a valid email address." : "Enter valid email address";
        Check(message == expected && !p.HasPasswordField(shown), () => $"'{invalid}' shows '{message}' instead of \"{expected}\" (evidence {Evidence("invalid_email")})");
        ScenarioEvidence.AttachScreen($"Result: '{invalid}' refused");
    }

    [Then("^the Gmail form should refuse the Gmail of another Shoppix account with \"([^\"]*)\"$")]
    public void ThenTakenGmail(string expected)
    {
        var (message, shown) = TryEmail(_data.TakenGmail, "Gmail");
        Check(message is not null && message.TrimEnd('.').Equals(expected.TrimEnd('.'), StringComparison.Ordinal) && !P.HasPasswordField(shown),
            () => $"{_data.TakenGmail} (connected to another account) shows '{message}' instead of \"{expected}\" (evidence {Evidence("taken")})");
    }

    [Then("^the Gmail form should refuse the scan inbox, which is already connected$")]
    public void ThenOwnInbox()
    {
        var (message, shown) = TryEmail(_data.ScanInbox.Email, "Gmail");
        if (P.HasPasswordField(shown) && message is null)
        {
            // Connected on another device of this account (BrowserStack's earlier install): the form offers to connect it here.
            Console.WriteLine($"Scan inbox in the Gmail form: offered to connect it on this device (connected on another device)");
            return;
        }

        // Android: "This email is already connected on this device".
        Check(message is not null && message.Contains("already connected", StringComparison.OrdinalIgnoreCase) && !P.HasPasswordField(shown),
            () => $"The scan inbox {_data.ScanInbox.Email} shows '{message}' instead of an \"already connected\" message (evidence {Evidence("own_inbox")})");
        Console.WriteLine($"Scan inbox in the Gmail form: '{message}'");
    }

    [Then("^the Gmail form should refuse an empty app password and a wrong app password with \"([^\"]*)\"$")]
    public void ThenWrongAppPassword(string expected)
    {
        var p = P;
        var s = p.Read();
        if (!p.HasPasswordField(s))
        {
            var (_, shown) = TryEmail(_data.Gmail.Email, "Gmail");
            Require(p.HasPasswordField(shown), () => $"{_data.Gmail.Email} did not get to the app password field: {shown} (evidence {Evidence("no_password_field")})");
            s = shown;
        }

        Check(s.Has("Your regular Gmail password won't work here. Use the app password you created in the previous step."),
            () => $"The app password hint is missing: {s}");
        if (Ios)
        {
            // The user sees "Please enter your app password." on a tap of "Connect inbox" with the field empty (02/01/2027).
            // The message can show only after the field was touched, as a user does: the first tap leaves it untouched, the
            // second one focuses it (empty) first.
            bool EmptyMessage(PvSnapshot x) => x.Has("Please enter your app password.") ||
                                               x.Containing("app password") is { } m && m.StartsWith("Please", StringComparison.Ordinal);
            p.TapText("Connect inbox", s);
            var msg = p.WaitFor(EmptyMessage, 5);
            if (msg is null)
            {
                p.TypeField(1, "");
                p.HideKeyboard();
                p.TapText("Connect inbox", p.Read());
                msg = p.WaitFor(EmptyMessage, 5);
                Console.WriteLine($"Empty app password message after the field was touched: {(msg is null ? "none" : "shown")}");
            }

            ScenarioEvidence.AttachScreen("Result: Connect inbox with an empty app password");
            Check(msg is not null, () => $"An empty app password shows no \"Please enter your app password.\" (evidence {Evidence("empty_ap")})");
        }
        else
        {
            Check(!p.ConnectEnabled(s), () => "\"Connect inbox\" can be tapped with an empty app password");
        }

        var result = SubmitAppPassword(_data.Gmail, "abcd efgh ijkl mnop");
        var message = AlertMessage(result) ?? "";
        // iOS: "We couldn't connect this mailbox" / "Gmail could not verify this sign-in. Double-check that you are using the
        // 16-character Google app password for this Gmail account, then reconnect from the form below."
        var wanted = Ios ? "Gmail could not verify this sign-in." : expected;
        Check(result.Screen == PvScreen.ErrorAlert && message.StartsWith(wanted, StringComparison.Ordinal),
            () => $"A wrong app password shows '{message}' ({result.Screen}) instead of \"{wanted}\" (evidence {Evidence("wrong_ap")})");
        ScenarioEvidence.AttachScreen("Result: wrong app password refused");
        if (result.Screen == PvScreen.ErrorAlert)
        {
            p.TapText("OK", result);
            p.WaitFor(x => x.Screen == PvScreen.Form, 5);
        }

        Check(!PassiveTool.Accounts(_data.Account.Email).Any(r => SameEmail(r.Email, _data.Gmail.Email) && r.Statuses.FirstOrDefault() == "Connected"),
            () => $"{_data.Gmail.Email} was connected with a wrong app password");
    }

    [Then("^the Gmail form should refuse a Yahoo address$")]
    public void ThenYahooInGmail()
    {
        var (message, shown) = TryEmail("shoppix.nobody.test@yahoo.com", "Gmail");
        Check(!P.HasPasswordField(shown) && message == "Please use a supported Gmail address (gmail.com, googlemail.com).",
            () => $"A Yahoo address in the Gmail form shows '{message}'{(P.HasPasswordField(shown) ? " and goes on to the app password" : "")} (evidence {Evidence("yahoo_in_gmail")})");
    }

    [Then("^the Yahoo form should refuse a Gmail address$")]
    public void ThenGmailInYahoo()
    {
        var s = Wait("The Yahoo form", 8, PvScreen.Form);
        Check(s.HasStarting("Connect your Yahoo") && s.Has("Enter your Yahoo email address and the app password you created."),
            () => $"The Yahoo form has no title/text: {s}");
        var (message, shown) = TryEmail("shoppix.nobody.test@gmail.com", "Yahoo");
        if (!Ios)
        {
            // Android takes any address here (known defect PV-02, checked by its own @ignore scenario).
            Console.WriteLine($"Android Yahoo form with a Gmail address: '{message}'{(P.HasPasswordField(shown) ? ", goes on to the app password" : "")}");
            return;
        }

        var passed = !P.HasPasswordField(shown) && message is not null;
        Check(passed, () => $"A Gmail address in the Yahoo form shows '{message}'{(P.HasPasswordField(shown) ? " and goes on to the app password" : "")} (evidence {Evidence("gmail_in_yahoo")})");
        Check(message == "Please use a supported Yahoo address (yahoo.com, ymail.com, rocketmail.com).", () => $"A Gmail address in the Yahoo form shows '{message}'");
    }

    [Then("^the Yahoo form should refuse a Gmail address \\(known defect\\)$")]
    public void ThenGmailInYahooDefect()
    {
        var (message, shown) = TryEmail("shoppix.nobody.test@gmail.com", "Yahoo");
        Check(!P.HasPasswordField(shown) && message is not null,
            () => $"A Gmail address in the Yahoo form shows '{message}'{(P.HasPasswordField(shown) ? " and goes on to the app password" : "")} (evidence {Evidence("gmail_in_yahoo")})");
    }

    // ---------- Connect ----------

    [When("^user connects the test (Gmail|Yahoo) with its app password$")]
    public void WhenConnectTest(string provider)
    {
        var inbox = provider == "Gmail" ? _data.Gmail : _data.Yahoo;
        var p = P;
        var s = p.Read();
        if (s.Screen != PvScreen.Form || !SameEmail(p.EmailFieldValue(s), inbox.Email) || !p.HasPasswordField(s))
        {
            if (s.Screen != PvScreen.Form || p.HasPasswordField(s))
            {
                s = ReopenForm(s);
            }

            EnterEmail(inbox.Email);
            s = p.WaitFor(x => p.HasPasswordField(x) || x.Screen == PvScreen.ErrorAlert, 15) ?? p.Read();
            Require(p.HasPasswordField(s), () => $"{inbox.Email} did not get to the app password field: {s} (evidence {Evidence("no_password_field")})");
        }

        var started = DateTime.UtcNow;
        var done = SubmitAppPassword(inbox, inbox.AppPassword);
        Console.WriteLine($"{inbox.Email} connected and scanned in {(DateTime.UtcNow - started).TotalSeconds:0} s");
        Require(done.Screen == PvScreen.ScanResult, () => $"{inbox.Email} was not connected: {done} (evidence {Evidence("connect_failed")})");
    }

    [Then("^the connection should show the test (Gmail|Yahoo) and \"([^\"]*)\"$")]
    public void ThenConnected(string provider, string empty)
    {
        var inbox = provider == "Gmail" ? _data.Gmail : _data.Yahoo;
        var s = Current;
        Check(s.Has(inbox.Email), () => $"The scan screen does not show {inbox.Email}: {s}");
        Check(s.Has(empty), () => $"The scan screen of the empty test inbox does not show \"{empty}\": {s} (evidence {Evidence("scan_empty")})");
        ScenarioEvidence.AttachScreen($"Result: {provider} connected");
    }

    [Then("^\"All accounts\" should list the scan inbox and the test Gmail$")]
    public void ThenListedTwo() => CheckListed(_data.ScanInbox, _data.Gmail);

    [Then("^\"All accounts\" should list the scan inbox, the test Gmail and the test Yahoo$")]
    public void ThenListedThree() => CheckListed(_data.ScanInbox, _data.Gmail, _data.Yahoo);

    private void CheckListed(params PassiveInbox[] inboxes)
    {
        var s = LandingLoaded(inboxes.Length);
        var listed = P.Inboxes(s);
        Check(s.Has("All accounts"), () => $"The landing has no \"All accounts\" (evidence {Evidence("all_accounts")})");
        foreach (var inbox in inboxes)
        {
            var row = listed.FirstOrDefault(i => SameEmail(i.Email, inbox.Email));
            Check(row is not null, () => $"\"All accounts\" does not list {inbox.Email}: {Join(listed.Select(i => i.Email))} (evidence {Evidence("not_listed")})");
            // The scan inbox can be connected on another device (BrowserStack installs the app for each session).
            Check(row?.State is null || inbox == _data.ScanInbox, () => $"{inbox.Email} shows \"{row?.State}\"");
        }

        Check(listed.Count == inboxes.Length, () => $"\"All accounts\" lists {Join(listed.Select(i => i.Email))} instead of {inboxes.Length} inboxes");
    }

    [Then("^Gmail should be disabled with \"([^\"]*)\" while Outlook/Hotmail and Yahoo stay enabled$")]
    public void ThenGmailLimit(string message)
    {
        var p = P;
        var s = Current;
        var texts = s.Has(message) ? s.Texts : p.TextsToEnd(s, 1);
        Check(texts.Contains(PassivePage.Norm(message)) || p.TextShown(message), () => $"The landing has no \"{message}\" (evidence {Evidence("gmail_limit")})");
        var all = ProvidersState(s);
        Check(all["Gmail"] == false, () => $"Gmail can still be tapped with 2 Gmail inboxes (evidence {Evidence("gmail_enabled")})");
        Check(all["Outlook/Hotmail"] == true && all["Yahoo"] == true, () => $"Outlook/Hotmail or Yahoo is disabled with 2 inboxes: {Join(all.Select(kv => $"{kv.Key}={kv.Value}"))}");
        ScenarioEvidence.AttachScreen("Result: Gmail limit (2)");
        _current = p.Read();
    }

    /// <summary>Whether each provider can be tapped (the landing scrolled to them when needed; null: not found).</summary>
    private Dictionary<string, bool?> ProvidersState(PvSnapshot s)
    {
        var p = P;
        var result = new Dictionary<string, bool?>();
        var reads = new List<PvSnapshot> { s };
        foreach (var provider in new[] { "Gmail", "Outlook/Hotmail", "Yahoo" })
        {
            var (row, enabled) = p.Provider(provider, reads[^1]);
            for (var i = 0; row is null && i < 2 && !Ios; i++)
            {
                p.SwipeUp();
                reads.Add(p.Read());
                (row, enabled) = p.Provider(provider, reads[^1]);
            }

            result[provider] = row is null ? null : enabled;
        }

        if (reads.Count > 1)
        {
            p.SwipeDown();
        }

        return result;
    }

    [Then("^the stage DB should show the test (Gmail|Yahoo) (connected|disconnected)$")]
    public void ThenDbState(string provider, string state)
    {
        var inbox = provider == "Gmail" ? _data.Gmail : _data.Yahoo;
        var row = PassiveTool.Accounts(_data.Account.Email).FirstOrDefault(r => SameEmail(r.Email, inbox.Email));
        var expected = state == "connected" ? "Connected" : "Disconnected";
        Check(row is not null && row.Statuses.FirstOrDefault() == expected && row.Provider == provider && !row.Deleted,
            () => $"Stage DB: {inbox.Email} of {_data.Account.Email} is {(row is null ? "missing" : $"{row.Provider}, {Join(row.Statuses)}")} instead of {provider} {expected}");
    }

    [Then("^the 3-account limit should show and Gmail, Outlook/Hotmail and Yahoo should be disabled$")]
    public void ThenTotalLimit()
    {
        var p = P;
        var s = Current;
        var texts = p.TextsToEnd(s, 1);
        var expected = Ios ? "You've reached the 3-account limit. Disconnect an account to connect another."
            : "Limit reached. You can connect up to 3 accounts in total.";
        // An inbox connected only on another device (a new BrowserStack install): iOS asks to connect it here instead (pv_ios7).
        const string otherDevice = "Connect an existing account on this device, or disconnect an account to add a new one.";
        if (Ios && P.Inboxes(s).Any(i => i.State?.Contains("other device", StringComparison.OrdinalIgnoreCase) == true) && !p.TextShown(expected))
        {
            expected = otherDevice;
        }
        Check(texts.Contains(PassivePage.Norm(expected)) || p.TextShown(expected), () => $"The landing has no \"{expected}\" with 3 inboxes (evidence {Evidence("total_limit")})");
        p.SwipeDown();
        s = p.Read();
        var all = ProvidersState(s);
        Check(all.Values.All(v => v == false), () => $"A provider can still be tapped with 3 inboxes: {Join(all.Select(kv => $"{kv.Key}={kv.Value}"))} (evidence {Evidence("providers_enabled")})");
        ScenarioEvidence.AttachScreen("Result: 3-account limit");

        // Tapping a disabled provider keeps the landing.
        var (outlook, _) = p.Provider("Outlook/Hotmail", s);
        if (outlook is not null)
        {
            p.Tap(outlook);
            Thread.Sleep(1200);
            var after = p.Read();
            Check(after.Screen == PvScreen.Landing, () => $"Tapping the disabled Outlook/Hotmail opened {after.Screen}");
            if (after.Screen != PvScreen.Landing)
            {
                BackToLanding();
            }
        }

        _current = p.Read();
    }
}
