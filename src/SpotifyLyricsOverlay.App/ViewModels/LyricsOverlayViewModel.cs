using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services;
using SpotifyLyricsOverlay.App.Services.Media;

namespace SpotifyLyricsOverlay.App.ViewModels;

public sealed class LyricsOverlayViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IOverlayWindowService _overlayWindowService;
    private readonly IMediaSessionService _mediaSessionService;
    private TrackInfo _currentTrack = TrackInfo.SpotifyNotDetected;

    public LyricsOverlayViewModel(
        IOverlayWindowService overlayWindowService,
        OverlaySettingsViewModel settings,
        IMediaSessionService mediaSessionService)
    {
        _overlayWindowService = overlayWindowService ?? throw new ArgumentNullException(nameof(overlayWindowService));
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _currentTrack = _mediaSessionService.CurrentTrack ?? TrackInfo.SpotifyNotDetected;
        _mediaSessionService.TrackChanged += OnTrackChanged;
        HideOverlayCommand = new RelayCommand(_ => _overlayWindowService.Hide());
    }

    public string PreviousLine => _currentTrack.HasTrackMetadata ? string.Empty : "Waiting for Spotify";

    public string CurrentLine => _currentTrack.HasTrackMetadata ? "Searching for lyrics..." : _currentTrack.Title;

    public string NextLine => _currentTrack.HasTrackMetadata ? string.Empty : _currentTrack.Artist;

    public string TrackTitle => _currentTrack.Title;

    public string ArtistName => _currentTrack.Artist;

    public OverlaySettingsViewModel Settings { get; }

    public ICommand HideOverlayCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Dispose()
    {
        _mediaSessionService.TrackChanged -= OnTrackChanged;
    }

    private void OnTrackChanged(object? sender, TrackInfo track)
    {
        _currentTrack = track;
        OnPropertyChanged(nameof(PreviousLine));
        OnPropertyChanged(nameof(CurrentLine));
        OnPropertyChanged(nameof(NextLine));
        OnPropertyChanged(nameof(TrackTitle));
        OnPropertyChanged(nameof(ArtistName));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
