using System.Diagnostics;
using System.ComponentModel;
using System.Net.Http;
using System.Windows;
using SpotifyLyricsOverlay.App.Services;
using SpotifyLyricsOverlay.App.Services.Lyrics;
using SpotifyLyricsOverlay.App.Services.Media;
using SpotifyLyricsOverlay.App.ViewModels;
using SpotifyLyricsOverlay.App.Views;

namespace SpotifyLyricsOverlay.App;

public partial class App : System.Windows.Application
{
    private OverlayWindowService? _overlayWindowService;
    private SpotifyMediaSessionService? _mediaSessionService;
    private LyricsLookupService? _lyricsLookupService;
    private LyricsSynchronizationService? _lyricsSynchronizationService;
    private GlobalHotkeyService? _globalHotkeyService;
    private TrayIconService? _trayIconService;
    private DiagnosticsService? _diagnosticsService;
    private OverlaySettingsViewModel? _overlaySettings;
    private HttpClient? _lyricsHttpClient;
    private CancellationTokenSource? _startupCancellationTokenSource;
    private bool _isExitRequested;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _diagnosticsService = new DiagnosticsService();
        var settingsService = new JsonSettingsService();
        var appSettings = settingsService.Load();
        _diagnosticsService.ReportInfo("Application settings loaded.");
        var overlaySettings = new OverlaySettingsViewModel(appSettings);
        _overlaySettings = overlaySettings;
        _mediaSessionService = new SpotifyMediaSessionService(Dispatcher);
        _lyricsHttpClient = CreateLyricsHttpClient();
        var lyricsProvider = new LrcLibLyricsProvider(_lyricsHttpClient);
        var lyricsCacheService = new LyricsCacheService();
        _lyricsLookupService = new LyricsLookupService(_mediaSessionService, lyricsProvider, lyricsCacheService);
        _lyricsSynchronizationService = new LyricsSynchronizationService(_mediaSessionService, _lyricsLookupService, overlaySettings);
        _overlayWindowService = new OverlayWindowService(
            settingsService,
            overlaySettings,
            _mediaSessionService,
            _lyricsLookupService,
            _lyricsSynchronizationService);
        var mainViewModel = new MainViewModel(
            _overlayWindowService,
            overlaySettings,
            _mediaSessionService,
            _lyricsLookupService,
            settingsService,
            _diagnosticsService);
        var mainWindow = new MainWindow
        {
            DataContext = mainViewModel
        };

        mainWindow.Closing += OnMainWindowClosing;
        mainWindow.Closed += OnMainWindowClosed;
        MainWindow = mainWindow;
        mainWindow.Show();

        _trayIconService = new TrayIconService(_overlayWindowService, _lyricsSynchronizationService);
        _trayIconService.ShowLyricsRequested += OnShowLyricsRequested;
        _trayIconService.HideLyricsRequested += OnHideLyricsRequested;
        _trayIconService.OpenControlWindowRequested += OnOpenControlWindowRequested;
        _trayIconService.ToggleOverlayUpdatesRequested += OnToggleOverlayUpdatesRequested;
        _trayIconService.ExitRequested += OnExitRequested;

        if (overlaySettings.StartMinimizedToTray)
        {
            mainWindow.Hide();
        }

        _globalHotkeyService = new GlobalHotkeyService(mainWindow);
        _globalHotkeyService.ToggleOverlayRequested += OnToggleOverlayRequested;
        _globalHotkeyService.ToggleClickThroughRequested += OnToggleClickThroughRequested;
        _globalHotkeyService.IncreaseOffsetRequested += OnIncreaseOffsetRequested;
        _globalHotkeyService.DecreaseOffsetRequested += OnDecreaseOffsetRequested;
        _globalHotkeyService.Register();
        _diagnosticsService.ReportInfo(_globalHotkeyService.RegistrationStatus);

        _startupCancellationTokenSource = new CancellationTokenSource();
        _ = StartMediaSessionServiceAsync(_startupCancellationTokenSource.Token);
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_isExitRequested)
        {
            return;
        }

        e.Cancel = true;
        if (sender is MainWindow mainWindow)
        {
            mainWindow.Hide();
            _trayIconService?.ShowBalloonTip("Spotify Lyrics Overlay", "Still running in the notification area.");
        }
    }

    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        _startupCancellationTokenSource?.Cancel();

        if (sender is MainWindow mainWindow)
        {
            mainWindow.Closing -= OnMainWindowClosing;
            mainWindow.Closed -= OnMainWindowClosed;

            if (mainWindow.DataContext is IDisposable disposableDataContext)
            {
                disposableDataContext.Dispose();
            }
        }

        _overlayWindowService?.Shutdown();
        DisposeGlobalHotkeys();
        DisposeTrayIcon();
        _lyricsSynchronizationService?.Dispose();
        _lyricsLookupService?.Dispose();
        _lyricsHttpClient?.Dispose();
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
            _diagnosticsService?.ReportInfo("Spotify media session listener started.");
        }
        catch (OperationCanceledException)
        {
            Debug.WriteLine("Spotify media session startup was canceled.");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Spotify media session startup failed. {ex.Message}");
            _diagnosticsService?.ReportWarning("Spotify media session listener could not be started.");
        }
    }

    private static HttpClient CreateLyricsHttpClient()
    {
        var httpClient = new HttpClient
        {
            BaseAddress = new Uri("https://lrclib.net/"),
            Timeout = TimeSpan.FromSeconds(20)
        };
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "SpotifyLyricsOverlay/0.1 (+https://github.com/KareemN1936/Spotify-Lyrics-Overlay)");
        return httpClient;
    }

    private void OnToggleOverlayRequested(object? sender, EventArgs e)
    {
        _overlayWindowService?.Toggle();
    }

    private void OnShowLyricsRequested(object? sender, EventArgs e)
    {
        _overlayWindowService?.Show();
    }

    private void OnHideLyricsRequested(object? sender, EventArgs e)
    {
        _overlayWindowService?.Hide();
    }

    private void OnOpenControlWindowRequested(object? sender, EventArgs e)
    {
        if (MainWindow is null)
        {
            return;
        }

        MainWindow.Show();
        MainWindow.Activate();
    }

    private void OnToggleOverlayUpdatesRequested(object? sender, EventArgs e)
    {
        _lyricsSynchronizationService?.TogglePaused();
    }

    private void OnExitRequested(object? sender, EventArgs e)
    {
        _isExitRequested = true;
        MainWindow?.Close();
    }

    private void OnToggleClickThroughRequested(object? sender, EventArgs e)
    {
        if (_overlaySettings is null)
        {
            return;
        }

        _overlaySettings.IsClickThroughEnabled = !_overlaySettings.IsClickThroughEnabled;
    }

    private void OnIncreaseOffsetRequested(object? sender, EventArgs e)
    {
        AdjustSynchronizationOffset(100);
    }

    private void OnDecreaseOffsetRequested(object? sender, EventArgs e)
    {
        AdjustSynchronizationOffset(-100);
    }

    private void AdjustSynchronizationOffset(int deltaMilliseconds)
    {
        if (_overlaySettings is null)
        {
            return;
        }

        _overlaySettings.SynchronizationOffsetMilliseconds += deltaMilliseconds;
    }

    private void DisposeGlobalHotkeys()
    {
        if (_globalHotkeyService is null)
        {
            return;
        }

        _globalHotkeyService.ToggleOverlayRequested -= OnToggleOverlayRequested;
        _globalHotkeyService.ToggleClickThroughRequested -= OnToggleClickThroughRequested;
        _globalHotkeyService.IncreaseOffsetRequested -= OnIncreaseOffsetRequested;
        _globalHotkeyService.DecreaseOffsetRequested -= OnDecreaseOffsetRequested;
        _globalHotkeyService.Dispose();
        _globalHotkeyService = null;
    }

    private void DisposeTrayIcon()
    {
        if (_trayIconService is null)
        {
            return;
        }

        _trayIconService.ShowLyricsRequested -= OnShowLyricsRequested;
        _trayIconService.HideLyricsRequested -= OnHideLyricsRequested;
        _trayIconService.OpenControlWindowRequested -= OnOpenControlWindowRequested;
        _trayIconService.ToggleOverlayUpdatesRequested -= OnToggleOverlayUpdatesRequested;
        _trayIconService.ExitRequested -= OnExitRequested;
        _trayIconService.Dispose();
        _trayIconService = null;
    }
}
