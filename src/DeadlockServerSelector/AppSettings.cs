using System.IO;
using System.Text.Json;

namespace DeadlockServerSelector;

/// <summary>Small settings file in %LOCALAPPDATA%\DeadlockServerSelector.</summary>
public sealed class AppSettings
{
    private static readonly string FilePath = Path.Combine(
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
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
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
