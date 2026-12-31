using System.Globalization;
using System.Text.Json.Nodes;
using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Online tab / Nulink test data (artifacts/state/online_accounts.json, gitignored): the Shoppix account with the stores
/// invited to it (stage UserInvitations; akashtesting@test.com has Amazon, Marks &amp; Spencer and Walmart) and the
/// Marks &amp; Spencer login the tests connect. That M&amp;S login is NOT ours (user, 21/12/2026): it is only used to connect
/// and disconnect in the app (no mails, no password change, no wrong password tries). One M&amp;S connection per account:
/// the targets run one after the other, never in parallel.
/// </summary>
public sealed record OnlineData((string Email, string Password) Account, (string Email, string Password) MandS)
{
    public const string MandSStore = "Marks & Spencer";

    public static string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", "online_accounts.json");

    public static OnlineData Load()
    {
        Assert.That(File.Exists(FilePath), Is.True, $"Online test data missing: {FilePath} (see Docs/Online/discovery.md, Test data)");
        var root = JsonNode.Parse(File.ReadAllText(FilePath).TrimStart('\uFEFF'))!;
        var account = root["Account"]!;
        var email = account["Email"]!.GetValue<string>();
        var password = account["Password"]?.GetValue<string>() ??
                       Environment.GetEnvironmentVariable(account["PasswordEnv"]?.GetValue<string>() ?? "SHOPPIX_LOGIN_PASSWORD") ??
                       DotEnvValue(account["PasswordEnv"]?.GetValue<string>() ?? "SHOPPIX_LOGIN_PASSWORD");
        var ms = root["MandS"]!;
        var data = new OnlineData((email, password ?? ""), (ms["email"]!.GetValue<string>(), ms["password"]!.GetValue<string>()));
        Assert.That(data.Account.Password.Length > 0 && data.MandS.Password.Length > 0, Is.True, $"{FilePath} is incomplete");
        return data;
    }

    private static string? DotEnvValue(string key)
    {
        var path = Path.Combine(Hooks.FindProjectRoot(), ".env");
        return File.Exists(path)
            ? File.ReadAllLines(path).Select(l => l.Split('=', 2)).Where(p => p.Length == 2 && p[0].Trim() == key)
                .Select(p => p[1].Trim().Trim('"', '\'')).FirstOrDefault()
            : null;
    }
}

/// <summary>
/// Read-only stage DB checks of the Online tests (Tools/Online/nulink_tool.py): stores and their bonuses, the stores
/// invited to an account and its connections, the "Account Linking Bonus" transactions and the purchases Nulink sent.
/// </summary>
public static class NulinkTool
{
    private static string Py => Path.Combine(Hooks.FindProjectRoot(), "Tools", "Online", "nulink_tool.py");

    private static JsonNode? RunJson(string args, int timeout = 120)
    {
        var (code, output, error) = ReceiptFiles.Run("python", $"\"{Py}\" {args}", timeout);
        if (code != 0)
        {
            throw new InvalidOperationException($"nulink_tool.py {args.Split(' ')[0]} failed: {error.Trim()} {output.Trim()}".Trim());
        }

        var line = output.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith('{') || l.StartsWith('['));
        return line is null ? null : JsonNode.Parse(line);
    }

    private static DateTime? Utc(JsonNode? node) =>
        node?.GetValue<string>() is { Length: > 0 } s &&
        DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)
            ? d
            : null;

    public sealed record Store(string Name, int SignupBonus, int ReceiptBonus, string ConnectionType);

    public sealed record Connection(string Store, string Status, DateTime? StatusAt, DateTime? LastPurchase, bool SignupBonusReceived,
        string? VendorId);

    public sealed record AccountState(string AppUserId, IReadOnlyList<string> Invitations, IReadOnlyList<Connection> Connections)
    {
        public Connection? Of(string store) => Connections.FirstOrDefault(c => c.Store == store);
    }

    public sealed record Bonus(string Store, int Value, DateTime? Date);

    public sealed record Purchase(string Invoice, string Shop, int Reason, string? ReceiptId, DateTime? Created, DateTime? PurchaseDate,
        decimal? Total, string? ReceiptState);

    public sealed record TokenTransaction(string Reason, string Description, int Value, DateTime? Date);

    /// <summary>All token transactions of the account since <paramref name="sinceUtc"/> (e.g. a prize draw win during a run).</summary>
    public static List<TokenTransaction> Transactions(string email, DateTime sinceUtc) =>
        RunJson($"transactions --email {email} --since {sinceUtc:yyyy-MM-ddTHH:mm:ss}")?.AsArray().Select(t => new TokenTransaction(
            t!["reason"]?.GetValue<string>() ?? "", t["description"]?.GetValue<string>() ?? "", t["value"]!.GetValue<int>(), Utc(t["date"]))).ToList() ?? new();

    public static List<Store> Stores() => RunJson("stores")?.AsArray().Select(s => new Store(s!["name"]!.GetValue<string>(),
        s["signupBonus"]!.GetValue<int>(), s["receiptBonus"]!.GetValue<int>(), s["connectionType"]!.GetValue<string>())).ToList() ?? new();

    public static AccountState State(string email)
    {
        var json = RunJson($"state --email {email}")!;
        return new AccountState(json["appUserId"]!.GetValue<string>(),
            json["invitations"]!.AsArray().Select(i => i!.GetValue<string>()).ToList(),
            json["connections"]!.AsArray().Select(c => new Connection(c!["store"]!.GetValue<string>(), c["status"]!.GetValue<string>(),
                Utc(c["statusAt"]), Utc(c["lastPurchase"]), c["signupBonusReceived"]?.GetValue<bool>() ?? false,
                c["vendorConnectionId"]?.GetValue<string>())).ToList());
    }

    public static List<Bonus> Bonuses(string email) => RunJson($"bonus --email {email}")?.AsArray().Select(b =>
        new Bonus(b!["store"]!.GetValue<string>(), b["value"]!.GetValue<int>(), Utc(b["date"]))).ToList() ?? new();

    /// <summary>Purchases Nulink sent for the account since <paramref name="sinceUtc"/>, newest first.</summary>
    public static List<Purchase> Purchases(string email, DateTime sinceUtc) =>
        RunJson($"receipts --email {email} --since {sinceUtc:yyyy-MM-ddTHH:mm:ss}")?.AsArray().Select(p => new Purchase(
            p!["invoice"]!.GetValue<string>(), p["shop"]!.GetValue<string>(), p["reason"]!.GetValue<int>(), p["receiptId"]?.GetValue<string>(),
            Utc(p["created"]), Utc(p["purchase"]),
            decimal.TryParse(p["total"]?.GetValue<string>(), NumberStyles.Number, CultureInfo.InvariantCulture, out var t) ? t : null,
            p["receiptState"]?.GetValue<string>())).ToList() ?? new();
}
