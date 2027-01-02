using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Shoppix.MobileApp.Automation.Core;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// The one test Facebook account (FB_EMAIL / FB_PASSWORD in .env) and the Facebook-only Shoppix account the Continue with
/// email tests make with it (Docs/Settings/ContinueWithEmail_discovery.md, agreed with the user 30/12/2026):
/// <list type="bullet">
/// <item>A Facebook registration takes the Facebook email as the Shoppix login email and the app locks it. That email is
/// also the Android local rewards account's email, so for the time of the test the rewards account gets a + alias
/// (<see cref="FreeFacebookEmail"/>) and gets it back once the Facebook account is deleted (<see cref="Restore"/>). The swap is
/// written to artifacts/state/fb_email_swap.json, so a run that stops half way is put right by the next run.</item>
/// <item>A Facebook account can be linked to one Shoppix account only: one still linked to an active test account is
/// unlinked with the user's statement (UPDATE AppUser SET FacebookEmail = NULL, FaceBookId = NULL).</item>
/// <item>The verify email link is confirmed through the API the verifyemail web page calls (<see cref="VerifyEmail"/>).</item>
/// </list>
/// stage-shoppix-p-db with PROFILE_DB_USER / PROFILE_DB_PASSWORD; office network / VPN.
/// </summary>
public static class FacebookAccount
{
    private const string VerifyApi = "https://staging-api.shoppixapp.com/api/shoppixpublic/me/valid_email";
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>
    /// Second test Facebook account (FB2_EMAIL / FB2_PASSWORD, user 31/12/2026) for Android BrowserStack, so the Chrome logins there
    /// do not add to the first account's login count (captcha). FB_ACCOUNT=1|2 forces one.
    /// </summary>
    public static bool UsesSecond => Environment.GetEnvironmentVariable("FB_ACCOUNT") switch
    {
        "2" => true,
        "1" => false,
        _ => TestHost.Platform == MobilePlatform.Android && string.IsNullOrEmpty(Hooks.LocalUdid)
             && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FB2_EMAIL")),
    };

    public static string Email => Env(UsesSecond ? "FB2_EMAIL" : "FB_EMAIL");

    public static string Password => Env(UsesSecond ? "FB2_PASSWORD" : "FB_PASSWORD");

    private static string SwapFile => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", "fb_email_swap.json");

    public sealed record Row(string Id, string? Email, string? TemporaryEmail, string? ShoppixEmail, string? FacebookEmail, int Status);

    /// <summary>The active Shoppix account linked to the test Facebook account (null when none).</summary>
    public static Row? LinkedAccount()
    {
        // A Facebook account made on a phone number gives Shoppix no email (FB2, run cwe_abs8): the test types it, so the row
        // has the Facebook id with the typed email as login email and maybe no FacebookEmail.
        using var command = Command(
            "SELECT CAST(Id AS varchar(36)), Email, TemporaryEmail, ShoppixEmail, FacebookEmail, AccountStatus FROM AppUser " +
            "WHERE (FacebookEmail = @fb OR (Email = @fb AND FaceBookId IS NOT NULL)) AND AccountStatus <> 1");
        command.Parameters.AddWithValue("@fb", Email);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadRow(reader) : null;
    }

    public static Row? Read(string appUserId)
    {
        using var command = Command(
            "SELECT CAST(Id AS varchar(36)), Email, TemporaryEmail, ShoppixEmail, FacebookEmail, AccountStatus FROM AppUser WHERE Id = @id");
        command.Parameters.AddWithValue("@id", Guid.Parse(appUserId));
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadRow(reader) : null;
    }

    /// <summary>
    /// Makes the Facebook email free for a new Facebook registration: unlinks the Facebook account from an active Shoppix
    /// account (only one made by these tests is expected) and gives the account whose login email is the Facebook email a
    /// + alias. Returns what was changed (for the log).
    /// </summary>
    public static string FreeFacebookEmail()
    {
        if (!Restore())
        {
            // The old swap is still pending: a new swap would overwrite its record and the rewards account would keep the alias.
            throw new InvalidOperationException($"{Email} is still used by an active account and an earlier swap is not restored yet ({SwapFile})");
        }

        var changes = new List<string>();
        if (LinkedAccount() is { } linked)
        {
            using var unlink = Command("UPDATE AppUser SET FacebookEmail = NULL, FaceBookId = NULL WHERE Id = @id");
            unlink.Parameters.AddWithValue("@id", Guid.Parse(linked.Id));
            unlink.ExecuteNonQuery();
            changes.Add($"Facebook unlinked from {linked.Email} ({linked.Id})");
        }

        using var find = Command("SELECT CAST(Id AS varchar(36)) FROM AppUser WHERE Email = @fb AND AccountStatus <> 1");
        find.Parameters.AddWithValue("@fb", Email);
        if (find.ExecuteScalar() is string ownerId)
        {
            var alias = SwapAlias();
            Directory.CreateDirectory(Path.GetDirectoryName(SwapFile)!);
            File.WriteAllText(SwapFile, JsonSerializer.Serialize(new { Id = ownerId, Email, Alias = alias }));
            using var swap = Command("UPDATE AppUser SET Email = @alias WHERE Id = @id AND Email = @fb");
            swap.Parameters.AddWithValue("@alias", alias);
            swap.Parameters.AddWithValue("@id", Guid.Parse(ownerId));
            swap.Parameters.AddWithValue("@fb", Email);
            try
            {
                if (swap.ExecuteNonQuery() != 1)
                {
                    throw new InvalidOperationException($"The login email of {ownerId} could not be swapped");
                }
            }
            catch
            {
                File.Delete(SwapFile);
                throw;
            }
            changes.Add($"login email of {ownerId} set to {alias} until the Facebook account is deleted");
        }

        var summary = changes.Count == 0 ? "Facebook email already free" : string.Join("; ", changes);
        Console.WriteLine(summary);
        return summary;
    }

    /// <summary>
    /// Gives the swapped account its email back once no active account uses the Facebook email any more (the Facebook
    /// account was deleted). Safe to call any time; true when nothing is left to restore.
    /// </summary>
    public static bool Restore()
    {
        if (!File.Exists(SwapFile))
        {
            return true;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(SwapFile));
        var id = doc.RootElement.GetProperty("Id").GetString()!;
        var email = doc.RootElement.GetProperty("Email").GetString()!;
        var alias = doc.RootElement.GetProperty("Alias").GetString()!;
        using var busy = Command("SELECT COUNT(*) FROM AppUser WHERE Email = @email AND AccountStatus <> 1");
        busy.Parameters.AddWithValue("@email", email);
        if ((int)busy.ExecuteScalar()! > 0)
        {
            Console.WriteLine($"WARNING: {email} is still the login email of an active account: {id} keeps {alias} for now");
            return false;
        }

        using var restore = Command("UPDATE AppUser SET Email = @email WHERE Id = @id AND Email = @alias");
        restore.Parameters.AddWithValue("@email", email);
        restore.Parameters.AddWithValue("@id", Guid.Parse(id));
        restore.Parameters.AddWithValue("@alias", alias);
        var rows = restore.ExecuteNonQuery();
        File.Delete(SwapFile);
        Console.WriteLine(rows == 1 ? $"Login email of {id} restored to {email}" : $"Login email of {id} was not {alias} any more (left as it is)");
        return true;
    }

    /// <summary>
    /// Confirms the newest "Verify Email" mail to <paramref name="recipient"/> like its link does: the click-tracking link
    /// leads to the verifyemail page with a token, which posts it to the public API. Returns the HTTP status (204 = done).
    /// </summary>
    public static (int Status, string Detail) VerifyEmail(string recipient, DateTime sentAfterUtc)
    {
        var mail = GmailReader.FetchEmail(TestHost.GmailAddress, TestHost.GmailAppPassword, "Verify Email", recipient, sentAfterUtc, timeoutSeconds: 90, pollSeconds: 3);
        if (mail is null)
        {
            return (0, $"no \"Verify Email\" mail to {recipient}");
        }

        var link = mail.Links.FirstOrDefault(l => l.Text.Contains("verify", StringComparison.OrdinalIgnoreCase))?.Url;
        if (link is null)
        {
            return (0, "the mail has no \"Verify email\" link");
        }

        using var landing = Http.GetAsync(link).GetAwaiter().GetResult();
        var landed = landing.RequestMessage?.RequestUri?.ToString() ?? "";
        var token = Regex.Match(landed, "[?&]token=([^&]+)").Groups[1].Value;
        if (token.Length == 0)
        {
            return (0, $"the link did not lead to the verify page ({landed})");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, VerifyApi) { Content = new StringContent("") };
        request.Headers.TryAddWithoutValidation("authorization", Uri.UnescapeDataString(token));
        request.Headers.TryAddWithoutValidation("X-API-Version", "v12.0.0");
        request.Headers.TryAddWithoutValidation("CountryCode", "gb");
        using var response = Http.SendAsync(request).GetAwaiter().GetResult();
        var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        return ((int)response.StatusCode, body.Length > 200 ? body[..200] : body);
    }

    /// <summary>
    /// Undoes a Facebook link a test made by mistake on <paramref name="loginEmail"/> (run fx1_L_settings 01/01/2027: the
    /// Redmi Facebook app logged in at once instead of offering Cancel, so the cancel test linked the login account and
    /// Settings lost its "Continue with Facebook" row). Uses the user's unlink statement; only for our test accounts.
    /// </summary>
    public static bool UnlinkIfLinked(string loginEmail)
    {
        using var find = Command("SELECT CAST(Id AS varchar(36)) FROM AppUser WHERE Email = @email AND FaceBookId IS NOT NULL AND AccountStatus <> 1");
        find.Parameters.AddWithValue("@email", loginEmail);
        if (find.ExecuteScalar() is not string id)
        {
            return false;
        }

        using var unlink = Command("UPDATE AppUser SET FacebookEmail = NULL, FaceBookId = NULL WHERE Id = @id");
        unlink.Parameters.AddWithValue("@id", Guid.Parse(id));
        unlink.ExecuteNonQuery();
        Console.WriteLine($"WARNING: {loginEmail} ({id}) was linked to Facebook by the test: unlinked again");
        return true;
    }

    private static string SwapAlias()
    {
        var at = Email.IndexOf('@');
        return $"{Email[..at]}+fbswap{Email[at..]}";
    }

    private static Row ReadRow(SqlDataReader reader) => new(
        reader.GetString(0),
        reader.IsDBNull(1) ? null : reader.GetString(1),
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetString(3),
        reader.IsDBNull(4) ? null : reader.GetString(4),
        reader.GetInt32(5));

    private static SqlConnection? _connection;

    private static SqlCommand Command(string sql)
    {
        if (_connection is not { State: ConnectionState.Open })
        {
            _connection?.Dispose();
            _connection = new SqlConnection(new SqlConnectionStringBuilder
            {
                DataSource = Env("STAGE_DB_SERVER"),
                InitialCatalog = "stage-shoppix-p-db",
                UserID = Env("PROFILE_DB_USER"),
                Password = Env("PROFILE_DB_PASSWORD"),
                Encrypt = true,
                ConnectTimeout = 20,
            }.ConnectionString);
            _connection.Open();
        }

        return new SqlCommand(sql, _connection) { CommandTimeout = 30 };
    }

    private static string Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"{name} is missing in .env");
}
