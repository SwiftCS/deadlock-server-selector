using System.IO;
using System.Text.Json;

namespace UniversalServerSelector;

/// <summary>Small settings file in %LOCALAPPDATA%\UniversalServerSelector.</summary>
public sealed class AppSettings
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UniversalServerSelector",
        "settings.json");

    // Where v0.4.x (Deadlock Server Selector) kept its settings.
    private static readonly string LegacyFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DeadlockServerSelector",
        "settings.json");

    /// <summary>Limit the firewall rules to deadlock.exe so other games aren't affected.</summary>
    public bool OnlyDeadlock { get; set; } = true;

    /// <summary>Check GitHub for a newer version when the app starts.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>A deadlock.exe the user picked by hand; null means find it automatically.</summary>
    public string? DeadlockExe { get; set; }

    public static AppSettings Load()
    {
        try
        {
            var path = File.Exists(FilePath) ? FilePath : File.Exists(LegacyFilePath) ? LegacyFilePath : null;
            if (path is not null)
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings();
                if (path == LegacyFilePath) settings.Save(); // carry old settings over to the new folder
                return settings;
            }
        }
        catch (Exception)
        {
            // A broken settings file just falls back to defaults.
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception)
        {
            // Not being able to save settings shouldn't break the app.
        }
    }
}
