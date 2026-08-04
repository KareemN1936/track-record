using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services;
using SpotifyLyricsOverlay.App.Services.Lyrics;
using SpotifyLyricsOverlay.App.Services.Media;

namespace SpotifyLyricsOverlay.App.ViewModels;

public sealed class LyricsOverlayViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IOverlayWindowService _overlayWindowService;
    private readonly IMediaSessionService _mediaSessionService;
    private readonly ILyricsLookupService _lyricsLookupService;
    private readonly ILyricsSynchronizationService _lyricsSynchronizationService;
    private TrackInfo _currentTrack = TrackInfo.SpotifyNotDetected;
    private bool _isSettingsPanelVisible;

    public LyricsOverlayViewModel(
        IOverlayWindowService overlayWindowService,
        OverlaySettingsViewModel settings,
        IMediaSessionService mediaSessionService,
        ILyricsLookupService lyricsLookupService,
        ILyricsSynchronizationService lyricsSynchronizationService)
    {
        _overlayWindowService = overlayWindowService ?? throw new ArgumentNullException(nameof(overlayWindowService));
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _lyricsLookupService = lyricsLookupService ?? throw new ArgumentNullException(nameof(lyricsLookupService));
        _lyricsSynchronizationService = lyricsSynchronizationService ?? throw new ArgumentNullException(nameof(lyricsSynchronizationService));
        _currentTrack = _mediaSessionService.CurrentTrack ?? TrackInfo.SpotifyNotDetected;
        _mediaSessionService.TrackChanged += OnTrackChanged;
        _mediaSessionService.PlaybackStateChanged += OnPlaybackStateChanged;
        _lyricsLookupService.LyricsChanged += OnLyricsChanged;
        _lyricsSynchronizationService.LinesChanged += OnSynchronizedLinesChanged;
        HideOverlayCommand = new RelayCommand(_ => _overlayWindowService.Hide());
        ToggleOverlaySettingsCommand = new RelayCommand(_ => ToggleOverlaySettings());
        TogglePlayPauseCommand = new RelayCommand(_ => _ = _mediaSessionService.TogglePlayPauseAsync(CancellationToken.None));
        SkipNextCommand = new RelayCommand(_ => _ = _mediaSessionService.SkipNextAsync(CancellationToken.None));
        SkipPreviousCommand = new RelayCommand(_ => _ = _mediaSessionService.SkipPreviousAsync(CancellationToken.None));
    }

    public string PreviousLine => _lyricsSynchronizationService.PreviousLine;

    public string CurrentLine => _lyricsSynchronizationService.CurrentLine;

    public string NextLine => _lyricsSynchronizationService.NextLine;

    public string TrackTitle => _currentTrack.Title;

    public string ArtistName => _currentTrack.Artist;

    public byte[]? ArtworkBytes => _currentTrack.ArtworkBytes;

    public string TogglePlayPauseText => _currentTrack.PlaybackStatus == PlaybackStatus.Playing ? "Pause" : "Play";

    public bool IsSettingsPanelVisible
    {
        get => _isSettingsPanelVisible;
        private set
        {
            if (_isSettingsPanelVisible == value)
            {
                return;
            }

            _isSettingsPanelVisible = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(OverlayModeButtonText));
        }
    }

    public string OverlayModeButtonText => IsSettingsPanelVisible ? "Back to lyrics" : "Overlay settings";

    public string TogglePlayPauseGlyph => _currentTrack.PlaybackStatus == PlaybackStatus.Playing ? "⏸" : "▶";

    public OverlaySettingsViewModel Settings { get; }

    public ICommand HideOverlayCommand { get; }

    public ICommand ToggleOverlaySettingsCommand { get; }

    public ICommand TogglePlayPauseCommand { get; }

    public ICommand SkipNextCommand { get; }

    public ICommand SkipPreviousCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Dispose()
    {
        _mediaSessionService.TrackChanged -= OnTrackChanged;
        _mediaSessionService.PlaybackStateChanged -= OnPlaybackStateChanged;
        _lyricsLookupService.LyricsChanged -= OnLyricsChanged;
        _lyricsSynchronizationService.LinesChanged -= OnSynchronizedLinesChanged;
    }

    private void OnTrackChanged(object? sender, TrackInfo track)
    {
        _currentTrack = track;
        OnPropertyChanged(nameof(TrackTitle));
        OnPropertyChanged(nameof(ArtistName));
        OnPropertyChanged(nameof(ArtworkBytes));
        OnPropertyChanged(nameof(TogglePlayPauseText));
        OnPropertyChanged(nameof(TogglePlayPauseGlyph));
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
            ArtworkBytes = _currentTrack.ArtworkBytes,
            SourceApplicationIdentifier = _currentTrack.SourceApplicationIdentifier,
            TrackIdentityKey = _currentTrack.TrackIdentityKey
        };
        OnPropertyChanged(nameof(TogglePlayPauseText));
        OnPropertyChanged(nameof(TogglePlayPauseGlyph));
    }

    private void OnLyricsChanged(object? sender, LyricsChangedEventArgs e)
    {
        OnPropertyChanged(nameof(PreviousLine));
        OnPropertyChanged(nameof(CurrentLine));
        OnPropertyChanged(nameof(NextLine));
    }

    private void OnSynchronizedLinesChanged(object? sender, SynchronizedLyricsChangedEventArgs e)
    {
        OnPropertyChanged(nameof(PreviousLine));
        OnPropertyChanged(nameof(CurrentLine));
        OnPropertyChanged(nameof(NextLine));
    }

    private void ToggleOverlaySettings()
    {
        IsSettingsPanelVisible = !IsSettingsPanelVisible;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
