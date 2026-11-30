using System.Windows;
using UniversalServerSelector.Core;

namespace UniversalServerSelector;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Hidden smoke test used by the release build: loads everything without showing a window.
        if (e.Args.Length >= 2 && e.Args[0] == "--selftest")
        {
            Shutdown(RunSelfTest(e.Args[1]));
            return;
        }

        if (!FirewallManager.IsAdministrator())
        {
            MessageBox.Show(
                "Universal Server Selector needs to run as administrator to change Windows Firewall rules.\n\nRight-click it and choose \"Run as administrator\".",
                "Universal Server Selector",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    /// <summary>
    /// Builds the main window (XAML, theme, logo), lays it out, and reads the firewall rules and
    /// Steam libraries, then writes "ok" or the error to <paramref name="reportPath"/>. Exit code 0 = pass.
    /// </summary>
    private static int RunSelfTest(string reportPath)
    {
        try
        {
            var window = new MainWindow();
            if (window.Content is FrameworkElement root)
            {
                root.Measure(new Size(window.Width, window.Height));
                root.Arrange(new Rect(0, 0, window.Width, window.Height));
            }
            var games = string.Join(" ", Core.Games.All.Select(g =>
                $"{g.Id}:rules={FirewallManager.GetBlocked(g.Id).Count},exe={(GameLocator.FindExe(g) is null ? "not found" : "found")}"));
            System.IO.File.WriteAllText(reportPath,
                $"ok {UpdateChecker.CurrentVersion} flavor={UpdateChecker.Flavor} {games}");
            return 0;
        }
        catch (Exception ex)
        {
            System.IO.File.WriteAllText(reportPath, "fail " + ex);
            return 1;
        }
    }
}
