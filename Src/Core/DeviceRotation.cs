using System.Diagnostics;

namespace Shoppix.MobileApp.Automation.Core;

/// <summary>
/// Keeps a local Android device with auto-rotate OFF and in portrait. Appium's rotation (UiAutomator2) can leave the
/// device's auto-rotate setting ON, so every exit point of a run puts it back.
/// </summary>
public static class DeviceRotation
{
    public static void DisableAutoRotate(string? udid)
    {
        if (string.IsNullOrWhiteSpace(udid))
        {
            return;
        }

        RunAdb(udid, "settings", "put", "system", "accelerometer_rotation", "0");
        RunAdb(udid, "settings", "put", "system", "user_rotation", "0");
    }

    private static void RunAdb(string udid, params string[] shellArgs)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "adb",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("-s");
            psi.ArgumentList.Add(udid);
            psi.ArgumentList.Add("shell");
            foreach (var arg in shellArgs)
            {
                psi.ArgumentList.Add(arg);
            }

            using var process = Process.Start(psi);
            if (process is null)
            {
                return;
            }

            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            process.WaitForExit(10000);
        }
        catch
        {
            // adb missing / device gone: never break teardown
        }
    }
}
