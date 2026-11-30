using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UniversalServerSelector;

/// <summary>Settings for one game.</summary>
public sealed class GameSettings
{
    /// <summary>Limit the firewall rules to the game's exe so other games and apps aren't affected.</summary>
    public bool OnlyThisGame { get; set; } = true;

    /// <summary>An exe the user picked by hand; null means find it automatically.</summary>
    public string? ExePath { get; set; }
}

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

    /// <summary>Check GitHub for a newer version when the app starts.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>The game shown when the app opens.</summary>
    public string SelectedGame { get; set; } = "deadlock";

    /// <summary>Per-game settings, by game id.</summary>
    public Dictionary<string, GameSettings> Games { get; set; } = new();

    // Deadlock-only settings from v0.4.x / v0.5.0; read once and moved into Games["deadlock"].
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? OnlyDeadlock { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeadlockExe { get; set; }

    /// <summary>The settings for a game, created (and migrated for Deadlock) on first use.</summary>
    public GameSettings ForGame(string gameId)
    {
        if (!Games.TryGetValue(gameId, out var game))
        {
            game = new GameSettings();
            if (gameId == "deadlock")
            {
                if (OnlyDeadlock is { } only) game.OnlyThisGame = only;
                game.ExePath = DeadlockExe;
            }
            Games[gameId] = game;
        }
        if (gameId == "deadlock")
        {
            OnlyDeadlock = null;
            DeadlockExe = null;
        }
        return game;
    }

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
