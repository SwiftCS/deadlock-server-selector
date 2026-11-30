using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace UniversalServerSelector.Core;

/// <summary>Finds deadlock.exe in the user's Steam libraries and checks whether the game is running.</summary>
[SupportedOSPlatform("windows")]
public static partial class GameLocator
{
    private const string ProcessName = "deadlock";

    public static string? FindDeadlockExe()
    {
        foreach (var library in SteamLibraries())
        {
            var exe = Path.Combine(library, "steamapps", "common", "Deadlock", "game", "bin", "win64", "deadlock.exe");
            if (File.Exists(exe))
                return exe;
        }
        return null;
    }

    public static bool IsValidExe(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && File.Exists(path)
        && string.Equals(Path.GetFileName(path), "deadlock.exe", StringComparison.OrdinalIgnoreCase);

    public static bool IsRunning()
    {
        var processes = Process.GetProcessesByName(ProcessName);
        foreach (var p in processes) p.Dispose();
        return processes.Length > 0;
    }

    private static IEnumerable<string> SteamLibraries()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var steam = (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string)
                    ?? (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string);
        if (string.IsNullOrWhiteSpace(steam))
            yield break;

        steam = steam.Replace('/', '\\');
        if (seen.Add(steam)) yield return steam;

        var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        string text;
        try { text = File.Exists(vdf) ? File.ReadAllText(vdf) : ""; }
        catch (IOException) { text = ""; }

        foreach (Match m in LibraryPath().Matches(text))
        {
            var path = m.Groups[1].Value.Replace(@"\\", @"\");
            if (seen.Add(path)) yield return path;
        }
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex LibraryPath();
}
