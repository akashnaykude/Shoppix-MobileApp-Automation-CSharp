namespace Shoppix.MobileApp.Automation.ManageShoppix;

/// <summary>Manage Shoppix (admin website) settings from .env; state files live in artifacts/state (gitignored).</summary>
public sealed class ManageShoppixSettings
{
    public required string SiteUrl { get; init; }
    public required string ApiBaseUri { get; init; }
    public required string Email { get; init; }
    public required string Password { get; init; }
    public required string TokenCachePath { get; init; }
    public required string BrowserProfileDir { get; init; }
    public bool ShowBrowser { get; init; }
    public required string TivianUrl { get; init; }
    public required string TivianBrowserProfileDir { get; init; }
    public required string TivianEmailCounterPath { get; init; }

    /// <summary>One survey assignment at a time on this machine (each run replaces all Tivian 5465 participants).</summary>
    public required string SurveyAssignLockPath { get; init; }

    /// <summary>False in tests: an MFA prompt fails at once instead of waiting up to 4 minutes for the user.</summary>
    public bool AllowMfa { get; init; } = true;

    public static ManageShoppixSettings FromEnvironment(string repoRoot, bool showBrowser = false, bool allowMfa = true)
    {
        var envPath = Path.Combine(repoRoot, ".env");
        if (File.Exists(envPath))
        {
            DotNetEnv.Env.NoClobber().Load(envPath);
        }

        var state = Path.Combine(repoRoot, "artifacts", "state");
        return new ManageShoppixSettings
        {
            SiteUrl = Get("MANAGE_SHOPPIX_URL", "https://stage-shoppix-manage.azurewebsites.net").TrimEnd('/'),
            ApiBaseUri = Get("MANAGE_SHOPPIX_API", "https://stage-shoppix-apim.azure-api.net/api").TrimEnd('/'),
            Email = Get("MANAGE_SHOPPIX_EMAIL"),
            Password = Get("MANAGE_SHOPPIX_PASSWORD"),
            TokenCachePath = Path.Combine(state, "manage_shoppix_token.json"),
            BrowserProfileDir = Path.Combine(state, "manage_shoppix_chrome"),
            ShowBrowser = showBrowser,
            TivianUrl = Get("TIVIAN_URL", "https://test.surveys.shoppixapp.com").TrimEnd('/'),
            TivianBrowserProfileDir = Path.Combine(state, "tivian_chrome"),
            TivianEmailCounterPath = Path.Combine(state, "tivian_email_counter.txt"),
            SurveyAssignLockPath = Path.Combine(state, "survey_assign.lock"),
            AllowMfa = allowMfa,
        };
    }

    /// <summary>Walks up from <paramref name="start"/> to the folder that has the test project.</summary>
    public static string FindRepoRoot(string start)
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Shoppix.MobileApp.Automation.csproj")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException($"Repository root not found above {start}.");
    }

    private static string Get(string key, string? fallback = null) =>
        Environment.GetEnvironmentVariable(key) is { Length: > 0 } value
            ? value
            : fallback ?? throw new InvalidOperationException($"{key} is missing in .env.");
}
