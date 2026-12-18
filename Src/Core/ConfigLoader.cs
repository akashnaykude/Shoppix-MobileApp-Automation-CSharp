using System.Text.Json;

namespace Shoppix.MobileApp.Automation.Core;

public sealed class ApkConfig
{
    public string BaseFolder { get; set; } = "";
    public string LatestSubfolderBy { get; set; } = "modified_time";
    public string FixedApkName { get; set; } = "";
}

public sealed class BrowserStackConfig
{
    public string BuildName { get; set; } = "";
    public string ProjectName { get; set; } = "";

    /// <summary>BrowserStack Appium server version ("" = BrowserStack's default).</summary>
    public string AppiumVersion { get; set; } = "";
}

/// <summary>
/// Strongly typed view over a run profile JSON file
/// (configs/profiles/stage.android.local.json etc.).
/// </summary>
public sealed class RunProfile
{
    public string AppiumServer { get; set; } = "";
    public string Platform { get; set; } = "android";
    public string Execution { get; set; } = "local";
    public string? App { get; set; }
    public string? BundleId { get; set; }
    public ApkConfig? Apk { get; set; }
    public BrowserStackConfig? BrowserStack { get; set; }
    public Dictionary<string, object?> Capabilities { get; set; } = new();

    /// <summary>Known local devices; the connected one is picked at run start (see DeviceSelector).</summary>
    public List<LocalDevice> Devices { get; set; } = new();
}

public sealed class LocalDevice
{
    public string Udid { get; set; } = "";
    public string PlatformVersion { get; set; } = "";
    public string Name { get; set; } = "";
}

/// <summary>Loads JSON configuration files. Mirrors src/core/config_loader.py.</summary>
public static class ConfigLoader
{
    public static JsonDocument LoadJson(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Config file missing: {path}");
        }

        return JsonDocument.Parse(File.ReadAllText(path));
    }

    public static RunProfile LoadProfile(string path)
    {
        using var doc = LoadJson(path);
        var root = doc.RootElement;

        var profile = new RunProfile
        {
            AppiumServer = root.TryGetProperty("appium_server", out var server)
                ? server.GetString() ?? ""
                : "",
            Platform = root.TryGetProperty("platform", out var platform)
                ? platform.GetString() ?? "android"
                : "android",
            Execution = root.TryGetProperty("execution", out var execution)
                ? execution.GetString() ?? "local"
                : "local",
            App = root.TryGetProperty("app", out var app) ? app.GetString() : null,
            BundleId = root.TryGetProperty("bundle_id", out var bundleId) ? bundleId.GetString() : null,
        };

        if (root.TryGetProperty("browserstack", out var bstack))
        {
            profile.BrowserStack = new BrowserStackConfig
            {
                BuildName = bstack.TryGetProperty("buildName", out var bn) ? bn.GetString() ?? "" : "",
                ProjectName = bstack.TryGetProperty("projectName", out var pn) ? pn.GetString() ?? "" : "",
                AppiumVersion = bstack.TryGetProperty("appiumVersion", out var av) ? av.GetString() ?? "" : "",
            };
        }

        if (root.TryGetProperty("apk", out var apk))
        {
            profile.Apk = new ApkConfig
            {
                BaseFolder = apk.TryGetProperty("base_folder", out var bf) ? bf.GetString() ?? "" : "",
                LatestSubfolderBy = apk.TryGetProperty("latest_subfolder_by", out var ls) ? ls.GetString() ?? "modified_time" : "modified_time",
                FixedApkName = apk.TryGetProperty("fixed_apk_name", out var fa) ? fa.GetString() ?? "" : "",
            };
        }

        if (root.TryGetProperty("capabilities", out var caps))
        {
            profile.Capabilities = JsonConfig.ToDictionary(caps);
        }

        if (root.TryGetProperty("devices", out var devices) && devices.ValueKind == JsonValueKind.Array)
        {
            foreach (var d in devices.EnumerateArray())
            {
                profile.Devices.Add(new LocalDevice
                {
                    Udid = d.TryGetProperty("udid", out var id) ? id.GetString() ?? "" : "",
                    PlatformVersion = d.TryGetProperty("platformVersion", out var pv) ? pv.GetString() ?? "" : "",
                    Name = d.TryGetProperty("name", out var nm) ? nm.GetString() ?? "" : "",
                });
            }
        }

        return profile;
    }
}
