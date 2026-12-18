using System.Diagnostics;

namespace Shoppix.MobileApp.Automation.Core;

/// <summary>
/// Picks the local Android device for the run from the profile's "devices" list:
/// ANDROID_UDID (env) when set, otherwise the first listed device that adb reports as connected.
/// </summary>
public static class DeviceSelector
{
    public static LocalDevice Select(IReadOnlyList<LocalDevice> known, string? requestedUdid)
    {
        var connected = ConnectedUdids();

        if (!string.IsNullOrWhiteSpace(requestedUdid))
        {
            var udid = requestedUdid.Trim();
            if (!connected.Contains(udid))
            {
                throw new InvalidOperationException(
                    $"ANDROID_UDID '{udid}' is not connected/authorised. adb devices: {Describe(connected)}");
            }

            return known.FirstOrDefault(d => d.Udid == udid)
                   ?? throw new InvalidOperationException(
                       $"ANDROID_UDID '{udid}' is not in the profile's \"devices\" list; add its udid and platformVersion.");
        }

        var match = known.Where(d => connected.Contains(d.Udid)).ToList();
        if (match.Count == 0)
        {
            throw new InvalidOperationException(
                $"None of the profile devices ({string.Join(", ", known.Select(d => d.Udid))}) is connected/authorised. " +
                $"adb devices: {Describe(connected)}");
        }

        if (match.Count > 1)
        {
            Console.WriteLine(
                $"[device] {match.Count} known devices connected; using {match[0].Udid}. Set ANDROID_UDID to pick another.");
        }

        return match[0];
    }

    private static string Describe(IReadOnlyCollection<string> connected) =>
        connected.Count == 0 ? "(none)" : string.Join(", ", connected);

    /// <summary>Serials in the "device" state (unauthorised/offline devices are excluded).</summary>
    private static HashSet<string> ConnectedUdids()
    {
        var psi = new ProcessStartInfo
        {
            FileName = "adb",
            Arguments = "devices",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        string output;
        try
        {
            using var process = Process.Start(psi)
                                ?? throw new InvalidOperationException("Could not start adb.");
            output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(15000);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException($"adb is not available: {ex.Message}", ex);
        }

        return output
            .Split('\n')
            .Skip(1)
            .Select(l => l.Trim().Split('\t', ' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length >= 2 && p[1] == "device")
            .Select(p => p[0])
            .ToHashSet();
    }
}
