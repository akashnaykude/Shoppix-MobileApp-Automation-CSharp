using System.Globalization;
using System.Text.Json;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Approves a test receipt with Tools/Receipts/approve_receipt.py (Receipt DB + transcription queue). Needs the user's
/// wp.numerator.com az login and the office network / VPN (copilot-instructions "Approve paper receipts").
/// </summary>
public static class ReceiptApproval
{
    private sealed record Pending(string Id, int Type, string State, string Created);

    private static string Script => Path.Combine(Hooks.FindProjectRoot(), "Tools", "Receipts", "approve_receipt.py");

    /// <summary>
    /// Waits until a receipt of <paramref name="email"/> created at or after <paramref name="sinceUtc"/> is pending
    /// (PROCESSING) and approves it. Returns the receipt id, or null with the reason.
    /// </summary>
    public static string? ApproveNew(string email, DateTime sinceUtc, TimeSpan wait, out string detail)
    {
        var deadline = DateTime.UtcNow + wait;
        string? id = null;
        detail = "";
        while (DateTime.UtcNow < deadline)
        {
            // BrowserStack ends a session after ~90 s without a command: every script call keeps it alive.
            var (code, output, error) = RunAlive($"\"{Script}\" --email {email} --recent", 120);
            if (code != 0)
            {
                detail = $"approve_receipt.py --recent failed: {error.Trim()} {output.Trim()}".Trim();
                return null;
            }

            // Stage can approve a new receipt by itself at once (run fx9_L_home_wc: a gallery receipt of a new account was
            // APPROVED with 25 + 5 within seconds): nothing to send then.
            var approved = NewestSince(output, sinceUtc, "APPROVED");
            if (approved is not null)
            {
                detail = $"receipt {approved} was approved by stage at once";
                Console.WriteLine($"Receipt {approved}: approved by stage at once (no transcription sent)");
                return approved;
            }

            id = NewestSince(output, sinceUtc, "PROCESSING");
            if (id is not null)
            {
                break;
            }

            RateLimit.KeepAliveSleep(TimeSpan.FromSeconds(4));
        }

        if (id is null)
        {
            detail = $"no new pending receipt of {email} in the Receipt DB within {wait.TotalSeconds:0} s";
            return null;
        }

        var (sendCode, sent, sendError) = RunAlive($"\"{Script}\" --receipt-id {id} --wait 120", 200);
        Console.WriteLine($"approve_receipt.py --receipt-id {id}: {sent.Trim()} {sendError.Trim()}".Trim());
        if (sendCode != 0 || !sent.Contains("APPROVED", StringComparison.Ordinal))
        {
            detail = $"receipt {id} was not approved: {sent.Trim()} {sendError.Trim()}".Trim();
            return null;
        }

        detail = sent.Trim();
        return id;
    }

    private static (int Code, string Output, string Error) RunAlive(string arguments, int timeoutSeconds) =>
        RateLimit.KeepAliveWhile(Task.Run(() => ReceiptFiles.Run("python", arguments, timeoutSeconds)));

    private static string? NewestSince(string listOutput, DateTime sinceUtc, string state)
    {
        var start = listOutput.IndexOf('[');
        if (start < 0)
        {
            return null;
        }

        try
        {
            var rows = JsonSerializer.Deserialize<List<Pending>>(listOutput[start..], new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return rows?
                .Where(r => r.State == state && DateTime.TryParse(r.Created, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var c) &&
                            c >= sinceUtc.AddSeconds(-30))
                .OrderByDescending(r => r.Created, StringComparer.Ordinal).Select(r => r.Id).FirstOrDefault();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
