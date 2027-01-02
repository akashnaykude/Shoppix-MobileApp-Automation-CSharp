using System.Diagnostics;

namespace Shoppix.MobileApp.Automation.Core;

/// <summary>
/// The Redmi's Facebook app logs in at once once Shoppix was allowed (no Cancel screen), so the Facebook cancel tests
/// could not cancel and one linked the login account (run fx1_L, 01/01/2027). With the app disabled Shoppix opens the
/// Facebook login in the browser, whose close (X) is the cancel - the same flow as on BrowserStack, no Facebook login
/// needed. The Continue with email tests need a real login and keep the app. Agreed with the user 01/01/2027: disabled only
/// while such tests run, enabled again after them, at run end and at process exit. Local devices only.
/// </summary>
public static class FacebookApp
{
    private const string Package = "com.facebook.katana";
    private static bool? _enabled;

    public static void SetEnabled(string? udid, bool enabled)
    {
        if (string.IsNullOrWhiteSpace(udid) || _enabled == enabled)
        {
            return;
        }

        var output = Adb(udid, enabled ? new[] { "pm", "enable", Package } : new[] { "pm", "disable-user", "--user", "0", Package });
        _enabled = enabled;
        Console.WriteLine($"Facebook app on {udid}: {(enabled ? "enabled" : "disabled for the Facebook cancel checks")} ({output.Trim()})");
    }

    /// <summary>Always enables it (run end / exit): an earlier run that was killed may have left it disabled.</summary>
    public static void Restore(string? udid)
    {
        _enabled = null;
        SetEnabled(udid, true);
    }

    private static string Adb(string udid, string[] shellArgs)
    {
        try
        {
            var psi = new ProcessStartInfo { FileName = "adb", RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in new[] { "-s", udid, "shell" }.Concat(shellArgs))
            {
                psi.ArgumentList.Add(a);
            }

            using var process = Process.Start(psi);
            if (process is null)
            {
                return "";
            }

            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit(10000);
            return output;
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }
}
