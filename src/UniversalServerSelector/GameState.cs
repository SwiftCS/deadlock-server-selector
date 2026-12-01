using System.ComponentModel;
using System.Runtime.CompilerServices;
using UniversalServerSelector.Core;

namespace UniversalServerSelector;

/// <summary>
/// Everything the window keeps per game: its region cards (with any changes not applied yet),
/// its current firewall rules, where its exe is, and its "only affect this game" setting.
/// </summary>
public sealed class GameState : INotifyPropertyChanged
{
    private readonly GameSettings _settings;
    private readonly Action _save;
    private string? _exePath;
    private int _iconRequest;

    public GameState(GameInfo info, GameSettings settings, Action save)
    {
        Info = info;
        _settings = settings;
        _save = save;
        ResolveExe();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised when something that changes what Apply would do has changed.</summary>
    public event Action? ScopeChanged;

    public GameInfo Info { get; }
    public string Name => Info.Name;
    public string ShortName => Info.ShortName;
    public string Badge => Info.Badge;

    /// <summary>The game's own icon, read from its exe; null (letters shown instead) when the exe isn't found.</summary>
    public System.Windows.Media.ImageSource? Icon { get; private set; }

    public List<PopItem> Items { get; } = new();
    public Dictionary<string, FirewallManager.BlockRule> Blocked { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string BaseStatus { get; set; } = "";
    public bool Loaded { get; set; }
    public bool Pinged { get; set; }

    public int PendingCount => Items.Count(i => i.IsPending);

    // ---------- Only affect this game ----------

    public bool OnlyThisGame
    {
        get => _settings.OnlyThisGame;
        set
        {
            if (_settings.OnlyThisGame == value) return;
            _settings.OnlyThisGame = value;
            _save();
            NotifyScope();
        }
    }

    public string OnlyLabel => $"Only affect {Name}";
    public string OnlyDescription =>
        $"Blocks apply to {Info.ExeName} only, so other games and apps still use every region. Turn it off to block the regions for every program.";

    public string? ExePath => _exePath;
    public bool ExeFound => _exePath is not null;
    public string ExeStateText => ExeFound ? "FOUND" : "NOT FOUND";
    public string ExeText => _exePath ?? $"Couldn't find {Info.ExeName}. Click Browse and pick it (it's in {Info.ExeFolderHint}).";

    /// <summary>The program new rules are limited to, or null for every program.</summary>
    public string? DesiredProgram => OnlyThisGame ? _exePath : null;

    /// <summary>The program the current rules are limited to (null = every program).</summary>
    public string? RulesProgram => Blocked.Values.FirstOrDefault()?.Program;

    /// <summary>Rules exist but were made for a different scope, so Apply would change them.</summary>
    public bool ScopeNeedsApply => Blocked.Count > 0 && !FirewallManager.SameProgram(RulesProgram, DesiredProgram);

    public string ScopeText => DesiredProgram is not null ? $"{ShortName} only"
        : OnlyThisGame ? $"{ShortName} not found, pick it in Settings"
        : "All programs";

    public void ResolveExe()
    {
        _exePath = GameLocator.IsValidExe(_settings.ExePath, Info) ? _settings.ExePath : GameLocator.FindExe(Info);
        SetIcon(GameIcon.FromExe(_exePath));
        if (Icon is null) _ = LoadSteamIconAsync(++_iconRequest);
        NotifyScope();
    }

    /// <summary>Uses a hand-picked exe, or null to find it automatically again.</summary>
    public void SetExePath(string? path)
    {
        _settings.ExePath = path;
        _save();
        ResolveExe();
    }

    /// <summary>When the exe isn't found, shows the game's Steam icon instead (unless the exe turned up meanwhile).</summary>
    private async Task LoadSteamIconAsync(int request)
    {
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        var icon = await Task.Run(() => GameIcon.FromSteamAsync(Info));
        if (icon is null) return;
        await dispatcher.InvokeAsync(() =>
        {
            if (request == _iconRequest && Icon is null) SetIcon(icon);
        });
    }

    private void SetIcon(System.Windows.Media.ImageSource? icon)
    {
        Icon = icon;
        Notify(nameof(Icon));
    }

    private void NotifyScope()
    {
        Notify(nameof(OnlyThisGame));
        Notify(nameof(ExePath));
        Notify(nameof(ExeFound));
        Notify(nameof(ExeStateText));
        Notify(nameof(ExeText));
        Notify(nameof(ScopeText));
        ScopeChanged?.Invoke();
    }

    private void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
