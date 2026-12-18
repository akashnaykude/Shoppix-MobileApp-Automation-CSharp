using System.Text.Json;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>
/// Waiting List of Manage Shoppix. The app shows the waiting list (no new registration) while the live buyers count is at
/// or above the threshold: threshold 2 = waiting list ON, 2000 = OFF (the normal stage state). Invitations let waiting
/// list users register.
/// </summary>
public sealed class WaitingListApi
{
    public const int OnThreshold = 2;
    public const int OffThreshold = 2000;

    public static readonly string[] AgeRanges =
        ["AllAges", "Age18To24", "Age25To34", "Age35To44", "Age45To54", "Age55To65", "Age65Plus"];

    private readonly ManageShoppixClient _client;

    public WaitingListApi(ManageShoppixClient client) => _client = client;

    public Task<LiveBuyersStatus> GetStatusAsync() =>
        _client.SendAsync<LiveBuyersStatus>(HttpMethod.Get, "/admins/me/thresholdLiveBuyers");

    /// <summary>Sets the live buyers threshold and reads it back.</summary>
    public async Task<LiveBuyersStatus> SetThresholdAsync(int threshold)
    {
        if (threshold < 0)
        {
            throw new ArgumentException("The threshold must be 0 or more.");
        }

        await _client.SendAsync<JsonElement>(HttpMethod.Put, $"/admins/me/updateThresholdValue?threshold={threshold}",
            new { threshold });
        var status = await GetStatusAsync();
        if (status.ThresholdCount != threshold)
        {
            throw new InvalidOperationException($"Threshold is {status.ThresholdCount} after saving {threshold}.");
        }

        _client.Log($"Waiting list {(status.WaitingListOn ? "ON" : "OFF")}: threshold {status.ThresholdCount}, " +
                    $"live buyers {status.LiveBuyersCount}.");
        return status;
    }

    /// <summary>Waiting list users not registered yet (the Invitations page filter).</summary>
    public async Task<IReadOnlyList<string>> GetInviteIdsAsync(string ageRange = "AllAges", string? postcodePrefix = null,
        DateOnly? registeredFrom = null)
    {
        var json = await GetUsersRawAsync(ageRange, postcodePrefix, registeredFrom);
        return json.GetProperty("inviteIds").EnumerateArray().Select(e => e.GetString()!).ToList();
    }

    /// <summary>Invites these waiting list users (invite ids from <see cref="GetInviteIdsAsync"/>), 1000 per call.</summary>
    public async Task InviteAsync(IReadOnlyCollection<string> inviteIds)
    {
        if (inviteIds.Count == 0 || inviteIds.Any(id => !Guid.TryParse(id, out _)))
        {
            throw new ArgumentException("Invitations need at least one GUID invite id.");
        }

        foreach (var batch in inviteIds.Chunk(1000))
        {
            await _client.SendAsync<JsonElement>(HttpMethod.Post, "/admins/me/waitlist/invitations", new { inviteIds = batch });
        }

        _client.Log($"Invitations sent to {inviteIds.Count} waiting list user(s).");
    }

    /// <summary>For tests: waiting list ON for the scope; dispose puts the threshold back to what it was before.</summary>
    public static async Task<WaitingListScope> TurnOnForTestAsync(Action<string>? log = null)
    {
        var settings = ManageShoppixSettings.FromEnvironment(
            ManageShoppixSettings.FindRepoRoot(AppContext.BaseDirectory), allowMfa: false);
        var client = new ManageShoppixClient(settings, log ?? (m => Console.WriteLine($"[ManageShoppix] {m}")));
        // Restore the previous value, never a fixed OFF: stage may have to stay ON (17/12/2026: kept ON against an attack).
        var previous = (await client.WaitingList.GetStatusAsync()).ThresholdCount;
        try
        {
            await client.WaitingList.SetThresholdAsync(OnThreshold);
            return new WaitingListScope(client, previous);
        }
        catch
        {
            await TryRestoreAsync(client, previous);
            client.Dispose();
            throw;
        }
    }

    internal static async Task TryRestoreAsync(ManageShoppixClient client, int threshold)
    {
        try
        {
            await client.WaitingList.SetThresholdAsync(threshold);
        }
        catch (Exception e) when (e is HttpRequestException or InvalidOperationException or TaskCanceledException)
        {
            client.Log($"!!! Could not put the waiting list threshold back to {threshold} ({e.Message}). " +
                       $"Run: .\\Tools\\manage-shoppix.ps1 waiting-list on --threshold {threshold}");
        }
    }

    /// <summary>Waiting list users not registered yet (raw answer).</summary>
    public Task<JsonElement> GetUsersRawAsync(string ageRange = "AllAges", string? postcodePrefix = null,
        DateOnly? registeredFrom = null)
    {
        if (!AgeRanges.Contains(ageRange))
        {
            throw new ArgumentException($"Age range must be one of: {string.Join(", ", AgeRanges)}.");
        }

        var query = $"?ageRange={ageRange}";
        if (!string.IsNullOrWhiteSpace(postcodePrefix))
        {
            query += "&postcodePrefix=" + Uri.EscapeDataString(postcodePrefix.Trim().ToUpperInvariant());
        }

        if (registeredFrom is { } from)
        {
            query += $"&registeredFrom={from:yyyy-MM-dd}";
        }

        return _client.SendAsync<JsonElement>(HttpMethod.Get, "/admins/me/waitlist/users" + query);
    }
}

public sealed record LiveBuyersStatus(int ThresholdCount, int LiveBuyersCount)
{
    public bool WaitingListOn => LiveBuyersCount >= ThresholdCount;
}

/// <summary>Waiting list ON while alive; dispose puts the previous threshold back, also when the test failed.</summary>
public sealed class WaitingListScope : IAsyncDisposable
{
    private readonly int _previousThreshold;

    internal WaitingListScope(ManageShoppixClient client, int previousThreshold)
    {
        Client = client;
        _previousThreshold = previousThreshold;
    }

    public ManageShoppixClient Client { get; }

    public async ValueTask DisposeAsync()
    {
        await WaitingListApi.TryRestoreAsync(Client, _previousThreshold);
        Client.Dispose();
    }
}
