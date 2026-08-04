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
        _lyricsLookupService.LyricsChanged += OnLyricsChanged;
        _lyricsSynchronizationService.LinesChanged += OnSynchronizedLinesChanged;
        HideOverlayCommand = new RelayCommand(_ => _overlayWindowService.Hide());
    }

    public string PreviousLine => _lyricsSynchronizationService.PreviousLine;

    public string CurrentLine => _lyricsSynchronizationService.CurrentLine;

    public string NextLine => _lyricsSynchronizationService.NextLine;

    public string TrackTitle => _currentTrack.Title;

    public string ArtistName => _currentTrack.Artist;

    public OverlaySettingsViewModel Settings { get; }

    public ICommand HideOverlayCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Dispose()
    {
        _mediaSessionService.TrackChanged -= OnTrackChanged;
        _lyricsLookupService.LyricsChanged -= OnLyricsChanged;
        _lyricsSynchronizationService.LinesChanged -= OnSynchronizedLinesChanged;
    }

    private void OnTrackChanged(object? sender, TrackInfo track)
    {
        _currentTrack = track;
        OnPropertyChanged(nameof(TrackTitle));
        OnPropertyChanged(nameof(ArtistName));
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

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
