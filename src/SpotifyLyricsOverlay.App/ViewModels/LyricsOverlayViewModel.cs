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
    private TrackInfo _currentTrack = TrackInfo.SpotifyNotDetected;

    public LyricsOverlayViewModel(
        IOverlayWindowService overlayWindowService,
        OverlaySettingsViewModel settings,
        IMediaSessionService mediaSessionService,
        ILyricsLookupService lyricsLookupService)
    {
        _overlayWindowService = overlayWindowService ?? throw new ArgumentNullException(nameof(overlayWindowService));
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _lyricsLookupService = lyricsLookupService ?? throw new ArgumentNullException(nameof(lyricsLookupService));
        _currentTrack = _mediaSessionService.CurrentTrack ?? TrackInfo.SpotifyNotDetected;
        _mediaSessionService.TrackChanged += OnTrackChanged;
        _lyricsLookupService.LyricsChanged += OnLyricsChanged;
        HideOverlayCommand = new RelayCommand(_ => _overlayWindowService.Hide());
    }

    public string PreviousLine => GetOverlayLines().PreviousLine;

    public string CurrentLine => GetOverlayLines().CurrentLine;

    public string NextLine => GetOverlayLines().NextLine;

    public string TrackTitle => _currentTrack.Title;

    public string ArtistName => _currentTrack.Artist;

    public OverlaySettingsViewModel Settings { get; }

    public ICommand HideOverlayCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Dispose()
    {
        _mediaSessionService.TrackChanged -= OnTrackChanged;
        _lyricsLookupService.LyricsChanged -= OnLyricsChanged;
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

    private void OnLyricsChanged(object? sender, LyricsChangedEventArgs e)
    {
        OnPropertyChanged(nameof(PreviousLine));
        OnPropertyChanged(nameof(CurrentLine));
        OnPropertyChanged(nameof(NextLine));
    }

    private OverlayLines GetOverlayLines()
    {
        if (!_currentTrack.HasTrackMetadata)
        {
            return new OverlayLines("Waiting for Spotify", _currentTrack.Title, _currentTrack.Artist);
        }

        return _lyricsLookupService.CurrentStatus switch
        {
            LyricsLookupStatus.Searching => new OverlayLines(string.Empty, "Searching for lyrics...", string.Empty),
            LyricsLookupStatus.SynchronizedLyricsLoaded => CreateLoadedLyricsLines("Synchronized lyrics loaded"),
            LyricsLookupStatus.PlainLyricsLoaded => CreateLoadedLyricsLines("Plain lyrics loaded"),
            LyricsLookupStatus.RateLimited => new OverlayLines(string.Empty, "Lyrics provider rate-limited", string.Empty),
            LyricsLookupStatus.NetworkUnavailable => new OverlayLines(string.Empty, "Lyrics provider unavailable", string.Empty),
            LyricsLookupStatus.Error => new OverlayLines(string.Empty, "Lyrics lookup failed", string.Empty),
            LyricsLookupStatus.Unavailable => new OverlayLines(string.Empty, "Lyrics unavailable", string.Empty),
            _ => new OverlayLines(string.Empty, "Searching for lyrics...", string.Empty)
        };
    }

    private OverlayLines CreateLoadedLyricsLines(string fallback)
    {
        var currentLyrics = _lyricsLookupService.CurrentLyrics;
        var previewLines = currentLyrics?.HasSynchronizedLyrics == true
            ? LrcParser.Parse(currentLyrics.SyncedLyrics)
                .Select(static line => line.Text)
                .Where(static line => !string.IsNullOrWhiteSpace(line))
                .Take(3)
                .ToArray()
            : currentLyrics?.PlainLyrics?
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(static line => !string.IsNullOrWhiteSpace(line))
                .Take(3)
                .ToArray();

        previewLines ??= currentLyrics?.SyncedLyrics?
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static line => !string.IsNullOrWhiteSpace(line))
            .Take(3)
            .ToArray();

        if (previewLines is null || previewLines.Length == 0)
        {
            return new OverlayLines(string.Empty, fallback, string.Empty);
        }

        return new OverlayLines(
            previewLines.ElementAtOrDefault(0) ?? string.Empty,
            previewLines.ElementAtOrDefault(1) ?? previewLines[0],
            previewLines.ElementAtOrDefault(2) ?? string.Empty);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private sealed record OverlayLines(string PreviousLine, string CurrentLine, string NextLine);
}
