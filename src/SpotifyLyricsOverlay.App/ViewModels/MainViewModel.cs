using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Threading;
using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services;
using SpotifyLyricsOverlay.App.Services.Lyrics;
using SpotifyLyricsOverlay.App.Services.Media;

namespace SpotifyLyricsOverlay.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IOverlayWindowService _overlayWindowService;
    private readonly IMediaSessionService _mediaSessionService;
    private readonly ILyricsLookupService _lyricsLookupService;
    private readonly ISettingsService _settingsService;
    private readonly IDiagnosticsService _diagnosticsService;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _positionDisplayTimer;
    private readonly Stopwatch _positionStopwatch = new();
    private TrackInfo _currentTrack = TrackInfo.SpotifyNotDetected;
    private TimeSpan _lastReportedPosition;

    public MainViewModel(
        IOverlayWindowService overlayWindowService,
        OverlaySettingsViewModel overlaySettings,
        IMediaSessionService mediaSessionService,
        ILyricsLookupService lyricsLookupService,
        ISettingsService settingsService,
        IDiagnosticsService diagnosticsService)
    {
        _overlayWindowService = overlayWindowService ?? throw new ArgumentNullException(nameof(overlayWindowService));
        OverlaySettings = overlaySettings ?? throw new ArgumentNullException(nameof(overlaySettings));
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _lyricsLookupService = lyricsLookupService ?? throw new ArgumentNullException(nameof(lyricsLookupService));
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _diagnosticsService = diagnosticsService ?? throw new ArgumentNullException(nameof(diagnosticsService));
        _dispatcher = Dispatcher.CurrentDispatcher;
        _currentTrack = _mediaSessionService.CurrentTrack ?? TrackInfo.SpotifyNotDetected;

        _overlayWindowService.VisibilityChanged += OnOverlayVisibilityChanged;
        _mediaSessionService.TrackChanged += OnTrackChanged;
        _mediaSessionService.PlaybackStateChanged += OnPlaybackStateChanged;
        _mediaSessionService.PositionChanged += OnPositionChanged;
        _lyricsLookupService.LyricsChanged += OnLyricsChanged;
        _diagnosticsService.DiagnosticsChanged += OnDiagnosticsChanged;

        ToggleOverlayCommand = new RelayCommand(_ => ToggleOverlay());
        ResetOverlayLayoutCommand = new RelayCommand(_ => _overlayWindowService.ResetLayout());
        ClearLyricsCacheCommand = new RelayCommand(_ => ClearLyricsCache());
        _lastReportedPosition = _currentTrack.Position;
        _positionDisplayTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _positionDisplayTimer.Tick += OnPositionDisplayTimerTick;
        _positionDisplayTimer.Start();
        RestartPositionStopwatchIfPlaying(_currentTrack.PlaybackStatus);
    }

    public string ApplicationName { get; } = "Spotify Lyrics Overlay";

    public string StatusMessage { get; } = "Application initialized successfully.";

    public ICommand ToggleOverlayCommand { get; }

    public ICommand ResetOverlayLayoutCommand { get; }

    public ICommand ClearLyricsCacheCommand { get; }

    public OverlaySettingsViewModel OverlaySettings { get; }

    public string OverlayButtonText => _overlayWindowService.IsVisible ? "Hide Lyrics" : "Show Lyrics";

    public string ConnectionStatus => _mediaSessionService.IsSpotifyAvailable ? "Spotify detected" : "Spotify not detected";

    public string TrackTitle => _currentTrack.Title;

    public string ArtistName => _currentTrack.Artist;

    public string AlbumName => string.IsNullOrWhiteSpace(_currentTrack.Album) ? "Album unavailable" : _currentTrack.Album;

    public string PlaybackStatusText => _currentTrack.PlaybackStatus.ToString();

    public string PositionText => FormatTime(GetEstimatedPosition());

    public string DurationText => _currentTrack.Duration > TimeSpan.Zero ? FormatTime(_currentTrack.Duration) : "--:--";

    public string LyricsAvailabilityStatus => FormatLyricsStatus(_lyricsLookupService.CurrentStatus);

    public string ShortcutSummary => "Ctrl+Alt+L: show or hide overlay | Ctrl+Alt+K: click-through | Ctrl+Alt+Up/Down: lyric offset";

    public string CacheLocation => _lyricsLookupService.CacheDirectory;

    public string SettingsLocation => _settingsService.SettingsPath;

    public string DiagnosticSeverity => _diagnosticsService.LatestSeverity;

    public string DiagnosticMessage => _diagnosticsService.LatestMessage;

    public string DiagnosticUpdatedAt => _diagnosticsService.LastUpdatedAt?.ToLocalTime().ToString("g") ?? "Not updated yet";

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Dispose()
    {
        _overlayWindowService.VisibilityChanged -= OnOverlayVisibilityChanged;
        _mediaSessionService.TrackChanged -= OnTrackChanged;
        _mediaSessionService.PlaybackStateChanged -= OnPlaybackStateChanged;
        _mediaSessionService.PositionChanged -= OnPositionChanged;
        _lyricsLookupService.LyricsChanged -= OnLyricsChanged;
        _diagnosticsService.DiagnosticsChanged -= OnDiagnosticsChanged;
        _positionDisplayTimer.Tick -= OnPositionDisplayTimerTick;
        _positionDisplayTimer.Stop();
    }

    private void ToggleOverlay()
    {
        _overlayWindowService.Toggle();
        OnPropertyChanged(nameof(OverlayButtonText));
    }

    private void ClearLyricsCache()
    {
        _lyricsLookupService.ClearCache();
        _diagnosticsService.ReportInfo("Lyrics cache cleared.");
        OnPropertyChanged(nameof(LyricsAvailabilityStatus));
    }

    private void OnOverlayVisibilityChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(OverlayButtonText));
    }

    private void OnTrackChanged(object? sender, TrackInfo track)
    {
        _currentTrack = track;
        _lastReportedPosition = track.Position;
        RestartPositionStopwatchIfPlaying(track.PlaybackStatus);
        OnPropertyChanged(nameof(ConnectionStatus));
        OnPropertyChanged(nameof(TrackTitle));
        OnPropertyChanged(nameof(ArtistName));
        OnPropertyChanged(nameof(AlbumName));
        OnPropertyChanged(nameof(PlaybackStatusText));
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(DurationText));
        OnPropertyChanged(nameof(LyricsAvailabilityStatus));
    }

    private void OnPlaybackStateChanged(object? sender, PlaybackStateChangedEventArgs e)
    {
        _currentTrack = new TrackInfo
        {
            Title = _currentTrack.Title,
            Artist = _currentTrack.Artist,
            Album = _currentTrack.Album,
            Duration = _currentTrack.Duration,
            Position = _currentTrack.Position,
            PlaybackStatus = e.PlaybackStatus,
            SourceApplicationIdentifier = _currentTrack.SourceApplicationIdentifier,
            TrackIdentityKey = _currentTrack.TrackIdentityKey
        };
        RestartPositionStopwatchIfPlaying(e.PlaybackStatus);

        OnPropertyChanged(nameof(PlaybackStatusText));
        OnPropertyChanged(nameof(LyricsAvailabilityStatus));
    }

    private void OnPositionChanged(object? sender, PlaybackPositionChangedEventArgs e)
    {
        _currentTrack = new TrackInfo
        {
            Title = _currentTrack.Title,
            Artist = _currentTrack.Artist,
            Album = _currentTrack.Album,
            Duration = e.Duration,
            Position = e.Position,
            PlaybackStatus = _currentTrack.PlaybackStatus,
            SourceApplicationIdentifier = _currentTrack.SourceApplicationIdentifier,
            TrackIdentityKey = _currentTrack.TrackIdentityKey
        };
        _lastReportedPosition = e.Position;
        RestartPositionStopwatchIfPlaying(_currentTrack.PlaybackStatus);

        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(DurationText));
    }

    private void OnPositionDisplayTimerTick(object? sender, EventArgs e)
    {
        if (_currentTrack.PlaybackStatus == PlaybackStatus.Playing)
        {
            OnPropertyChanged(nameof(PositionText));
        }
    }

    private void OnLyricsChanged(object? sender, LyricsChangedEventArgs e)
    {
        OnPropertyChanged(nameof(LyricsAvailabilityStatus));
    }

    private void OnDiagnosticsChanged(object? sender, EventArgs e)
    {
        if (!_dispatcher.CheckAccess())
        {
            _dispatcher.BeginInvoke(() => OnDiagnosticsChanged(sender, e));
            return;
        }

        OnPropertyChanged(nameof(DiagnosticSeverity));
        OnPropertyChanged(nameof(DiagnosticMessage));
        OnPropertyChanged(nameof(DiagnosticUpdatedAt));
    }

    private TimeSpan GetEstimatedPosition()
    {
        if (_currentTrack.PlaybackStatus != PlaybackStatus.Playing)
        {
            return _lastReportedPosition;
        }

        var estimatedPosition = _lastReportedPosition + _positionStopwatch.Elapsed;
        if (_currentTrack.Duration > TimeSpan.Zero && estimatedPosition > _currentTrack.Duration)
        {
            return _currentTrack.Duration;
        }

        return estimatedPosition;
    }

    private void RestartPositionStopwatchIfPlaying(PlaybackStatus playbackStatus)
    {
        if (playbackStatus == PlaybackStatus.Playing)
        {
            _positionStopwatch.Restart();
            return;
        }

        _positionStopwatch.Reset();
    }

    private static string FormatTime(TimeSpan value)
    {
        return value.TotalHours >= 1
            ? value.ToString(@"h\:mm\:ss")
            : value.ToString(@"m\:ss");
    }

    private static string FormatLyricsStatus(LyricsLookupStatus status)
    {
        return status switch
        {
            LyricsLookupStatus.Idle => "Lyrics idle.",
            LyricsLookupStatus.Searching => "Searching for lyrics...",
            LyricsLookupStatus.UsingCachedLyrics => "Using cached lyrics.",
            LyricsLookupStatus.SynchronizedLyricsLoaded => "Synchronized lyrics loaded.",
            LyricsLookupStatus.PlainLyricsLoaded => "Plain lyrics loaded.",
            LyricsLookupStatus.Unavailable => "Lyrics unavailable.",
            LyricsLookupStatus.NetworkUnavailable => "Lyrics provider unavailable.",
            LyricsLookupStatus.RateLimited => "Lyrics provider rate-limited.",
            LyricsLookupStatus.Error => "Lyrics lookup failed.",
            _ => "Lyrics status unknown."
        };
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
