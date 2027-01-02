using NUnit.Framework;
using Reqnroll;
using Shoppix.MobileApp.Automation.Pages.Challenge;
using Shoppix.MobileApp.Automation.Pages.Receipts;
using Shoppix.MobileApp.Automation.Pages.Rewards;
using Shoppix.MobileApp.Automation.Support;

namespace Shoppix.MobileApp.Automation.Steps.Passive;

/// <summary>Passive steps: the approval of a submitted passive receipt (History, Home balance, Tokens history).</summary>
public sealed partial class PassiveSteps
{
    private PassiveTool.Submission? _submission;
    private bool _approvedBefore;
    private int? _balanceBefore;

    /// <summary>The receipt system (ATS) runs Monday-Friday 9:00-21:00 India time (user, 19/12/2026).</summary>
    [Given("^the receipt system \\(ATS\\) is running$")]
    public void GivenAtsRunning()
    {
        var india = IndiaNow;
        if (india.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || india.Hour < 9 || india.Hour >= 21)
        {
            Assert.Ignore($"Not verifiable now: ATS runs Monday-Friday 9:00-21:00 IST (now {india:ddd HH:mm} IST); passive submissions wait until then");
        }
    }

    [Given("^the newest passive submission of the passive account is known$")]
    public void GivenSubmission()
    {
        _data = PassiveData.Load();
        var all = PassiveTool.Submissions(_data.Account.Email, DateTime.UtcNow.AddDays(-7));
        // A pending one (it will be approved), else the newest approved one; never an old rejected one or one without a receipt.
        _submission = all.FirstOrDefault(s => s.ReceiptState == "PROCESSING") ?? all.FirstOrDefault(s => s.ReceiptState == "APPROVED") ??
                      all.FirstOrDefault();
        Require(_submission is not null, () => $"{_data.Account.Email} has no passive submission in the last 7 days (the receipts scenario makes one)");
        _approvedBefore = _submission!.ReceiptState == "APPROVED";
        Console.WriteLine($"Passive submission {_submission.Id} of {_submission.Created:u}: status {_submission.Status}, {_submission.Shop} {_submission.ReceiptState}");
    }

    private static ChallengePage C => PageFactory.Challenge();

    private static int? HomeBalance()
    {
        var c = C;
        var s = c.WaitFor(x => x.Screen == HcScreen.Home && c.TokenCard(x).Balance > 0, 10) ?? c.Read();
        return c.TokenCard(s).Balance;
    }

    [When("^the passive submission is approved$")]
    public void WhenApproved()
    {
        if (!_approvedBefore)
        {
            _balanceBefore = HomeBalance();
        }

        var deadline = DateTime.UtcNow.AddMinutes(6);
        while (DateTime.UtcNow < deadline)
        {
            _submission = PassiveTool.Submissions(_data.Account.Email, _submission!.Created.AddSeconds(-1)).FirstOrDefault(s => s.Id == _submission.Id) ?? _submission;
            if (_submission.ReceiptState == "APPROVED")
            {
                break;
            }

            // BrowserStack ends a session after ~90 s without a command.
            RateLimit.KeepAliveSleep(TimeSpan.FromSeconds(10));
        }

        Require(_submission!.ReceiptState == "APPROVED", () =>
            $"Passive submission {_submission.Id} was not approved within 6 min (status {_submission.Status}, receipt {_submission.ReceiptId} {_submission.ReceiptState}; shop {_submission.Shop})");

        // The token transaction is written a moment after APPROVED (run rr_ats_I 01/01/2027: History read at the second of
        // the approval showed +0 tokens); wait for it so the app checks see the final state.
        var pointsDeadline = DateTime.UtcNow.AddMinutes(2);
        while (_submission.Points is null && DateTime.UtcNow < pointsDeadline)
        {
            RateLimit.KeepAliveSleep(TimeSpan.FromSeconds(10));
            _submission = PassiveTool.Submissions(_data.Account.Email, _submission.Created.AddSeconds(-1)).FirstOrDefault(s => s.Id == _submission.Id) ?? _submission;
        }

        _quotaReached = false;
        if (_submission.Points is null)
        {
            // Stage pays one receipt per store per day (user, 01/01/2027; DB: the first Amazon receipt of an India day got 30,
            // the next ones of that day 0 - passive@test.com 31/12, akashtesting@test.com 01/01 x2): a later one is a quota case.
            var day = IndiaDay(_submission.Created);
            _quotaReached = PassiveTool.Submissions(_data.Account.Email, _submission.Created.AddDays(-1))
                .Any(x => x.Id != _submission.Id && x.Shop == _submission.Shop && x.Points > 0 && IndiaDay(x.Created) == day && x.Created < _submission.Created);
            Console.WriteLine(_quotaReached
                ? $"NOT VERIFIABLE: receipt {_submission.ReceiptId} is approved with 0 tokens because {_submission.Shop} was already paid today for this account (one receipt per store per day); the +30 is checked on the first {_submission.Shop} receipt of a day"
                : $"NOTE: receipt {_submission.ReceiptId} is APPROVED but has no points 2 min later and no earlier paid {_submission.Shop} receipt today");
        }

        Console.WriteLine($"Approved: {_submission.Shop}, receipt {_submission.ReceiptId}, {_submission.Points} points, bonus {_submission.Bonus}");
    }

    private bool _quotaReached;

    private static DateTime IndiaDay(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc),
        TimeZoneInfo.FindSystemTimeZoneById("India Standard Time")).Date;

    [Then("^History should show it on top as approved \"([^\"]*)\" with \"([^\"]*)\" and the passive icon$")]
    public void ThenHistory(string shop, string tokens)
    {
        if (_quotaReached)
        {
            // Today's paid receipt of this store was another one: this one is approved with +0 tokens (by design).
            tokens = "+0 tokens";
        }

        var r = PageFactory.Receipts();
        r.TapTab("History");
        // The first History visit after a login opens "Sending receipts" (sometimes a moment after History): close it.
        var s = r.WaitFor(x => x.Screen == ReceiptScreen.SendingReceipts || (x.Screen == ReceiptScreen.History && x.Rows.Count > 0), 15) ?? r.Read();
        if (s.Screen == ReceiptScreen.History)
        {
            s = r.WaitFor(ReceiptScreen.SendingReceipts, 3) ?? s;
        }

        if (s.Screen == ReceiptScreen.SendingReceipts)
        {
            r.Back(s);
            s = r.WaitFor(x => x.Screen == ReceiptScreen.History && x.Rows.Count > 0, 15) ?? r.Read();
        }

        if (s.Screen == ReceiptScreen.History && !s.Rows.Any(x => x.Title.Contains(shop, StringComparison.Ordinal) && x.Tokens == tokens))
        {
            s = r.PullToRefresh(s);
            s = r.WaitFor(x => x.Screen == ReceiptScreen.History && x.Rows.Count > 0, 10) ?? s;
        }

        var top = s.Rows.FirstOrDefault();
        Check(top is not null && top.Title.Contains(shop, StringComparison.Ordinal) && top.Status == ReceiptStatus.Approved && top.Tokens == tokens,
            () => $"History's top row is '{top?.Key}' instead of an approved {shop} with {tokens} (evidence {Evidence("history")})");
        if (Ios)
        {
            Check(top?.Icon == "Passive_receipt_icon", () => $"The top History row has the icon '{top?.Icon}' instead of Passive_receipt_icon");
        }

        ScenarioEvidence.AttachScreen("2. Result: History with the passive receipt");
        r.TapTab("Home", s);
    }

    [Then("^Home should show 30 tokens more than before the approval$")]
    public void ThenHomeBalance()
    {
        if (_approvedBefore || _balanceBefore is null || _quotaReached)
        {
            Console.WriteLine(_quotaReached
                ? "Store quota of today reached: no +30 to check on Home"
                : "The submission was approved before this run read the balance: the +30 is checked in Tokens history and the DB only");
            return;
        }

        var c = C;
        var s = c.WaitFor(x => x.Screen == HcScreen.Home && c.TokenCard(x).Balance == _balanceBefore + 30, 6);
        if (s is null)
        {
            c.PullDown();
            s = c.WaitFor(x => x.Screen == HcScreen.Home && c.TokenCard(x).Balance == _balanceBefore + 30, 10);
        }

        var now = c.TokenCard(c.Read()).Balance;
        Check(s is not null, () => $"Home shows {now} tokens instead of {_balanceBefore} + 30 (evidence {Evidence("balance")})");
    }

    [Then("^Tokens history should show \"([^\"]*)\" \"([^\"]*)\" \"\\+(\\d+) tokens\" today and no separate time bonus$")]
    public void ThenTokensHistory(string reason, string shop, int amount)
    {
        var transactions = PassiveTool.Transactions(_submission!.ReceiptId!);
        if (_quotaReached)
        {
            Check(transactions.Count == 0, () => $"Stage DB: a receipt over today's store quota has token transactions {Join(transactions.Select(t => $"{t.Reason}/{t.Description} {t.Value}"))}");
            Console.WriteLine($"NOT VERIFIABLE today: the +{amount} Tokens history entry (store quota of today reached; approval and +0 checked)");
            return;
        }

        Check(transactions.Count == 1 && transactions[0].Reason == reason && transactions[0].Description == shop && transactions[0].Value == amount,
            () => $"Stage DB: the receipt's token transactions are {Join(transactions.Select(t => $"{t.Reason}/{t.Description} {t.Value}"))} instead of one {reason}/{shop} {amount}");

        var c = C;
        var home = c.WaitFor(x => x.Screen == HcScreen.Home, 8) ?? c.Read();
        var card = c.HomePart("token card", home);
        Require(card is not null, () => $"Home has no token card (evidence {Evidence("no_token_card")})");
        c.R.Tap(card!);
        var rewards = PageFactory.Rewards();
        var th = rewards.WaitFor(RewardsScreen.TokensHistory, 15);
        Require(th is not null, () => $"The token card did not open Tokens history (evidence {Evidence("no_tokens_history")})");
        // The entries load a moment after the screen (run fx4_I_passive: read with no entries, the evidence showed them).
        th = rewards.WaitFor(x => x.Screen == RewardsScreen.TokensHistory && RewardsPage.HistoryEntries(x).Count > 0, 10) ?? th;
        var today = IndiaNow.Date;
        var entries = RewardsPage.HistoryEntries(th!);
        var entry = entries.FirstOrDefault(e => e.Amount == amount && (e.Title.Contains(shop, StringComparison.Ordinal) || e.Subtitle.Contains(shop, StringComparison.Ordinal)) &&
                                                (e.Day == today || e.Day == DateTime.UtcNow.Date));
        Check(entry is not null, () => $"Tokens history shows no +{amount} {shop} entry today: {Join(entries.Take(6).Select(e => $"{e.Title}/{e.Subtitle} {e.Date} {e.Amount}"))} (evidence {Evidence("tokens_history")})");
        Check(entry is null || entry.Title.Contains("Receipt", StringComparison.OrdinalIgnoreCase) || entry.Subtitle.Contains("Receipt", StringComparison.OrdinalIgnoreCase),
            () => $"The +{amount} entry is '{entry?.Title}/{entry?.Subtitle}', not a receipt approval");
        ScenarioEvidence.AttachScreen("3. After: Tokens history");
    }
}
