using System.Diagnostics;
using System.Text.Json;
using NUnit.Framework;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Receipt files for upload tests. Receipts come from Tools/Receipts/make_receipt.py (&lt;repo parent&gt;/Receipts/&lt;yyyy-MM-dd&gt;,
/// every file a unique invoice); a file is uploaded once (artifacts/state/receipts_used.json). When today's folder has no
/// unused JPG left, one is generated (~10-30 s). Android local: files reach the gallery with adb push + a media scan.
/// </summary>
public static class ReceiptFiles
{
    private const string DevicePictures = "/sdcard/Pictures/ShoppixTest";
    private const string DeviceDownloads = "/sdcard/Download";

    // Stores whose receipts were approved on stage (discovery 17/12/2026); others may be "Not an approved merchant".
    private static readonly string[] Stores = { "tesco", "asda", "sainsburys", "lidl", "aldi", "morrisons", "amazon", "iceland", "kfc", "ikea" };

    private static string Root => Path.Combine(Directory.GetParent(Hooks.FindProjectRoot())!.FullName, "Receipts");

    private static string Today => Path.Combine(Root, DateTime.Now.ToString("yyyy-MM-dd"));

    private static string UsedPath => Path.Combine(Hooks.FindProjectRoot(), "artifacts", "state", "receipts_used.json");

    private static HashSet<string> Used() => File.Exists(UsedPath)
        ? JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(UsedPath)) ?? new HashSet<string>()
        : new HashSet<string>();

    /// <summary>Marks a receipt file as uploaded, so no later test sends the same invoice.</summary>
    public static void MarkUsed(string path)
    {
        var used = Used();
        used.Add(Path.GetFileName(path));
        Directory.CreateDirectory(Path.GetDirectoryName(UsedPath)!);
        File.WriteAllText(UsedPath, JsonSerializer.Serialize(used));
    }

    /// <summary>An unused receipt of today (".jpg" or ".pdf"), generated when there is none.</summary>
    public static string NextUnused(string extension)
    {
        var used = Used();
        if (Directory.Exists(Today))
        {
            var file = Directory.GetFiles(Today, "*" + extension)
                .Where(f => !used.Contains(Path.GetFileName(f)))
                .OrderBy(f => File.GetLastWriteTimeUtc(f)).FirstOrDefault();
            if (file is not null)
            {
                return file;
            }
        }

        return Generate(extension.TrimStart('.'));
    }

    private static string Generate(string format)
    {
        var store = Stores[Random.Shared.Next(Stores.Length)];
        var script = Path.Combine(Hooks.FindProjectRoot(), "Tools", "Receipts", "make_receipt.py");
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var (code, stdout, stderr) = Run("python", $"\"{script}\" --store {store} --format {format} --days-ago 0", 180);
            var line = stdout.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith('{'));
            if (code == 0 && line is not null && JsonDocument.Parse(line).RootElement.TryGetProperty("path", out var p) &&
                File.Exists(p.GetString()))
            {
                Console.WriteLine($"Receipt generated: {p.GetString()}");
                return p.GetString()!;
            }

            Console.WriteLine($"make_receipt.py attempt {attempt} failed ({code}): {stderr.Split('\n').LastOrDefault(l => l.Trim().Length > 0)}");
        }

        Assert.Fail($"No receipt {format} could be generated (Tools/Receipts/make_receipt.py --store {store})");
        return "";
    }

    /// <summary>The run has no local device (BrowserStack): files come as uploaded media, the camera gets an injected image.</summary>
    public static bool IsCloud => string.IsNullOrEmpty(Hooks.LocalUdid);

    /// <summary>BrowserStack: the receipt JPG uploaded to the gallery / camera roll at session start (Tools/Receipts/bs_media.py).</summary>
    public static string? CloudGalleryFile => Environment.GetEnvironmentVariable("BS_GALLERY_FILE") is { Length: > 0 } f ? f : null;

    private static string? _injectedFor;

    /// <summary>
    /// BrowserStack: the camera shows the generated receipt image of this run (camera image injection, once per session);
    /// false when the run has none (the camera then shows BrowserStack's default image).
    /// </summary>
    public static bool InjectCameraImage()
    {
        var media = Environment.GetEnvironmentVariable("BS_CAMERA_MEDIA");
        var session = TestHost.Driver.SessionId?.ToString();
        if (!IsCloud || string.IsNullOrEmpty(media) || _injectedFor == session)
        {
            return _injectedFor == session && session is not null;
        }

        var args = JsonSerializer.Serialize(new { action = "cameraImageInjection", arguments = new { imageUrl = media } });
        TestHost.Driver.ExecuteScript("browserstack_executor: " + args);
        _injectedFor = session;
        Console.WriteLine($"Camera image injected: {Environment.GetEnvironmentVariable("BS_CAMERA_FILE")}");
        return true;
    }

    /// <summary>
    /// Puts a receipt file on the device: Android local with adb (JPG to Pictures, PDF to Download) + a media scan;
    /// Android BrowserStack with Appium push file (Appium asks the media scanner itself).
    /// </summary>
    public static string PushToDevice(string path)
    {
        var target = (Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase) ? DeviceDownloads : DevicePictures)
                     + "/" + Path.GetFileName(path);
        var udid = Hooks.LocalUdid;
        if (string.IsNullOrEmpty(udid))
        {
            Assert.That(TestHost.Platform, Is.EqualTo(MobilePlatform.Android), "Files can be pushed to Android devices only (iOS: uploaded media)");
            ((OpenQA.Selenium.Appium.Android.AndroidDriver)TestHost.Driver).PushFile(target, new FileInfo(path));
            return target;
        }

        Adb(udid!, $"shell mkdir -p {DevicePictures}");
        var (code, _, err) = Adb(udid!, $"push \"{path}\" {target}");
        Assert.That(code, Is.EqualTo(0), $"adb push {path} failed: {err}");
        Adb(udid!, $"shell am broadcast -a android.intent.action.MEDIA_SCANNER_SCAN_FILE -d file://{target}");
        return target;
    }

    /// <summary>Android local: takes the camera permission away (the app is stopped by Android) or gives it back.</summary>
    /// <remarks>
    /// Android 10 cannot clear "Deny &amp; don't ask again" with adb: after it the prompt never shows again until the app
    /// is reinstalled. The tests never pick it (the known-defect scenario that does is not run).
    /// </remarks>
    public static void SetCameraPermission(bool granted)
    {
        var udid = Hooks.LocalUdid;
        Assert.That(udid, Is.Not.Null.And.Not.Empty, "The camera permission can only be changed on a local Android device (adb)");
        Adb(udid!, $"shell pm {(granted ? "grant" : "revoke")} {TestHost.AppPackage} android.permission.CAMERA");
        if (granted)
        {
            // MIUI leaves the uid app-op at "ignore" after a revoke, and a grant does not undo it: the camera then fails
            // with 'Camera "0" disabled by policy' (19/12/2026).
            Adb(udid!, $"shell appops set --uid {TestHost.AppPackage} CAMERA allow");
            Adb(udid!, $"shell appops set {TestHost.AppPackage} CAMERA allow");
        }
    }

    /// <summary>The camera permission carries USER_FIXED (an earlier "Deny &amp; don't ask again"): Android then never asks.</summary>
    public static bool CameraPermissionFixed()
    {
        var udid = Hooks.LocalUdid;
        if (string.IsNullOrEmpty(udid))
        {
            return false;
        }

        var (_, output, _) = Adb(udid, $"shell dumpsys package {TestHost.AppPackage}");
        return output.Split('\n').Any(l => l.Contains("android.permission.CAMERA: granted=", StringComparison.Ordinal) &&
                                           l.Contains("USER_FIXED", StringComparison.Ordinal));
    }

    /// <summary>Clears Shoppix's data on the local device (logs it out and resets its permissions and first-time tips).</summary>
    public static void ClearAppData()
    {
        var udid = Hooks.LocalUdid;
        Assert.That(udid, Is.Not.Null.And.Not.Empty, "The app data can only be cleared on a local Android device (adb)");
        Adb(udid!, $"shell pm clear {TestHost.AppPackage}");
    }

    /// <summary>Mails a receipt PDF from the test Gmail address (GMAIL_ADDRESS) to a forward address (Tools/Receipts/send_receipt_email.py).</summary>
    public static (int Code, string Output) MailReceipt(string path, string to)
    {
        var script = Path.Combine(Hooks.FindProjectRoot(), "Tools", "Receipts", "send_receipt_email.py");
        var (code, stdout, stderr) = Run("python", $"\"{script}\" --to {to} --file \"{path}\" --subject \"Receipt {Path.GetFileNameWithoutExtension(path)}\"", 120);
        return (code, code == 0 ? stdout : stderr);
    }

    private static (int Code, string Out, string Err) Adb(string udid, string args) => Run("adb", $"-s {udid} {args}", 30);

    internal static (int Code, string Out, string Err) Run(string file, string args, int timeoutSeconds)
    {
        var psi = new ProcessStartInfo(file, args)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Hooks.FindProjectRoot(),
        };
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        using var process = Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeoutSeconds * 1000))
        {
            try
            {
                process.Kill(true);
            }
            catch
            {
                // already gone
            }

            return (-1, stdout.IsCompleted ? stdout.Result : "", "timed out");
        }

        return (process.ExitCode, stdout.Result, stderr.Result);
    }
}
