using System.Net;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;

namespace Shoppix.MobileApp.Automation.Core;

/// <summary>
/// Reads the Shoppix "Password Reset" email over Gmail IMAP and extracts the
/// temporary password it contains. Used by the forgot-password end-to-end flow.
/// </summary>
public static class GmailReader
{
    private static readonly Regex TemporaryPasswordPattern = new(
        @"new temporary password is[:\s]*([A-Za-z0-9]{6,20})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HtmlTagPattern = new("<[^>]+>", RegexOptions.Compiled);

    /// <summary>
    /// Polls the inbox until a password-reset email newer than <paramref name="requestedAtUtc"/>
    /// is found, then returns the temporary password. Returns null on timeout.
    /// When <paramref name="recipient"/> is set (e.g. a Gmail "+alias"), only mail sent to it is used.
    /// </summary>
    public static string? FetchTemporaryPassword(
        string gmailAddress,
        string appPassword,
        DateTime requestedAtUtc,
        double timeoutSeconds = 90,
        double pollSeconds = 5,
        string? recipient = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (true)
        {
            var password = TryFetchOnce(gmailAddress, appPassword, requestedAtUtc, recipient);
            if (!string.IsNullOrEmpty(password))
            {
                return password;
            }

            if (DateTime.UtcNow >= deadline)
            {
                return null;
            }

            Shoppix.MobileApp.Automation.Support.RateLimit.KeepAliveSleep(TimeSpan.FromSeconds(pollSeconds));
        }
    }

    private static string? TryFetchOnce(string gmailAddress, string appPassword, DateTime requestedAtUtc, string? recipient)
    {
        using var client = new ImapClient();
        try
        {
            client.Connect("imap.gmail.com", 993, SecureSocketOptions.SslOnConnect);
            client.Authenticate(gmailAddress, appPassword);

            var inbox = client.Inbox;
            inbox.Open(FolderAccess.ReadOnly);

            // IMAP SINCE is date-granular; subtract a day so same-day resets are included.
            var query = SearchQuery.SubjectContains("Password Reset")
                .And(SearchQuery.DeliveredAfter(requestedAtUtc.Date.AddDays(-1)));
            if (!string.IsNullOrWhiteSpace(recipient))
            {
                query = query.And(SearchQuery.ToContains(recipient));
            }

            var uids = inbox.Search(query);
            for (var i = uids.Count - 1; i >= 0; i--)
            {
                var message = inbox.GetMessage(uids[i]);
                if (message.Date.UtcDateTime < requestedAtUtc.AddMinutes(-2))
                {
                    continue;
                }

                var body = message.TextBody;
                if (string.IsNullOrWhiteSpace(body))
                {
                    body = StripHtml(message.HtmlBody ?? "");
                }

                var match = TemporaryPasswordPattern.Match(body ?? "");
                if (match.Success)
                {
                    return match.Groups[1].Value;
                }
            }

            return null;
        }
        catch
        {
            return null;
        }
        finally
        {
            try
            {
                if (client.IsConnected)
                {
                    client.Disconnect(true);
                }
            }
            catch
            {
                // best-effort teardown
            }
        }
    }

    private static string StripHtml(string html)
    {
        var withoutTags = HtmlTagPattern.Replace(html, " ");
        return WebUtility.HtmlDecode(withoutTags);
    }

    // Links are click-tracking redirects (SendGrid), so a link is identified by its anchor text.
    private static readonly Regex AnchorPattern = new(
        "<a\\b[^>]*href=[\"']([^\"']+)[\"'][^>]*>(.*?)</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex UrlPattern = new(@"https?://[^\s""'<>]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Polls the inbox for an email to <paramref name="recipient"/> whose subject contains
    /// <paramref name="subjectContains"/>, sent after <paramref name="sentAfterUtc"/>. Returns null on timeout.
    /// </summary>
    public static ReceivedEmail? FetchEmail(
        string gmailAddress,
        string appPassword,
        string subjectContains,
        string recipient,
        DateTime sentAfterUtc,
        double timeoutSeconds = 120,
        double pollSeconds = 5)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (true)
        {
            var email = TryFetchEmailOnce(gmailAddress, appPassword, subjectContains, recipient, sentAfterUtc);
            if (email is not null || DateTime.UtcNow >= deadline)
            {
                return email;
            }

            Shoppix.MobileApp.Automation.Support.RateLimit.KeepAliveSleep(TimeSpan.FromSeconds(pollSeconds));
        }
    }

    private static ReceivedEmail? TryFetchEmailOnce(string gmailAddress, string appPassword, string subjectContains, string recipient, DateTime sentAfterUtc)
    {
        using var client = new ImapClient();
        try
        {
            client.Connect("imap.gmail.com", 993, SecureSocketOptions.SslOnConnect);
            client.Authenticate(gmailAddress, appPassword);
            var inbox = client.Inbox;
            inbox.Open(FolderAccess.ReadOnly);

            var query = SearchQuery.SubjectContains(subjectContains)
                .And(SearchQuery.ToContains(recipient))
                .And(SearchQuery.DeliveredAfter(sentAfterUtc.Date.AddDays(-1)));
            var uids = inbox.Search(query);
            for (var i = uids.Count - 1; i >= 0; i--)
            {
                var message = inbox.GetMessage(uids[i]);
                if (message.Date.UtcDateTime < sentAfterUtc.AddMinutes(-2))
                {
                    continue;
                }

                var html = message.HtmlBody ?? "";
                var text = message.TextBody ?? StripHtml(html);
                var links = AnchorPattern.Matches(html)
                    .Select(m => new EmailLink(
                        WebUtility.HtmlDecode(HtmlTagPattern.Replace(m.Groups[2].Value, " ")).Trim(),
                        WebUtility.HtmlDecode(m.Groups[1].Value)))
                    .Concat(UrlPattern.Matches(text).Select(m => new EmailLink("", m.Value)))
                    .Where(l => l.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    .Distinct()
                    .ToList();
                return new ReceivedEmail(message.Subject ?? "", message.To.ToString(), text, links);
            }

            return null;
        }
        catch
        {
            return null;
        }
        finally
        {
            try
            {
                if (client.IsConnected)
                {
                    client.Disconnect(true);
                }
            }
            catch
            {
                // best-effort teardown
            }
        }
    }
}

public sealed record EmailLink(string Text, string Url);

public sealed record ReceivedEmail(string Subject, string To, string Text, IReadOnlyList<EmailLink> Links);
