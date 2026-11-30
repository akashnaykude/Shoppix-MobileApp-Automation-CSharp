namespace Shoppix.MobileApp.Automation.Core;

/// <summary>Resolves the latest APK under a dated build folder. Mirrors src/core/apk_resolver.py.</summary>
public static class ApkResolver
{
    public static string ResolveLatestApk(string baseFolder, string apkName)
    {
        if (!Directory.Exists(baseFolder))
        {
            throw new DirectoryNotFoundException($"APK base folder not found: {baseFolder}");
        }

        var subfolders = Directory.GetDirectories(baseFolder);
        if (subfolders.Length == 0)
        {
            throw new FileNotFoundException($"No dated folders found under: {baseFolder}");
        }

        var latest = subfolders
            .OrderByDescending(p => Directory.GetLastWriteTimeUtc(p))
            .First();

        var nameToken = Path.GetFileNameWithoutExtension(apkName);
        var apks = Directory.GetFiles(latest, "*.apk")
            .Where(p => string.IsNullOrEmpty(nameToken)
                || Path.GetFileNameWithoutExtension(p).Contains(nameToken, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (apks.Count == 0)
        {
            throw new FileNotFoundException(
                $"No matching .apk found in latest folder: {latest} (expected name containing '{nameToken}')");
        }

        if (apks.Count > 1)
        {
            var names = string.Join(", ", apks.Select(Path.GetFileName));
            throw new InvalidOperationException(
                $"Multiple matching .apk files found in latest folder: {latest} ({names}). Keep only one build APK.");
        }

        return apks[0];
    }
}
