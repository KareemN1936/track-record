using System.Windows;
using SpotifyLyricsOverlay.App.Services;
using SpotifyLyricsOverlay.App.Services.Media;
using SpotifyLyricsOverlay.App.ViewModels;
using SpotifyLyricsOverlay.App.Views;

namespace SpotifyLyricsOverlay.App;

public partial class App : Application
{
    private OverlayWindowService? _overlayWindowService;
    private SpotifyMediaSessionService? _mediaSessionService;
    private CancellationTokenSource? _startupCancellationTokenSource;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settingsService = new JsonSettingsService();
        var appSettings = settingsService.Load();
        var overlaySettings = new OverlaySettingsViewModel(appSettings);
        _mediaSessionService = new SpotifyMediaSessionService(Dispatcher);
        _overlayWindowService = new OverlayWindowService(settingsService, overlaySettings, _mediaSessionService);
        var mainViewModel = new MainViewModel(_overlayWindowService, overlaySettings, _mediaSessionService);
        var mainWindow = new MainWindow
        {
            DataContext = mainViewModel
        };

        mainWindow.Closed += OnMainWindowClosed;
        MainWindow = mainWindow;
        mainWindow.Show();

        _startupCancellationTokenSource = new CancellationTokenSource();
        _ = StartMediaSessionServiceAsync(_startupCancellationTokenSource.Token);
    }

    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        _startupCancellationTokenSource?.Cancel();

        if (sender is MainWindow mainWindow)
        {
            mainWindow.Closed -= OnMainWindowClosed;

            if (mainWindow.DataContext is IDisposable disposableDataContext)
            {
                disposableDataContext.Dispose();
            }
        }

        _overlayWindowService?.Shutdown();
        if (_mediaSessionService is not null)
        {
            await _mediaSessionService.DisposeAsync();
        }

        _startupCancellationTokenSource?.Dispose();
        Shutdown();
    }

    private async Task StartMediaSessionServiceAsync(CancellationToken cancellationToken)
    {
        if (_mediaSessionService is null)
        {
            return;
        }

        try
        {
            await _mediaSessionService.StartAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
