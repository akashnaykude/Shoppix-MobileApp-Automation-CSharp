using System.Text.Json;
using Microsoft.Data.SqlClient;
using Shoppix.MobileApp.Automation.ManageShoppix;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Test data of the Rewards accounts, outside the app: tokens (Manage Shoppix bulk incentives), surveys that earn
/// scratchcards (Manage Shoppix + Tivian 5465) and the 4-day redeem lock after a device change (Incentive DB, only when the
/// app showed its error).
/// </summary>
public static class RewardsData
{
    private static readonly Dictionary<string, string> AppUserIds = new(StringComparer.OrdinalIgnoreCase);

    // App user ids never change: kept across runs so token top-ups and survey assignments need no Profile DB read
    // (the DB firewall allows only some networks).
    private static string IdsFile => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", "app_user_ids.json");

    public static string AppUserId(string email)
    {
        lock (AppUserIds)
        {
            if (AppUserIds.Count == 0 && File.Exists(IdsFile))
            {
                try
                {
                    foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(IdsFile)) ?? new())
                    {
                        AppUserIds[key] = value;
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException)
                {
                    // read again from the DB
                }
            }

            if (!AppUserIds.TryGetValue(email, out var id))
            {
                id = AppUserLookup.AppUserIdAsync(email).GetAwaiter().GetResult();
                AppUserIds[email] = id;
                try
                {
                    File.WriteAllText(IdsFile, JsonSerializer.Serialize(AppUserIds, new JsonSerializerOptions { WriteIndented = true }));
                }
                catch (IOException)
                {
                    // another run writes it
                }
            }

            return id;
        }
    }

    /// <summary>Gives the account <paramref name="tokens"/> tokens (shown in Tokens history as a "Lottery By Akash" credit).</summary>
    public static void AddTokens(string email, long tokens)
    {
        var result = RateLimit.KeepAliveWhile(BulkLoadApi.AddTokensAsync(new[] { AppUserId(email) }, tokens));
        if (result.SuccessfulUserCount != 1)
        {
            throw new InvalidOperationException($"Adding {tokens} tokens to {email} failed ({result.FailedRecordCount} rows failed)");
        }

        Console.WriteLine($"Added {tokens} tokens to {email}");
    }

    /// <summary>Assigns <paramref name="count"/> surveys (Tivian 5465, 10 tokens and 1 scratchcard each) to the account.</summary>
    public static void AssignSurveys(string email, int count)
    {
        var assignment = RateLimit.KeepAliveWhile(SurveyAssigner.AssignAsync(new[] { AppUserId(email) }, count));
        Console.WriteLine($"Assigned {count} surveys to {email} in {assignment.Elapsed.TotalSeconds:0} s");
    }

    /// <summary>
    /// Ends the 4-day redeem lock after a device change: DeviceChangedDateTime = now - 5 days for this app user only
    /// (exactly one row, else rolled back). Old and new values are logged.
    /// </summary>
    public static void ResetDeviceChange(string email)
    {
        var id = AppUserId(email);
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = Env("STAGE_DB_SERVER"),
            InitialCatalog = "stage-shoppix-i-db",
            UserID = Env("INCENTIVE_DB_USER"),
            Password = Env("INCENTIVE_DB_PASSWORD"),
            Encrypt = true,
            ConnectTimeout = 15,
        };

        using var connection = new SqlConnection(builder.ConnectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var read = new SqlCommand("SELECT DeviceChangedDateTime FROM AppUserDetails WHERE AppUserId = @id", connection, transaction);
        read.Parameters.AddWithValue("@id", Guid.Parse(id));
        var before = read.ExecuteScalar();

        var value = DateTimeOffset.UtcNow.AddDays(-5).ToOffset(TimeSpan.FromHours(1));
        using var update = new SqlCommand("UPDATE AppUserDetails SET DeviceChangedDateTime = @value WHERE AppUserId = @id",
            connection, transaction);
        update.Parameters.AddWithValue("@value", value);
        update.Parameters.AddWithValue("@id", Guid.Parse(id));
        var rows = update.ExecuteNonQuery();
        if (rows != 1)
        {
            transaction.Rollback();
            throw new InvalidOperationException($"Device change reset of {email} would change {rows} rows: rolled back");
        }

        transaction.Commit();
        Console.WriteLine($"Device change reset for {email} ({id}): DeviceChangedDateTime {before} -> {value:yyyy-MM-dd HH:mm:ss zzz}");
    }

    private static string Env(string key) =>
        Environment.GetEnvironmentVariable(key) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"{key} is missing in .env.");
}
