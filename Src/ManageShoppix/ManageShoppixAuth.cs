using System.Text;
using System.Text.Json;
using Microsoft.Playwright;

namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>
/// Gets the Manage Shoppix API headers (bearer token, APIM key, version, country) by letting the real website log in
/// once in Chrome, then caches them until the token expires. The Chrome profile is kept, so later logins are silent
/// (Microsoft "stay signed in"); MFA is only needed when that session expires.
/// </summary>
public sealed class ManageShoppixAuth
{
    private readonly ManageShoppixSettings _settings;
    private readonly Action<string> _log;

    public ManageShoppixAuth(ManageShoppixSettings settings, Action<string> log)
    {
        _settings = settings;
        _log = log;
    }

    public async Task<ApiHeaders> GetHeadersAsync(bool forceLogin = false)
    {
        if (!forceLogin && TryReadCache(out var cached))
        {
            return cached;
        }

        var headers = await LoginInBrowserAsync();
        Directory.CreateDirectory(Path.GetDirectoryName(_settings.TokenCachePath)!);
        await File.WriteAllTextAsync(_settings.TokenCachePath, JsonSerializer.Serialize(headers));
        return headers;
    }

    private bool TryReadCache(out ApiHeaders headers)
    {
        headers = null!;
        if (!File.Exists(_settings.TokenCachePath))
        {
            return false;
        }

        try
        {
            headers = JsonSerializer.Deserialize<ApiHeaders>(File.ReadAllText(_settings.TokenCachePath))!;
            return headers.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(5);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task<ApiHeaders> LoginInBrowserAsync()
    {
        var started = DateTime.Now;
        _log("Logging in to Manage Shoppix in Chrome...");
        using var playwright = await Playwright.CreateAsync();
        await using var context = await playwright.Chromium.LaunchPersistentContextAsync(_settings.BrowserProfileDir,
            new BrowserTypeLaunchPersistentContextOptions
            {
                Channel = "chrome",
                Headless = !_settings.ShowBrowser,
                ViewportSize = new ViewportSize { Width = 1600, Height = 900 },
            });

        var captured = new TaskCompletionSource<ApiHeaders>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Request += async (_, request) =>
        {
            if (!request.Url.StartsWith(_settings.ApiBaseUri, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Dictionary<string, string> all;
            try
            {
                all = await request.AllHeadersAsync();
            }
            catch (PlaywrightException)
            {
                return; // browser is closing
            }

            if (all.TryGetValue("authorization", out var auth) && auth.StartsWith("Bearer ", StringComparison.Ordinal))
            {
                captured.TrySetResult(new ApiHeaders(auth[7..],
                    all.GetValueOrDefault("ocp-apim-subscription-key", ""),
                    all.GetValueOrDefault("x-api-version", ""),
                    all.GetValueOrDefault("countrycode", ""),
                    TokenExpiry(auth[7..])));
            }
        };

        var page = context.Pages.Count > 0 ? context.Pages[0] : await context.NewPageAsync();
        await page.GotoAsync(_settings.SiteUrl + "/#/");

        string? shownMfaNumber = null;
        var deadline = DateTime.Now.AddMinutes(4);
        while (!captured.Task.IsCompleted)
        {
            if (DateTime.Now > deadline)
            {
                throw new TimeoutException($"Manage Shoppix login did not finish in 4 minutes (page: {page.Url}).");
            }

            try
            {
                shownMfaNumber = await StepLoginAsync(page, shownMfaNumber);
            }
            catch (PlaywrightException)
            {
                // The page navigated while we looked at it; look again.
            }

            await Task.WhenAny(captured.Task, Task.Delay(1500));
        }

        var headers = await captured.Task;
        _log($"Logged in ({(DateTime.Now - started).TotalSeconds:0.0} s); token valid until {headers.ExpiresAt.ToLocalTime():HH:mm}.");
        return headers;
    }

    /// <summary>Does the next login action that the current page needs; returns the MFA number already shown.</summary>
    private async Task<string?> StepLoginAsync(IPage page, string? shownMfaNumber)
    {
        if (page.Url.StartsWith(_settings.SiteUrl, StringComparison.OrdinalIgnoreCase))
        {
            var surveyList = page.GetByText("Survey List", new() { Exact = true });
            if (await surveyList.CountAsync() > 0)
            {
                await surveyList.First.ClickAsync();
                return shownMfaNumber;
            }

            var login = page.GetByText("Login", new() { Exact = true });
            if (await login.CountAsync() > 0)
            {
                await login.First.ClickAsync();
            }

            return shownMfaNumber;
        }

        var mfaNumber = page.Locator("#idRichContext_DisplaySign:visible");
        if (await mfaNumber.CountAsync() > 0)
        {
            var number = (await mfaNumber.InnerTextAsync()).Trim();
            // "Don't ask again for N days" is only shown when the tenant allows remembering MFA.
            var rememberMfa = page.Locator("#idChkBx_SAOTCAS_TD:visible");
            if (await rememberMfa.CountAsync() > 0 && !await rememberMfa.IsCheckedAsync())
            {
                await rememberMfa.CheckAsync();
            }

            if (number != shownMfaNumber)
            {
                _log($">>> MFA: open Microsoft Authenticator and enter number {number} (waiting up to 4 min) <<<");
            }

            return number;
        }

        if (await page.Locator("input[type=email]:visible").CountAsync() > 0)
        {
            await page.FillAsync("input[type=email]:visible", _settings.Email);
            await page.Keyboard.PressAsync("Enter");
            return shownMfaNumber;
        }

        var accountTile = page.Locator($"[data-test-id='{_settings.Email}']:visible");
        if (await accountTile.CountAsync() > 0)
        {
            await accountTile.First.ClickAsync();
            return shownMfaNumber;
        }

        var usePassword = page.GetByText("Use my password");
        if (await usePassword.CountAsync() > 0 && await usePassword.First.IsVisibleAsync())
        {
            await usePassword.First.ClickAsync();
            return shownMfaNumber;
        }

        if (await page.Locator("input[type=password]:visible").CountAsync() > 0)
        {
            await page.FillAsync("input[type=password]:visible", _settings.Password);
            await page.Keyboard.PressAsync("Enter");
            return shownMfaNumber;
        }

        if (await page.GetByText("Stay signed in?").CountAsync() > 0)
        {
            var dontShowAgain = page.Locator("#KmsiCheckboxField:visible");
            if (await dontShowAgain.CountAsync() > 0 && !await dontShowAgain.IsCheckedAsync())
            {
                await dontShowAgain.CheckAsync();
            }

            _log("Microsoft 'Stay signed in?': Yes (keeps the session, so later logins skip MFA).");
            await page.ClickAsync("#idSIButton9");
        }

        return shownMfaNumber;
    }

    private static DateTimeOffset TokenExpiry(string jwt)
    {
        var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
        return DateTimeOffset.FromUnixTimeSeconds(doc.RootElement.GetProperty("exp").GetInt64());
    }
}

public sealed record ApiHeaders(string Token, string SubscriptionKey, string ApiVersion, string CountryCode,
    DateTimeOffset ExpiresAt);
