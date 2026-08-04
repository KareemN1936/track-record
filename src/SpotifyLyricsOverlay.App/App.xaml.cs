using System.Windows;
using SpotifyLyricsOverlay.App.Services;
using SpotifyLyricsOverlay.App.ViewModels;
using SpotifyLyricsOverlay.App.Views;

namespace SpotifyLyricsOverlay.App;

public partial class App : Application
{
    private OverlayWindowService? _overlayWindowService;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settingsService = new JsonSettingsService();
        var appSettings = settingsService.Load();
        var overlaySettings = new OverlaySettingsViewModel(appSettings);
        _overlayWindowService = new OverlayWindowService(settingsService, overlaySettings);
        var mainViewModel = new MainViewModel(_overlayWindowService, overlaySettings);
        var mainWindow = new MainWindow
        {
            DataContext = mainViewModel
        };

        mainWindow.Closed += OnMainWindowClosed;
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (sender is MainWindow mainWindow)
        {
            mainWindow.Closed -= OnMainWindowClosed;

            if (mainWindow.DataContext is IDisposable disposableDataContext)
            {
                disposableDataContext.Dispose();
            }
        }

        _overlayWindowService?.Shutdown();
        Shutdown();
    }
}
