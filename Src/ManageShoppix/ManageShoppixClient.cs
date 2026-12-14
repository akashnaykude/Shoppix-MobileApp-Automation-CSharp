using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>
/// HTTP client for the Manage Shoppix API (the backend of the admin website). One instance per run; on 401 it logs in
/// again once. New areas (vouchers, waiting list, notifications...) get their own class on top of this client.
/// </summary>
public sealed class ManageShoppixClient : IDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ManageShoppixSettings _settings;
    private readonly ManageShoppixAuth _auth;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(120) };
    private readonly SemaphoreSlim _loginGate = new(1, 1);
    private ApiHeaders? _headers;

    public ManageShoppixClient(ManageShoppixSettings settings, Action<string> log)
    {
        _settings = settings;
        Log = log;
        _auth = new ManageShoppixAuth(settings, log);
    }

    public Action<string> Log { get; }

    public SurveysApi Surveys => new(this);

    public BulkLoadApi BulkLoad => new(this);

    public WaitingListApi WaitingList => new(this);

    public Task LoginAsync(bool force) => EnsureHeadersAsync(null, force);

    public async Task<T> SendAsync<T>(HttpMethod method, string path, object? body = null)
    {
        var response = await SendRawAsync(method, path, body);
        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"{method} {path} -> {(int)response.StatusCode}: {text}", null,
                response.StatusCode);
        }

        return string.IsNullOrWhiteSpace(text) ? default! : JsonSerializer.Deserialize<T>(text, Json)!;
    }

    internal async Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string path, object? body)
    {
        var headers = await EnsureHeadersAsync(null);
        var response = await _http.SendAsync(Build(headers, method, path, body));
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            Log("API said 401, logging in again.");
            response.Dispose();
            headers = await EnsureHeadersAsync(rejectedToken: headers.Token);
            response = await _http.SendAsync(Build(headers, method, path, body));
        }

        return response;
    }

    private HttpRequestMessage Build(ApiHeaders headers, HttpMethod method, string path, object? body)
    {
        var request = new HttpRequestMessage(method, _settings.ApiBaseUri + path);
        request.Headers.Authorization = new("Bearer", headers.Token);
        request.Headers.Add("Ocp-Apim-Subscription-Key", headers.SubscriptionKey);
        request.Headers.Add("x-api-version", headers.ApiVersion);
        request.Headers.Add("countrycode", headers.CountryCode);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        }

        return request;
    }

    /// <summary>
    /// Current headers, logging in when they are missing or about to expire, or when <paramref name="rejectedToken"/>
    /// is still the current token (after a 401). One login at a time: parallel calls share it (Chrome cannot open the
    /// same profile twice).
    /// </summary>
    private async Task<ApiHeaders> EnsureHeadersAsync(string? rejectedToken, bool force = false)
    {
        await _loginGate.WaitAsync();
        try
        {
            if (force || _headers is null || _headers.ExpiresAt <= DateTimeOffset.UtcNow.AddMinutes(2)
                || (rejectedToken is not null && _headers.Token == rejectedToken))
            {
                _headers = await _auth.GetHeadersAsync(force || rejectedToken is not null);
            }

            return _headers;
        }
        finally
        {
            _loginGate.Release();
        }
    }

    public void Dispose()
    {
        _http.Dispose();
        _loginGate.Dispose();
    }
}
