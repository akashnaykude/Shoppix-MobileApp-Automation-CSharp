using System.Text.Json;
using System.Text.Json.Nodes;
using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>An email inbox used by the passive tests (provider, address and its app password).</summary>
public sealed record PassiveInbox(string Provider, string Email, string AppPassword);

/// <summary>
/// The passive test data of the run target (artifacts/state/passive_accounts.&lt;RUN_PROFILE&gt;.json, gitignored): the
/// Shoppix account with passive switched on (Statsig), the scan inbox that stays connected and receives the test mails,
/// the Gmail and Yahoo inboxes the tests connect and remove, a Gmail connected to another Shoppix account (TakenGmail)
/// and the Outlook address shown on the Microsoft sign-in. One file per RUN_PROFILE so the targets run in parallel.
/// </summary>
public sealed record PassiveData((string Email, string Password) Account, PassiveInbox ScanInbox, PassiveInbox Gmail, PassiveInbox Yahoo,
    string TakenGmail, string Outlook)
{
    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    public static string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"passive_accounts.{Profile}.json");

    public static PassiveData Load()
    {
        Assert.That(File.Exists(FilePath), Is.True, $"Passive test data missing: {FilePath} (see Docs/Passive/discovery.md, Test data)");
        var root = JsonNode.Parse(File.ReadAllText(FilePath).TrimStart('\uFEFF'))!;

        static string S(JsonNode? n, string name) => n?[name]?.GetValue<string>() ?? "";

        static PassiveInbox Inbox(JsonNode? n) =>
            new(S(n, "provider"), S(n, "email"), S(n, "appPassword").Replace(" ", "", StringComparison.Ordinal));

        var data = new PassiveData((S(root["Account"], "Email"), S(root["Account"], "Password")), Inbox(root["ScanInbox"]),
            Inbox(root["Gmail"]), Inbox(root["Yahoo"]), root["TakenGmail"]?.GetValue<string>() ?? "", root["Outlook"]?.GetValue<string>() ?? "");
        Assert.That(data.Account.Email.Length > 0 && data.ScanInbox.AppPassword.Length > 0 && data.Gmail.AppPassword.Length > 0 &&
                    data.Yahoo.AppPassword.Length > 0, Is.True, $"{FilePath} is incomplete");
        return data;
    }
}

/// <summary>
/// Stage DB and mail helpers of the passive tests (Tools/Passive/passive_tool.py, Tools/Passive/send_passive_email.ps1):
/// the account's inbox rows, the cleanup of the inboxes the tests connect (the user's DELETE FROM AppUserEmailAccount,
/// limited to the test account), passive submissions and the scan log, mail delivery checks and the whitelisted mail.
/// </summary>
public static class PassiveTool
{
    private static string Root => Hooks.FindProjectRoot();

    private static string Py => Path.Combine(Root, "Tools", "Passive", "passive_tool.py");

    private static JsonNode? RunJson(string args, int timeout = 150)
    {
        var (code, output, error) = ReceiptFiles.Run("python", $"\"{Py}\" {args}", timeout);
        if (code != 0)
        {
            throw new InvalidOperationException($"passive_tool.py {args.Split(' ')[0]} failed: {error.Trim()} {output.Trim()}".Trim());
        }

        var line = output.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith('{') || l.StartsWith('['));
        return line is null ? null : JsonNode.Parse(line);
    }

    public sealed record InboxRow(string Email, string Provider, bool Deleted, IReadOnlyList<string> Statuses);

    /// <summary>The inbox rows of the account with the status of each device connection (newest first).</summary>
    public static List<InboxRow> Accounts(string email)
    {
        var json = RunJson($"accounts --email {email}");
        return json?["accounts"]?.AsArray().Select(a => new InboxRow(a!["email"]!.GetValue<string>(), a["provider"]!.GetValue<string>(),
            a["deleted"]!.GetValue<bool>(), a["connections"]!.AsArray().Select(c => c!["status"]!.GetValue<string>()).ToList())).ToList() ?? new();
    }

    /// <summary>Deletes the account's rows of <paramref name="inboxes"/> (removes them from "All accounts"); the statement run.</summary>
    public static string Remove(string email, params string[] inboxes)
    {
        var json = RunJson($"remove --email {email} --inbox {string.Join(",", inboxes)}");
        var statement = json?["statement"]?.GetValue<string>() ?? "";
        Console.WriteLine($"DB cleanup: {statement} ({json?["deleted"]} row(s))");
        return statement;
    }

    public sealed record Submission(string Id, DateTime Created, int Status, string? Shop, string? ReceiptId, string? ReceiptState, int? Points,
        int? Bonus);

    /// <summary>Passive submissions of the account created at or after <paramref name="sinceUtc"/>, newest first.</summary>
    public static List<Submission> Submissions(string email, DateTime sinceUtc)
    {
        var json = RunJson($"submissions --email {email} --since {sinceUtc:yyyy-MM-ddTHH:mm:ss}");
        return json?.AsArray().Select(s => new Submission(s!["id"]!.GetValue<string>(),
            DateTime.SpecifyKind(DateTime.Parse(s["created"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Utc),
            s["status"]!.GetValue<int>(), s["shop"]?.GetValue<string>(), s["receiptId"]?.GetValue<string>(), s["receiptState"]?.GetValue<string>(),
            s["points"]?.GetValue<int>(), s["bonus"]?.GetValue<int>())).ToList() ?? new();
    }

    public sealed record ScanEntry(string Subject, string Sender, string Status, string Inbox);

    /// <summary>Scan log rows of the account whose subject contains <paramref name="subject"/>.</summary>
    public static List<ScanEntry> ScanLog(string email, string subject)
    {
        var json = RunJson($"scanlog --email {email} --subject \"{subject}\"");
        return json?.AsArray().Select(s => new ScanEntry(s!["subject"]!.GetValue<string>(), s["sender"]!.GetValue<string>(),
            s["status"]!.GetValue<string>(), s["inbox"]!.GetValue<string>())).ToList() ?? new();
    }

    public sealed record TokenTransaction(string Reason, string Description, int Value);

    /// <summary>The token transactions of a receipt (stage incentive DB).</summary>
    public static List<TokenTransaction> Transactions(string receiptId)
    {
        var json = RunJson($"transactions --receipt-id {receiptId}");
        return json?.AsArray().Select(t => new TokenTransaction(t!["reason"]?.GetValue<string>() ?? "", t["description"]?.GetValue<string>() ?? "",
            t["value"]!.GetValue<int>())).ToList() ?? new();
    }

    /// <summary>Waits until a mail with <paramref name="subject"/> is in <paramref name="inbox"/> (IMAP); the number found.</summary>
    public static int WaitForMail(string inbox, string subject, int seconds)
    {
        var json = RunJson($"inbox --inbox {inbox} --subject \"{subject}\" --wait {seconds}", seconds + 60);
        return json?["found"]?.GetValue<int>() ?? 0;
    }

    /// <summary>Sends <paramref name="file"/> to <paramref name="to"/> from the whitelisted sender (Outlook desktop).</summary>
    public static void SendMail(string to, string file, string subject)
    {
        var script = Path.Combine(Root, "Tools", "Passive", "send_passive_email.ps1");
        var (code, output, error) = ReceiptFiles.Run("powershell",
            $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -To {to} -File \"{file}\" -Subject \"{subject}\"", 180);
        Console.WriteLine($"send_passive_email.ps1: {output.Trim()} {error.Trim()}".Trim());
        if (code != 0)
        {
            throw new InvalidOperationException($"The passive mail was not sent: {error.Trim()} {output.Trim()}".Trim());
        }
    }

    /// <summary>A new receipt PDF of <paramref name="store"/> dated today (Tools/Receipts/make_receipt.py); its path.</summary>
    public static string MakeReceipt(string store)
    {
        var script = Path.Combine(Root, "Tools", "Receipts", "make_receipt.py");
        var (code, output, error) = ReceiptFiles.Run("python", $"\"{script}\" --store {store} --format pdf --days-ago 0", 300);
        var line = output.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith('{'));
        if (code != 0 || line is null)
        {
            throw new InvalidOperationException($"make_receipt.py --store {store} failed: {error.Trim()} {output.Trim()}".Trim());
        }

        return JsonDocument.Parse(line).RootElement.GetProperty("path").GetString()!;
    }
}
