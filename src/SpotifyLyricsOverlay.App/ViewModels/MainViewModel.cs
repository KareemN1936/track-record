using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services;
using SpotifyLyricsOverlay.App.Services.Media;

namespace SpotifyLyricsOverlay.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IOverlayWindowService _overlayWindowService;
    private readonly IMediaSessionService _mediaSessionService;
    private TrackInfo _currentTrack = TrackInfo.SpotifyNotDetected;

    public MainViewModel(
        IOverlayWindowService overlayWindowService,
        OverlaySettingsViewModel overlaySettings,
        IMediaSessionService mediaSessionService)
    {
        _overlayWindowService = overlayWindowService ?? throw new ArgumentNullException(nameof(overlayWindowService));
        OverlaySettings = overlaySettings ?? throw new ArgumentNullException(nameof(overlaySettings));
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _currentTrack = _mediaSessionService.CurrentTrack ?? TrackInfo.SpotifyNotDetected;

        _overlayWindowService.VisibilityChanged += OnOverlayVisibilityChanged;
        _mediaSessionService.TrackChanged += OnTrackChanged;
        _mediaSessionService.PlaybackStateChanged += OnPlaybackStateChanged;
        _mediaSessionService.PositionChanged += OnPositionChanged;

        ToggleOverlayCommand = new RelayCommand(_ => ToggleOverlay());
        ResetOverlayLayoutCommand = new RelayCommand(_ => _overlayWindowService.ResetLayout());
    }

    public string ApplicationName { get; } = "Spotify Lyrics Overlay";

    public string StatusMessage { get; } = "Application initialized successfully.";

    public ICommand ToggleOverlayCommand { get; }

    public ICommand ResetOverlayLayoutCommand { get; }

    public OverlaySettingsViewModel OverlaySettings { get; }

    public string OverlayButtonText => _overlayWindowService.IsVisible ? "Hide Lyrics" : "Show Lyrics";

    public string ConnectionStatus => _mediaSessionService.IsSpotifyAvailable ? "Spotify detected" : "Spotify not detected";

    public string TrackTitle => _currentTrack.Title;

    public string ArtistName => _currentTrack.Artist;

    public string AlbumName => string.IsNullOrWhiteSpace(_currentTrack.Album) ? "Album unavailable" : _currentTrack.Album;

    public string PlaybackStatusText => _currentTrack.PlaybackStatus.ToString();

    public string PositionText => FormatTime(_currentTrack.Position);

    public string DurationText => _currentTrack.Duration > TimeSpan.Zero ? FormatTime(_currentTrack.Duration) : "--:--";

    public string LyricsAvailabilityStatus => _currentTrack.HasTrackMetadata
        ? "Searching for lyrics..."
        : "Lyrics unavailable until Spotify playback is detected.";

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Dispose()
    {
        _overlayWindowService.VisibilityChanged -= OnOverlayVisibilityChanged;
        _mediaSessionService.TrackChanged -= OnTrackChanged;
        _mediaSessionService.PlaybackStateChanged -= OnPlaybackStateChanged;
        _mediaSessionService.PositionChanged -= OnPositionChanged;
    }

    private void ToggleOverlay()
    {
        _overlayWindowService.Toggle();
        OnPropertyChanged(nameof(OverlayButtonText));
    }

    private void OnOverlayVisibilityChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(OverlayButtonText));
    }

    private void OnTrackChanged(object? sender, TrackInfo track)
    {
        _currentTrack = track;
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

        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(DurationText));
    }

    private static string FormatTime(TimeSpan value)
    {
        return value.TotalHours >= 1
            ? value.ToString(@"h\:mm\:ss")
            : value.ToString(@"m\:ss");
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
