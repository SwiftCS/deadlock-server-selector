using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using UniversalServerSelector.Core;
using Microsoft.Win32;

namespace UniversalServerSelector;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private const string AppName = "Universal Server Selector";
    private const double SidebarWide = 216;
    private const double SidebarRail = 62;
    private const int ServersPageIndex = 0;
    private const int SettingsPageIndex = 1;

    public static readonly DependencyProperty SidebarTextOpacityProperty =
        DependencyProperty.Register(nameof(SidebarTextOpacity), typeof(double), typeof(MainWindow), new PropertyMetadata(0.0));

    public static readonly DependencyProperty SidebarRailOpacityProperty =
        DependencyProperty.Register(nameof(SidebarRailOpacity), typeof(double), typeof(MainWindow), new PropertyMetadata(1.0));

    private readonly Storyboard _intro;
    private readonly AppSettings _settings = AppSettings.Load();
    private Dictionary<string, FirewallManager.BlockRule> _blocked = new(StringComparer.OrdinalIgnoreCase);
    private string? _deadlockExe;
    private string _baseStatus = "";
    private string _statusText = "";
    private string _summaryText = "";
    private string _emptyText = "Loading servers...";
    private bool _busy;
    private int _pingRun;
    private bool _sidebarCollapsed = true; // starts as the slim icon rail
    private bool _moreOpen;
    private bool _syncingNav;
    private FrameworkElement? _currentPage;
    private UpdateChecker.UpdateInfo? _update;
    private bool _updating;
    private bool _forceClose;
    private string _updateTitle = "";
    private string _updateDetail = "";
    private string _updateButtonText = "Update now";
    private string _updateStatusText = "Not checked yet.";

    public MainWindow()
    {
        View = CollectionViewSource.GetDefaultView(Items);
        View.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PopItem.RegionName)));
        View.SortDescriptions.Add(new SortDescription(nameof(PopItem.RegionOrder), ListSortDirection.Ascending));
        View.SortDescriptions.Add(new SortDescription(nameof(PopItem.PingSort), ListSortDirection.Ascending));
        View.SortDescriptions.Add(new SortDescription(nameof(PopItem.Title), ListSortDirection.Ascending));
        View.Filter = o => o is PopItem item && Matches(item);

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText = version is null ? "" : $"v{version.Major}.{version.Minor}.{version.Build}";

        ResolveDeadlockExe();

        InitializeComponent();
        DataContext = this;

        _currentPage = ServersPage;
        PageList.SelectedIndex = ServersPageIndex;

        _intro = ((Storyboard)FindResource("IntroStoryboard")).Clone();
        _intro.Completed += (_, _) => IntroLayer.Visibility = Visibility.Collapsed;

        SourceInitialized += (_, _) => UseRoundedCorners();
        Loaded += async (_, _) =>
        {
            PlayIntro();
            UpdateChecker.CleanUpOldVersion();
            if (CheckForUpdates) _ = CheckForUpdateAsync();
            await ReloadAsync(); // loads while the intro plays
            if (Environment.GetCommandLineArgs().Contains("--updated"))
            {
                _baseStatus = $"Updated to {VersionText}.";
                RefreshSummary();
            }
        };
        PreviewKeyDown += OnPreviewKeyDown;
        Closing += OnClosing;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<PopItem> Items { get; } = new();
    public ObservableCollection<RegionFilter> Regions { get; } = new();
    public ICollectionView View { get; }
    public string VersionText { get; }

    /// <summary>Opacity of sidebar labels; animated to 0 when the sidebar collapses.</summary>
    public double SidebarTextOpacity
    {
        get => (double)GetValue(SidebarTextOpacityProperty);
        set => SetValue(SidebarTextOpacityProperty, value);
    }

    /// <summary>Opacity of things only shown on the collapsed icon rail.</summary>
    public double SidebarRailOpacity
    {
        get => (double)GetValue(SidebarRailOpacityProperty);
        set => SetValue(SidebarRailOpacityProperty, value);
    }

    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public string SummaryText { get => _summaryText; private set => Set(ref _summaryText, value); }
    public string EmptyText { get => _emptyText; private set => Set(ref _emptyText, value); }
    public bool IsIdle => !_busy;
    public bool CanApply => !_busy && Items.Count > 0 && (PendingCount > 0 || ScopeChanged);
    private int PendingCount => Items.Count(i => i.IsPending);

    // ---------- Deadlock-only scope ----------

    public bool OnlyDeadlock
    {
        get => _settings.OnlyDeadlock;
        set
        {
            if (_settings.OnlyDeadlock == value) return;
            _settings.OnlyDeadlock = value;
            _settings.Save();
            OnScopeChanged();
        }
    }

    public bool ExeFound => _deadlockExe is not null;
    public string ExeStateText => ExeFound ? "FOUND" : "NOT FOUND";
    public string DeadlockExeText => _deadlockExe ?? "Couldn't find deadlock.exe. Click Browse and pick it from your Deadlock folder.";

    /// <summary>The program new rules are limited to, or null for every program.</summary>
    private string? DesiredProgram => OnlyDeadlock ? _deadlockExe : null;

    public string ScopeText => DesiredProgram is not null ? "Deadlock only" : OnlyDeadlock ? "All programs (Deadlock not found)" : "All programs";

    /// <summary>The program the current rules are limited to (null = every program).</summary>
    private string? RulesProgram => _blocked.Values.FirstOrDefault()?.Program;

    /// <summary>Rules exist but were made for a different scope, so Apply would change them.</summary>
    private bool ScopeChanged => _blocked.Count > 0 && !FirewallManager.SameProgram(RulesProgram, DesiredProgram);

    private void ResolveDeadlockExe()
    {
        _deadlockExe = GameLocator.IsValidExe(_settings.DeadlockExe) ? _settings.DeadlockExe : GameLocator.FindDeadlockExe();
    }

    private void OnScopeChanged()
    {
        OnPropertyChanged(nameof(OnlyDeadlock));
        OnPropertyChanged(nameof(ExeFound));
        OnPropertyChanged(nameof(ExeStateText));
        OnPropertyChanged(nameof(DeadlockExeText));
        OnPropertyChanged(nameof(ScopeText));
        RefreshSummary();
    }

    private void DetectExe_Click(object sender, RoutedEventArgs e)
    {
        _settings.DeadlockExe = null;
        _settings.Save();
        ResolveDeadlockExe();
        OnScopeChanged();
        if (_deadlockExe is null)
            ShowWarning("Couldn't find Deadlock in your Steam libraries. Use Browse to pick deadlock.exe (it's in Deadlock\\game\\bin\\win64).");
    }

    private void BrowseExe_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Find deadlock.exe",
            Filter = "Deadlock (deadlock.exe)|deadlock.exe",
            FileName = "deadlock.exe",
        };
        if (_deadlockExe is not null)
            dialog.InitialDirectory = System.IO.Path.GetDirectoryName(_deadlockExe);

        if (dialog.ShowDialog(this) != true) return;
        if (!GameLocator.IsValidExe(dialog.FileName))
        {
            ShowWarning("That isn't deadlock.exe. It's in your Deadlock folder under game\\bin\\win64.");
            return;
        }

        _settings.DeadlockExe = dialog.FileName;
        _settings.Save();
        ResolveDeadlockExe();
        OnScopeChanged();
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e) => PageList.SelectedIndex = SettingsPageIndex;

    // ---------- Updates ----------

    public bool CheckForUpdates
    {
        get => _settings.CheckForUpdates;
        set
        {
            if (_settings.CheckForUpdates == value) return;
            _settings.CheckForUpdates = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public string UpdateTitle { get => _updateTitle; private set => Set(ref _updateTitle, value); }
    public string UpdateDetail { get => _updateDetail; private set => Set(ref _updateDetail, value); }
    public string UpdateButtonText { get => _updateButtonText; private set => Set(ref _updateButtonText, value); }
    public string UpdateStatusText { get => _updateStatusText; private set => Set(ref _updateStatusText, value); }
    public bool UpdateIdle => !_updating;

    private bool CanInstallUpdate => UpdateChecker.CanSelfUpdate && _update?.AssetUrl is not null;

    private async Task CheckForUpdateAsync()
    {
        UpdateStatusText = "Checking...";
        try
        {
            _update = await UpdateChecker.CheckAsync();
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Couldn't check for updates ({ex.Message}).";
            return;
        }

        if (_update is null)
        {
            UpdateStatusText = $"You're on the latest version ({VersionText}).";
            ShowUpdateBar(false);
            return;
        }

        UpdateStatusText = $"Version {_update.Version} is available.";
        ResetUpdateBarText();
        ShowUpdateBar(true);
    }

    private void ResetUpdateBarText()
    {
        if (_update is null) return;
        UpdateTitle = $"Version {_update.Version} is available";
        UpdateDetail = CanInstallUpdate
            ? $"You have {VersionText}. Update now to download it and restart."
            : $"You have {VersionText}. Download it from the release page.";
        UpdateButtonText = CanInstallUpdate ? "Update now" : "Download";
    }

    private void ShowUpdateBar(bool show)
    {
        UpdateBarContent.Measure(new Size(ActualWidth > 0 ? ActualWidth : Width, double.PositiveInfinity));
        var target = show ? UpdateBarContent.DesiredSize.Height : 0;
        UpdateBar.BeginAnimation(HeightProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        });
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e) => await CheckForUpdateAsync();

    private void UpdateNotes_Click(object sender, RoutedEventArgs e) =>
        UpdateChecker.OpenInBrowser(_update?.PageUrl ?? UpdateChecker.ReleasesPage);

    private void UpdateDismiss_Click(object sender, RoutedEventArgs e) => ShowUpdateBar(false);

    private async void UpdateNow_Click(object sender, RoutedEventArgs e)
    {
        if (_update is null || _updating) return;
        if (!CanInstallUpdate)
        {
            UpdateChecker.OpenInBrowser(_update.PageUrl);
            return;
        }

        var pending = PendingCount;
        if (pending > 0 && MessageBox.Show(this,
                $"You have {pending} change{(pending == 1 ? "" : "s")} that you haven't applied. They'll be lost when the app restarts. Update anyway?",
                AppName, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _updating = true;
        OnPropertyChanged(nameof(UpdateIdle));
        UpdateTitle = $"Downloading version {_update.Version}...";
        try
        {
            var progress = new Progress<double>(p => UpdateDetail = $"{p:P0} downloaded");
            var newExe = await UpdateChecker.DownloadAsync(_update, progress);
            UpdateTitle = "Installing...";
            UpdateDetail = "The app will restart in a moment.";
            UpdateChecker.InstallAndRestart(newExe);
            _forceClose = true;
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            _updating = false;
            OnPropertyChanged(nameof(UpdateIdle));
            ResetUpdateBarText();
            ShowError($"Couldn't install the update.\n\n{ex.Message}\n\nYou can download it from the release page instead.");
        }
    }

    // ---------- Intro ----------

    private void PlayIntro()
    {
        // Respect Windows' "Animation effects" setting.
        if (!SystemParameters.ClientAreaAnimation)
        {
            IntroLayer.Visibility = Visibility.Collapsed;
            MainContent.Opacity = 1;
            return;
        }

        IntroLayer.Visibility = Visibility.Visible;
        _intro.Begin(this, isControllable: true);
    }

    private void SkipIntro()
    {
        if (IntroLayer.Visibility == Visibility.Visible)
            _intro.SkipToFill(this);
    }

    private void IntroLayer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        SkipIntro();
        e.Handled = true;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (IntroLayer.Visibility == Visibility.Visible && e.Key is Key.Escape or Key.Enter or Key.Space)
        {
            SkipIntro();
            e.Handled = true;
        }
        else if (e.Key == Key.B && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SetSidebarCollapsed(!_sidebarCollapsed);
            e.Handled = true;
        }
    }

    private void ReplayIntro_Click(object sender, RoutedEventArgs e) => PlayIntro();

    // ---------- Sidebar and pages ----------

    private void SidebarToggle_Click(object sender, RoutedEventArgs e) => SetSidebarCollapsed(!_sidebarCollapsed);

    private void SetSidebarCollapsed(bool collapsed)
    {
        _sidebarCollapsed = collapsed;
        SidebarToggle.ToolTip = collapsed ? "Expand sidebar (Ctrl+B)" : "Collapse sidebar (Ctrl+B)";

        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var duration = TimeSpan.FromMilliseconds(280);
        Sidebar.BeginAnimation(WidthProperty,
            new DoubleAnimation(collapsed ? SidebarRail : SidebarWide, duration) { EasingFunction = ease });
        if (ToggleChevron.RenderTransform is RotateTransform spin)
            spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(collapsed ? 180 : 0, duration) { EasingFunction = ease });

        // Labels fade out quickly when collapsing, and fade in once there's room when expanding.
        BeginAnimation(SidebarTextOpacityProperty, new DoubleAnimation(collapsed ? 0 : 1,
            TimeSpan.FromMilliseconds(collapsed ? 120 : 200))
        { BeginTime = TimeSpan.FromMilliseconds(collapsed ? 0 : 110) });
        BeginAnimation(SidebarRailOpacityProperty, new DoubleAnimation(collapsed ? 1 : 0, TimeSpan.FromMilliseconds(200))
        { BeginTime = TimeSpan.FromMilliseconds(collapsed ? 110 : 0) });
    }

    private void SearchBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_sidebarCollapsed) SetSidebarCollapsed(false);
    }

    private void PageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingNav || PageList.SelectedIndex < 0) return;

        _syncingNav = true;
        if (PageList.SelectedIndex == ServersPageIndex)
        {
            ShowPage(ServersPage);
            if (RegionList.SelectedIndex < 0 && Regions.Count > 0) RegionList.SelectedIndex = 0;
        }
        else
        {
            ShowPage(PageList.SelectedIndex == SettingsPageIndex ? SettingsPage : CreditsPage);
            RegionList.SelectedIndex = -1;
        }
        _syncingNav = false;
        View.Refresh();
        RefreshSummary();
    }

    private void ShowPage(FrameworkElement page)
    {
        if (_currentPage == page) return;
        if (_currentPage is not null) _currentPage.Visibility = Visibility.Collapsed;
        _currentPage = page;
        page.Visibility = Visibility.Visible;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        if (page.RenderTransform is TranslateTransform shift)
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
    }

    // ---------- More presets ----------

    private void MoreButton_Click(object sender, RoutedEventArgs e) => SetMoreOpen(!_moreOpen);

    private void SetMoreOpen(bool open)
    {
        _moreOpen = open;
        MoreButton.ToolTip = open ? "Hide region presets" : "Show region presets";

        MoreChips.Measure(new Size(MorePanel.ActualWidth > 0 ? MorePanel.ActualWidth : ServersPage.ActualWidth, double.PositiveInfinity));
        var target = open ? MoreChips.DesiredSize.Height : 0;
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var duration = TimeSpan.FromMilliseconds(280);

        // Animate from the current height; once open, switch to automatic height so the panel
        // grows or shrinks when the sidebar slides and the chips re-wrap.
        var grow = new DoubleAnimation(MorePanel.ActualHeight, target, duration) { EasingFunction = ease };
        if (open)
        {
            grow.Completed += (_, _) =>
            {
                if (!_moreOpen) return;
                MorePanel.BeginAnimation(HeightProperty, null);
                MorePanel.Height = double.NaN;
            };
        }
        else
        {
            MorePanel.Height = 0;
        }
        MorePanel.BeginAnimation(HeightProperty, grow);
        MorePanel.BeginAnimation(OpacityProperty, new DoubleAnimation(open ? 1 : 0, TimeSpan.FromMilliseconds(open ? 280 : 170)));
        if (MoreChips.RenderTransform is TranslateTransform slide)
            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(open ? -10 : 0, open ? 0 : -10, duration) { EasingFunction = ease });
        if (MoreChevron.RenderTransform is RotateTransform spin)
            spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(open ? 90 : 0, duration) { EasingFunction = ease });
    }

    // ---------- Loading ----------

    private async Task ReloadAsync()
    {
        if (_busy) return;
        SetBusy(true, "Getting the server list from Steam...");
        try
        {
            var load = await SdrConfigClient.LoadAsync();
            _blocked = await Task.Run(FirewallManager.GetBlocked);
            BuildItems(load.Pops);
            _baseStatus = load.CachedAt is { } at
                ? $"Couldn't reach Steam, using the server list saved on {at:g}."
                : $"{Items.Count} regions loaded.";
        }
        catch (Exception ex)
        {
            _baseStatus = "Couldn't load the server list.";
            ShowError($"Couldn't load the server list from Steam.\n\n{ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }

        await RefreshPingsAsync();
    }

    private void BuildItems(IReadOnlyList<Pop> pops)
    {
        foreach (var old in Items) old.PropertyChanged -= Item_PropertyChanged;
        Items.Clear();

        foreach (var pop in pops)
        {
            var item = new PopItem(pop);
            var isBlocked = _blocked.TryGetValue(pop.Code, out var rule);
            item.Allowed = !isBlocked;
            item.SetFirewallState(isBlocked, isBlocked && !rule!.Ips.SetEquals(pop.RelayIps));
            item.PropertyChanged += Item_PropertyChanged;
            Items.Add(item);
        }

        var selected = (RegionList.SelectedItem as RegionFilter)?.Name;
        _syncingNav = true;
        Regions.Clear();
        Regions.Add(new RegionFilter("All regions", null));
        foreach (var region in Enum.GetValues<ServerRegion>())
        {
            if (pops.Any(p => p.ServerRegion == region))
                Regions.Add(new RegionFilter(RegionCatalog.DisplayName(region), region));
        }
        if (PageList.SelectedIndex == ServersPageIndex)
            RegionList.SelectedItem = Regions.FirstOrDefault(r => r.Name == selected) ?? Regions[0];
        _syncingNav = false;

        View.Refresh();
        RefreshSummary();
    }

    private void SyncFirewallState()
    {
        foreach (var item in Items)
        {
            var isBlocked = _blocked.TryGetValue(item.Pop.Code, out var rule);
            item.SetFirewallState(isBlocked, isBlocked && !rule!.Ips.SetEquals(item.Pop.RelayIps));
        }
        RefreshSummary();
    }

    private async Task RefreshPingsAsync()
    {
        var run = ++_pingRun;
        var items = Items.ToList();
        foreach (var item in items) item.ClearPing();

        // Continuations come back on the UI thread, so cards update as replies arrive.
        // With "Deadlock only" rules, this app's own pings still get through, so pings stay visible.
        await Task.WhenAll(items.Select(async item =>
        {
            var ms = await Pinger.PingAsync(item.Pop);
            if (run == _pingRun) item.SetPing(ms);
        }));

        if (run == _pingRun)
            View.Refresh(); // re-sort so the closest servers come first
    }

    // ---------- Filtering ----------

    private bool Matches(PopItem item)
    {
        if (RegionList?.SelectedItem is RegionFilter { Region: { } region } && item.Pop.ServerRegion != region)
            return false;

        var query = SearchBox?.Text.Trim();
        if (string.IsNullOrEmpty(query))
            return true;

        return item.Pop.Description.Contains(query, StringComparison.CurrentCultureIgnoreCase)
            || item.Pop.Code.Contains(query, StringComparison.OrdinalIgnoreCase)
            || item.Pop.Aliases.Any(a => a.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (PageList.SelectedIndex != ServersPageIndex && SearchBox.Text.Length > 0) PageList.SelectedIndex = ServersPageIndex;
        View.Refresh();
        RefreshSummary();
    }

    private void RegionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingNav) return;
        if (RegionList.SelectedIndex >= 0 && PageList.SelectedIndex != ServersPageIndex)
        {
            _syncingNav = true;
            PageList.SelectedIndex = ServersPageIndex;
            ShowPage(ServersPage);
            _syncingNav = false;
        }
        View.Refresh();
        RefreshSummary();
    }

    // ---------- Presets ----------

    private void SetAllowed(Func<PopItem, bool?> allowed)
    {
        foreach (var item in Items)
        {
            if (allowed(item) is { } value)
                item.Allowed = value;
        }
    }

    private void RegionOnly_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { CommandParameter: string name } && Enum.TryParse<ServerRegion>(name, out var region))
            SetAllowed(i => i.Pop.ServerRegion == region);
    }

    private void BlockMiddleEast_Click(object sender, RoutedEventArgs e) =>
        SetAllowed(i => i.Pop.ServerRegion == ServerRegion.MiddleEast ? false : null);

    private void AllowAll_Click(object sender, RoutedEventArgs e) => SetAllowed(_ => true);

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await ReloadAsync();

    // ---------- Applying ----------

    private async void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (Items.Count == 0) return;
        var toBlock = Items.Where(i => !i.Allowed).Select(i => i.Pop).ToList();
        if (toBlock.Count == Items.Count)
        {
            ShowWarning("You can't switch off every region, or Deadlock won't find any server.");
            return;
        }

        var scope = DesiredProgram is not null ? " for Deadlock only" : "";
        await WriteRulesAsync(toBlock, toBlock.Count == 0
            ? "All regions open."
            : $"Blocked {toBlock.Count} region{(toBlock.Count == 1 ? "" : "s")}{scope}.");
    }

    private async void UnblockAll_Click(object sender, RoutedEventArgs e)
    {
        SetAllowed(_ => true);
        await WriteRulesAsync(new List<Pop>(), "All regions open.");
    }

    private async Task WriteRulesAsync(List<Pop> toBlock, string doneMessage)
    {
        if (_busy) return;
        SetBusy(true, "Updating Windows Firewall...");
        var program = DesiredProgram;
        try
        {
            await Task.Run(() => FirewallManager.SetBlocked(toBlock, program));
            _baseStatus = doneMessage + (GameLocator.IsRunning()
                ? " Deadlock is running, restart it to use the new regions."
                : " Start Deadlock and queue.");
        }
        catch (Exception ex)
        {
            ShowError($"Couldn't update Windows Firewall.\n\n{ex.Message}");
        }

        try
        {
            _blocked = await Task.Run(FirewallManager.GetBlocked);
        }
        catch (Exception ex)
        {
            _baseStatus = $"Couldn't read the firewall rules back: {ex.Message}";
        }

        SyncFirewallState();
        SetBusy(false);
        await RefreshPingsAsync();
    }

    // ---------- Status ----------

    private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PopItem.Allowed) or nameof(PopItem.IsPending))
            RefreshSummary();
    }

    private void SetBusy(bool busy, string? message = null)
    {
        _busy = busy;
        OnPropertyChanged(nameof(IsIdle));
        Mouse.OverrideCursor = busy ? Cursors.AppStarting : null;
        if (busy && message is not null) StatusText = message;
        if (!busy) RefreshSummary();
    }

    private void RefreshSummary()
    {
        foreach (var filter in Regions)
        {
            var inRegion = Items.Where(i => filter.Region is null || i.Pop.ServerRegion == filter.Region).ToList();
            filter.CountText = $"{inRegion.Count(i => i.Allowed)}/{inRegion.Count}";
        }

        SummaryText = DescribeBlocked();

        EmptyText = _busy && Items.Count == 0 ? "Loading servers..."
            : Items.Count == 0 ? "No servers loaded. Try the reload button."
            : View.IsEmpty ? "No servers match."
            : "";

        if (!_busy)
        {
            var pending = PendingCount;
            StatusText = pending > 0 ? $"{pending} change{(pending == 1 ? "" : "s")} not applied yet."
                : ScopeChanged ? (DesiredProgram is not null
                    ? "Click Apply to switch to Deadlock only."
                    : "Click Apply to block for all programs.")
                : _baseStatus;
        }
        OnPropertyChanged(nameof(CanApply));
    }

    /// <summary>"All regions open", "Europe only", or "N regions blocked", from what the firewall has now.</summary>
    private string DescribeBlocked()
    {
        var blockedCount = Items.Count(i => i.BlockedNow);
        if (blockedCount == 0) return "All regions open";

        var openRegions = Items.Where(i => !i.BlockedNow).Select(i => i.Pop.ServerRegion).Distinct().ToList();
        if (openRegions.Count == 1)
        {
            var only = openRegions[0];
            if (Items.Where(i => i.Pop.ServerRegion == only).All(i => !i.BlockedNow))
                return $"{RegionCatalog.DisplayName(only)} only";
        }
        return $"{blockedCount} region{(blockedCount == 1 ? "" : "s")} blocked";
    }

    // ---------- Window ----------

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Asks Windows 11 for rounded corners (ignored on Windows 10).</summary>
    private void UseRoundedCorners()
    {
        const int DwmwaWindowCornerPreference = 33;
        var round = 2;
        var hwnd = new WindowInteropHelper(this).Handle;
        _ = DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref round, sizeof(int));
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_forceClose) return;
        if (_busy || _updating)
        {
            e.Cancel = true;
            return;
        }

        var pending = PendingCount;
        if (pending == 0) return;

        var answer = MessageBox.Show(this,
            $"You have {pending} change{(pending == 1 ? "" : "s")} that you haven't applied. Close anyway?",
            AppName, MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) e.Cancel = true;
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, AppName, MessageBoxButton.OK, MessageBoxImage.Error);

    private void ShowWarning(string message) =>
        MessageBox.Show(this, message, AppName, MessageBoxButton.OK, MessageBoxImage.Warning);

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        OnPropertyChanged(name);
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
