using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// The My Profile update reminder ("Have you updated your profile", Docs/Demographics/user_trigger_discovery.md) of a test
/// account: stage-shoppix-d-db dbo.UserTriggers (one row per AppUserId) and the reward it pays (stage-shoppix-i-db
/// dbo.[Transaction]). Only the row of the given test account is read or changed. Access: Azure AD token of the user's
/// wp.numerator.com az login (shared cache artifacts/state/.sql_token_cache.json with Tools/Passive/passive_tool.py), office
/// network / VPN. One connection per database for the whole run (~50-200 ms a query instead of ~2 s a tool start).
/// </summary>
public static class UserTriggers
{
    /// <summary>dbo.UserTriggerType ids.</summary>
    public static readonly IReadOnlyDictionary<string, byte> Types = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
    {
        ["Household"] = 1,
        ["Pets"] = 2,
        ["ProfileUpdate"] = 3,
        ["Employment"] = 4,
        ["ShoppingDetails"] = 5,
    };

    public sealed record State(byte Type, bool Enabled, int Dismissed, int? SecondsSinceDismissed);

    public sealed record Reward(Guid Id, string ReasonCode, string Reason, int Value, int NewBalance);

    private const string Tenant = "957d766b-8558-4771-b48f-a6c9e96a639f";
    private static readonly Dictionary<string, SqlConnection> Connections = new();
    private static string? _token;
    private static DateTimeOffset _tokenExpires;

    private static string TokenFile => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", ".sql_token_cache.json");

    /// <summary>
    /// Sets the reminder of the account. <paramref name="dismissedMinutesAgo"/> null = never dismissed (NULL). The time is
    /// taken from the DB server clock, so the device and PC clocks do not matter. Adds the account's row the first time
    /// (one-time insert agreed with the user 29/12/2026).
    /// </summary>
    public static void Set(string appUserId, byte type, bool enabled, int dismissed, int? dismissedMinutesAgo)
    {
        const string Values = "@type, CASE WHEN @ago IS NULL THEN NULL ELSE DATEADD(MINUTE, -@ago, SYSDATETIMEOFFSET()) END, @count, @enabled";
        var sql =
            "UPDATE dbo.UserTriggers SET TriggerTypeId = @type, IsEnabled = @enabled, CountOfTriggersDismissed = @count, " +
            "LastTriggerDismissedTime = CASE WHEN @ago IS NULL THEN NULL ELSE DATEADD(MINUTE, -@ago, SYSDATETIMEOFFSET()) END " +
            "WHERE AppUserId = @id; " +
            "IF @@ROWCOUNT = 0 INSERT INTO dbo.UserTriggers (AppUserId, TriggerTypeId, LastTriggerDismissedTime, CountOfTriggersDismissed, IsEnabled) " +
            $"VALUES (@id, {Values});";
        using var command = Command("stage-shoppix-d-db", sql);
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = Guid.Parse(appUserId);
        command.Parameters.Add("@type", SqlDbType.TinyInt).Value = type;
        command.Parameters.Add("@enabled", SqlDbType.Bit).Value = enabled;
        command.Parameters.Add("@count", SqlDbType.TinyInt).Value = dismissed;
        command.Parameters.Add("@ago", SqlDbType.Int).Value = (object?)dismissedMinutesAgo ?? DBNull.Value;
        command.ExecuteNonQuery();
        Console.WriteLine($"Update reminder of {appUserId}: type {type}, enabled {enabled}, dismissed {dismissed}x, " +
                          $"last {(dismissedMinutesAgo is { } m ? $"{m} min ago" : "never")}");
    }

    /// <summary>Switches the reminder off (as the app leaves it after the section was saved), so other features see no popup.</summary>
    public static void TurnOff(string appUserId)
    {
        using var command = Command("stage-shoppix-d-db",
            "UPDATE dbo.UserTriggers SET IsEnabled = 0, CountOfTriggersDismissed = 0, LastTriggerDismissedTime = NULL WHERE AppUserId = @id");
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = Guid.Parse(appUserId);
        command.ExecuteNonQuery();
    }

    public static State? Read(string appUserId)
    {
        using var command = Command("stage-shoppix-d-db",
            "SELECT TriggerTypeId, IsEnabled, CountOfTriggersDismissed, " +
            "DATEDIFF(SECOND, LastTriggerDismissedTime, SYSDATETIMEOFFSET()) FROM dbo.UserTriggers WHERE AppUserId = @id");
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = Guid.Parse(appUserId);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new State(reader.GetByte(0), reader.GetBoolean(1), reader.GetByte(2), reader.IsDBNull(3) ? null : reader.GetInt32(3))
            : null;
    }

    /// <summary>The newest token transaction of the account (null when it has none).</summary>
    public static Reward? LastReward(string appUserId)
    {
        using var command = Command("stage-shoppix-i-db",
            "SELECT TOP 1 Id, ReasonCode, Reason, Value, NewBalance FROM dbo.[Transaction] WHERE UserId = @id ORDER BY Date DESC, Id DESC");
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = Guid.Parse(appUserId);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new Reward(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3), reader.GetInt32(4))
            : null;
    }

    private static SqlCommand Command(string database, string sql)
    {
        SqlConnection? connection;
        lock (Connections)
        {
            if (!Connections.TryGetValue(database, out connection) || connection.State != ConnectionState.Open)
            {
                connection?.Dispose();
                connection = new SqlConnection(new SqlConnectionStringBuilder
                {
                    DataSource = Environment.GetEnvironmentVariable("STAGE_DB_SERVER") is { Length: > 0 } server
                        ? server
                        : throw new InvalidOperationException("STAGE_DB_SERVER is missing in .env."),
                    InitialCatalog = database,
                    Encrypt = true,
                    ConnectTimeout = 20,
                }.ConnectionString)
                { AccessToken = Token() };
                try
                {
                    connection.Open();
                }
                catch (SqlException ex)
                {
                    throw new InvalidOperationException($"{database} could not be opened ({ex.Message})" +
                        (ex.Message.Contains("not allowed to access the server", StringComparison.OrdinalIgnoreCase) ? " - not on the office network / VPN?" : ""), ex);
                }

                Connections[database] = connection;
            }
        }

        return new SqlCommand(sql, connection) { CommandTimeout = 30 };
    }

    private static string Token()
    {
        if (_token is not null && _tokenExpires - DateTimeOffset.UtcNow > TimeSpan.FromMinutes(5))
        {
            return _token;
        }

        try
        {
            using var cached = JsonDocument.Parse(File.ReadAllText(TokenFile));
            var expires = DateTimeOffset.FromUnixTimeSeconds((long)cached.RootElement.GetProperty("expires").GetDouble());
            if (expires - DateTimeOffset.UtcNow > TimeSpan.FromMinutes(5))
            {
                (_token, _tokenExpires) = (cached.RootElement.GetProperty("token").GetString(), expires);
                return _token!;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // fetched below
        }

        var (code, output, error) = ReceiptFiles.Run("cmd.exe",
            $"/c az account get-access-token --tenant {Tenant} --resource https://database.windows.net/ --query \"[accessToken, expires_on]\" -o tsv", 60);
        var parts = output.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (code != 0 || parts.Length == 0)
        {
            throw new InvalidOperationException($"az could not give a DB token ({error.Trim()}): run 'az login --tenant {Tenant}' first");
        }

        _token = parts[0];
        _tokenExpires = parts.Length > 1 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var unix)
            ? DateTimeOffset.FromUnixTimeSeconds((long)unix)
            : DateTimeOffset.UtcNow.AddMinutes(30);
        try
        {
            File.WriteAllText(TokenFile, JsonSerializer.Serialize(new { token = _token, expires = (double)_tokenExpires.ToUnixTimeSeconds() }));
        }
        catch (IOException)
        {
            // another run writes it
        }

        return _token;
    }
}
