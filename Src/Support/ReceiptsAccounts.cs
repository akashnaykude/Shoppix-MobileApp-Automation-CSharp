using System.Text.Json;
using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>The accounts the Receipts scenarios use.</summary>
public enum ReceiptsAccountKind
{
    /// <summary>Receipts of every status, reject reason and submit type; read only.</summary>
    History,

    /// <summary>Gets a camera photo and a generated JPG every run.</summary>
    Upload,

    /// <summary>Never submitted a receipt ("No Receipts Yet!"); never upload with it.</summary>
    Empty,
}

/// <summary>
/// Receipts test accounts of the run target (artifacts/state/receipts_accounts.&lt;RUN_PROFILE&gt;.json, gitignored):
/// {"History": {"Email": "...", "Password": "..."}, "Upload": {...}, "Empty": {...}}. Without an "Empty" entry the
/// Notifications empty account of the target is used (it never submitted a receipt either).
/// </summary>
public static class ReceiptsAccounts
{
    private sealed record Entry(string Email, string Password);

    private sealed record FileContent(Entry? History, Entry? Upload, Entry? Empty);

    private static string Profile =>
        (Environment.GetEnvironmentVariable("RUN_PROFILE") is { Length: > 0 } profile ? profile : "stage.android.local").Trim();

    public static string FilePath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"receipts_accounts.{Profile}.json");

    public static (string Email, string Password) Load(ReceiptsAccountKind kind)
    {
        Assert.That(File.Exists(FilePath), Is.True,
            $"Receipts test accounts missing: create {FilePath} with {{\"History\": {{\"Email\": \"...\", \"Password\": \"...\"}}, \"Upload\": {{...}}}}");
        var content = Read();
        var entry = kind switch
        {
            ReceiptsAccountKind.History => content?.History,
            ReceiptsAccountKind.Upload => content?.Upload,
            _ => content?.Empty,
        };
        if (kind == ReceiptsAccountKind.Empty && entry is not { Email.Length: > 0 } && NotificationsAccount.Exists(empty: true))
        {
            var empty = NotificationsAccount.Load(empty: true);
            return (empty.Email, empty.Password);
        }

        Assert.That(entry is { Email.Length: > 0, Password.Length: > 0 }, Is.True, $"{FilePath} has no {kind} Email / Password");
        return (entry!.Email, entry.Password);
    }

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };

    private static FileContent? Read() =>
        JsonSerializer.Deserialize<FileContent>(File.ReadAllText(FilePath).TrimStart('\uFEFF'), Options);

    /// <summary>Stores a new empty account (registered when the stored one got a receipt).</summary>
    public static void SaveEmpty(string email, string password)
    {
        var content = (File.Exists(FilePath) ? Read() : null) ?? new FileContent(null, null, null);
        content = content with { Empty = new Entry(email, password) };
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(content, Options));
    }

    private static string HintsPath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", $"receipts_hints.{Profile}.json");

    /// <summary>A value an earlier run found (e.g. the row of a receipt with a Challenge button), to try it first.</summary>
    public static string? Hint(string name)
    {
        try
        {
            return File.Exists(HintsPath) &&
                   JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(HintsPath))!.TryGetValue(name, out var v) ? v : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static void SaveHint(string name, string value)
    {
        var hints = File.Exists(HintsPath)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(HintsPath)) ?? new Dictionary<string, string>()
            : new Dictionary<string, string>();
        hints[name] = value;
        Directory.CreateDirectory(Path.GetDirectoryName(HintsPath)!);
        File.WriteAllText(HintsPath, JsonSerializer.Serialize(hints, Options));
    }
}
