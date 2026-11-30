namespace UniversalServerSelector.Core;

/// <summary>Where a game's server regions come from.</summary>
public enum RegionSource
{
    /// <summary>Steam's live relay list for the game (GetSDRConfig).</summary>
    SteamRelays,

    /// <summary>Overwatch: official Google Cloud / AWS IP lists plus Blizzard's own ranges.</summary>
    Overwatch,
}

/// <summary>A supported game: how to find it and where its server list comes from.</summary>
/// <param name="Id">Short id used in settings and firewall rule names (letters and digits only).</param>
/// <param name="Badge">Two letters shown in the game switcher.</param>
/// <param name="ExeName">The game's exe; "only affect this game" rules are limited to it.</param>
/// <param name="SteamFolder">Folder under steamapps\common (and the usual install folder name elsewhere).</param>
/// <param name="ExeSubPaths">Where the exe can be inside the game folder, most likely first.</param>
/// <param name="Source">Where the server regions come from.</param>
/// <param name="SdrAppId">Steam app id whose relay list holds the regions (Steam relay games only).</param>
public sealed record GameInfo(
    string Id,
    string Name,
    string ShortName,
    string Badge,
    string ExeName,
    string SteamFolder,
    IReadOnlyList<string> ExeSubPaths,
    RegionSource Source,
    int SdrAppId = 0)
{
    /// <summary>Where the exe lives, for "pick it here" hints.</summary>
    public string ExeFolderHint
    {
        get
        {
            var folder = System.IO.Path.GetDirectoryName(ExeSubPaths[0]);
            return string.IsNullOrEmpty(folder) ? $"your {SteamFolder} folder" : $@"{SteamFolder}\{folder}";
        }
    }

    /// <summary>Who publishes the server list, for status messages.</summary>
    public string SourceName => Source == RegionSource.SteamRelays ? "Steam" : "Google Cloud and AWS";
}

public static class Games
{
    public static readonly GameInfo Deadlock = new(
        "deadlock", "Deadlock", "Deadlock", "DL", "deadlock.exe",
        "Deadlock", new[] { @"game\bin\win64\deadlock.exe" }, RegionSource.SteamRelays, 1422450);

    public static readonly GameInfo CounterStrike2 = new(
        "cs2", "Counter-Strike 2", "CS2", "CS", "cs2.exe",
        "Counter-Strike Global Offensive", new[] { @"game\bin\win64\cs2.exe" }, RegionSource.SteamRelays, 730);

    // Steam installs put Overwatch.exe in the game folder; Battle.net installs use _retail_.
    public static readonly GameInfo Overwatch = new(
        "overwatch", "Overwatch", "Overwatch", "OW", "Overwatch.exe",
        "Overwatch", new[] { "Overwatch.exe", @"_retail_\Overwatch.exe" }, RegionSource.Overwatch);

    public static IReadOnlyList<GameInfo> All { get; } = new[] { Deadlock, CounterStrike2, Overwatch };

    public static GameInfo? ById(string? id) =>
        All.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));
}
