using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace UniversalServerSelector.Core;

/// <summary>Finds a game's exe (Steam libraries, then installed-programs list) and checks whether it's running.</summary>
[SupportedOSPlatform("windows")]
public static partial class GameLocator
{
    public static string? FindExe(GameInfo game)
    {
        var folders = SteamLibraries().Select(lib => Path.Combine(lib, "steamapps", "common", game.SteamFolder))
            .Concat(InstalledFolders(game))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var folder in folders)
        {
            foreach (var sub in game.ExeSubPaths)
            {
                var exe = Path.Combine(folder, sub);
                if (File.Exists(exe))
                    return exe;
            }
        }
        return null;
    }

    public static bool IsValidExe(string? path, GameInfo game) =>
        !string.IsNullOrWhiteSpace(path)
        && File.Exists(path)
        && string.Equals(Path.GetFileName(path), game.ExeName, StringComparison.OrdinalIgnoreCase);

    public static bool IsRunning(GameInfo game)
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(game.ExeName));
        foreach (var p in processes) p.Dispose();
        return processes.Length > 0;
    }

    /// <summary>Install folders from Windows' installed-programs list (covers Battle.net installs), plus the usual default.</summary>
    private static IEnumerable<string> InstalledFolders(GameInfo game)
    {
        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            foreach (var path in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
            {
                using var key = root.OpenSubKey(path);
                if (key is null) continue;
                foreach (var name in key.GetSubKeyNames())
                {
                    using var app = key.OpenSubKey(name);
                    var display = (app?.GetValue("DisplayName") as string)?.Replace("®", "").Replace("™", "").Trim();
                    var location = app?.GetValue("InstallLocation") as string;
                    if (string.IsNullOrWhiteSpace(location) || !string.Equals(display, game.Name, StringComparison.OrdinalIgnoreCase))
                        continue;
                    yield return location.Trim('"');
                }
            }
        }

        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), game.SteamFolder);
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), game.SteamFolder);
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
