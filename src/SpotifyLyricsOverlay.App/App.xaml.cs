using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using SpotifyLyricsOverlay.App.Services;
using SpotifyLyricsOverlay.App.Services.Lyrics;
using SpotifyLyricsOverlay.App.Services.Media;
using SpotifyLyricsOverlay.App.ViewModels;
using SpotifyLyricsOverlay.App.Views;

namespace SpotifyLyricsOverlay.App;

public partial class App : Application
{
    private OverlayWindowService? _overlayWindowService;
    private SpotifyMediaSessionService? _mediaSessionService;
    private LyricsLookupService? _lyricsLookupService;
    private LyricsSynchronizationService? _lyricsSynchronizationService;
    private GlobalHotkeyService? _globalHotkeyService;
    private OverlaySettingsViewModel? _overlaySettings;
    private HttpClient? _lyricsHttpClient;
    private CancellationTokenSource? _startupCancellationTokenSource;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settingsService = new JsonSettingsService();
        var appSettings = settingsService.Load();
        var overlaySettings = new OverlaySettingsViewModel(appSettings);
        _overlaySettings = overlaySettings;
        _mediaSessionService = new SpotifyMediaSessionService(Dispatcher);
        _lyricsHttpClient = CreateLyricsHttpClient();
        var lyricsProvider = new LrcLibLyricsProvider(_lyricsHttpClient);
        _lyricsLookupService = new LyricsLookupService(_mediaSessionService, lyricsProvider);
        _lyricsSynchronizationService = new LyricsSynchronizationService(_mediaSessionService, _lyricsLookupService, overlaySettings);
        _overlayWindowService = new OverlayWindowService(
            settingsService,
            overlaySettings,
            _mediaSessionService,
            _lyricsLookupService,
            _lyricsSynchronizationService);
        var mainViewModel = new MainViewModel(_overlayWindowService, overlaySettings, _mediaSessionService, _lyricsLookupService);
        var mainWindow = new MainWindow
        {
            DataContext = mainViewModel
        };

        mainWindow.Closed += OnMainWindowClosed;
        MainWindow = mainWindow;
        mainWindow.Show();

        _globalHotkeyService = new GlobalHotkeyService(mainWindow);
        _globalHotkeyService.ToggleOverlayRequested += OnToggleOverlayRequested;
        _globalHotkeyService.ToggleClickThroughRequested += OnToggleClickThroughRequested;
        _globalHotkeyService.IncreaseOffsetRequested += OnIncreaseOffsetRequested;
        _globalHotkeyService.DecreaseOffsetRequested += OnDecreaseOffsetRequested;
        _globalHotkeyService.Register();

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
        DisposeGlobalHotkeys();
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
        }
        catch (OperationCanceledException)
        {
            Debug.WriteLine("Spotify media session startup was canceled.");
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
}
