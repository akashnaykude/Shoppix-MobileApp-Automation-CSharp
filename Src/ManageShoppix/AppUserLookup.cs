using Microsoft.Data.SqlClient;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>Read-only lookup of a Shoppix app user id (Profile DB dbo.AppUser.Id) by its email.</summary>
public static class AppUserLookup
{
    /// <summary>App user ids for a mix of emails (looked up) and app user ids (kept), without duplicates.</summary>
    public static async Task<List<string>> ResolveAsync(IEnumerable<string> emailsOrAppIds, Action<string> log)
    {
        var ids = new List<string>();
        foreach (var user in emailsOrAppIds.Select(u => u.Trim()).Where(u => u.Length > 0))
        {
            if (user.Contains('@'))
            {
                var id = await AppUserIdAsync(user);
                log($"App user {user} = {id}.");
                ids.Add(id);
            }
            else
            {
                ids.Add(Guid.TryParse(user, out _)
                    ? user.ToUpperInvariant()
                    : throw new ArgumentException($"'{user}' is neither an email nor a GUID app user id."));
            }
        }

        return ids.Count > 0
            ? ids.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : throw new ArgumentException("Give at least one user (email or app user id).");
    }

    public static async Task<string> AppUserIdAsync(string email)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = Env("STAGE_DB_SERVER"),
            InitialCatalog = Environment.GetEnvironmentVariable("PROFILE_DB_NAME") is { Length: > 0 } db ? db : "stage-shoppix-p-db",
            UserID = Env("PROFILE_DB_USER"),
            Password = Env("PROFILE_DB_PASSWORD"),
            Encrypt = true,
            ConnectTimeout = 15,
            ApplicationIntent = ApplicationIntent.ReadOnly,
        };

        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            // Until the email is confirmed it is only in TemporaryEmail; ActiveSubmissionEmail is the
            // user's receipt submission address (e.g. ace-cargo@staging.shoppix.me).
            "SELECT DISTINCT TOP 2 CONVERT(varchar(36), Id) FROM dbo.AppUser " +
            "WHERE Email = @email OR ShoppixEmail = @email OR TemporaryEmail = @email " +
            "OR ActiveSubmissionEmail = @email",
            connection);
        command.Parameters.Add("@email", System.Data.SqlDbType.NVarChar, 256).Value = email.Trim();

        var ids = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                ids.Add(reader.GetString(0).ToUpperInvariant());
            }
        }

        return ids.Count switch
        {
            1 => ids[0],
            0 => throw new InvalidOperationException($"No Shoppix app user with email {email}."),
            _ => throw new InvalidOperationException($"More than one Shoppix app user with email {email}; pass --appid instead."),
        };
    }

    private static string Env(string key) =>
        Environment.GetEnvironmentVariable(key) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"{key} is missing in .env.");
}
