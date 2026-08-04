using System.Diagnostics;
using System.Windows.Threading;
using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services.Media;
using SpotifyLyricsOverlay.App.ViewModels;

namespace SpotifyLyricsOverlay.App.Services.Lyrics;

public sealed class LyricsSynchronizationService : ILyricsSynchronizationService
{
    private readonly IMediaSessionService _mediaSessionService;
    private readonly ILyricsLookupService _lyricsLookupService;
    private readonly OverlaySettingsViewModel _settings;
    private readonly DispatcherTimer _updateTimer;
    private readonly PlaybackPositionEstimator _positionEstimator = new();
    private IReadOnlyList<LyricLine> _synchronizedLines = [];
    private PlaybackStatus _playbackStatus = PlaybackStatus.Unknown;

    public LyricsSynchronizationService(
        IMediaSessionService mediaSessionService,
        ILyricsLookupService lyricsLookupService,
        OverlaySettingsViewModel settings)
    {
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _lyricsLookupService = lyricsLookupService ?? throw new ArgumentNullException(nameof(lyricsLookupService));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        _mediaSessionService.TrackChanged += OnTrackChanged;
        _mediaSessionService.PlaybackStateChanged += OnPlaybackStateChanged;
        _mediaSessionService.PositionChanged += OnPositionChanged;
        _lyricsLookupService.LyricsChanged += OnLyricsChanged;

        _updateTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(150)
        };
        _updateTimer.Tick += OnUpdateTimerTick;
        _updateTimer.Start();
    }

    public event EventHandler<SynchronizedLyricsChangedEventArgs>? LinesChanged;

    public string PreviousLine { get; private set; } = "Waiting for Spotify";

    public string CurrentLine { get; private set; } = "Spotify not detected";

    public string NextLine { get; private set; } = "Open Spotify Desktop to begin.";

    public bool IsSynchronized { get; private set; }

    public bool IsPaused { get; private set; }

    public void Dispose()
    {
        _mediaSessionService.TrackChanged -= OnTrackChanged;
        _mediaSessionService.PlaybackStateChanged -= OnPlaybackStateChanged;
        _mediaSessionService.PositionChanged -= OnPositionChanged;
        _lyricsLookupService.LyricsChanged -= OnLyricsChanged;
        _updateTimer.Tick -= OnUpdateTimerTick;
        _updateTimer.Stop();
    }

    public void TogglePaused()
    {
        IsPaused = !IsPaused;
        if (IsPaused)
        {
            _updateTimer.Stop();
            return;
        }

        _positionEstimator.ReportPlaybackStatus(_playbackStatus);
        _updateTimer.Start();
        UpdateCurrentLines();
    }

    private void OnTrackChanged(object? sender, TrackInfo track)
    {
        _playbackStatus = track.PlaybackStatus;
        _positionEstimator.Reset(track.Position, track.PlaybackStatus);
        _synchronizedLines = [];

        if (!track.HasTrackMetadata)
        {
            Publish("Waiting for Spotify", track.Title, track.Artist, isSynchronized: false);
            return;
        }

        Publish(string.Empty, "Searching for lyrics...", string.Empty, isSynchronized: false);
    }

    private void OnPlaybackStateChanged(object? sender, PlaybackStateChangedEventArgs e)
    {
        _playbackStatus = e.PlaybackStatus;
        _positionEstimator.ReportPlaybackStatus(e.PlaybackStatus);
        UpdateCurrentLines();
    }

    private void OnPositionChanged(object? sender, PlaybackPositionChangedEventArgs e)
    {
        _positionEstimator.ReportPosition(e.Position);
        UpdateCurrentLines();
    }

    private void OnLyricsChanged(object? sender, LyricsChangedEventArgs e)
    {
        _synchronizedLines = [];

        if (e.LyricsResult?.HasSynchronizedLyrics == true)
        {
            _synchronizedLines = LrcParser.Parse(e.LyricsResult.SyncedLyrics);
            UpdateCurrentLines();
            return;
        }

        if (e.LyricsResult?.HasPlainLyrics == true)
        {
            var plainLyrics = e.LyricsResult.PlainLyrics ?? string.Empty;
            var plainLines = plainLyrics
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Take(3)
                .ToArray();
            Publish(
                plainLines.ElementAtOrDefault(0) ?? string.Empty,
                plainLines.ElementAtOrDefault(1) ?? plainLines.ElementAtOrDefault(0) ?? "Plain lyrics loaded",
                plainLines.ElementAtOrDefault(2) ?? string.Empty,
                isSynchronized: false);
            return;
        }

        var currentLine = e.Status switch
        {
            LyricsLookupStatus.Searching => "Searching for lyrics...",
            LyricsLookupStatus.UsingCachedLyrics => "Using cached lyrics",
            LyricsLookupStatus.RateLimited => "Lyrics provider rate-limited",
            LyricsLookupStatus.NetworkUnavailable => "Lyrics provider unavailable",
            LyricsLookupStatus.Error => "Lyrics lookup failed",
            LyricsLookupStatus.Unavailable => "Lyrics unavailable",
            _ => "Lyrics unavailable"
        };
        Publish(string.Empty, currentLine, string.Empty, isSynchronized: false);
    }

    private void OnUpdateTimerTick(object? sender, EventArgs e)
    {
        if (!IsPaused && _playbackStatus == PlaybackStatus.Playing && _synchronizedLines.Count > 0)
        {
            UpdateCurrentLines();
        }
    }

    private void UpdateCurrentLines()
    {
        if (_synchronizedLines.Count == 0)
        {
            return;
        }

        var adjustedPosition = GetEstimatedPosition() + TimeSpan.FromMilliseconds(_settings.SynchronizationOffsetMilliseconds);
        if (adjustedPosition < TimeSpan.Zero)
        {
            adjustedPosition = TimeSpan.Zero;
        }

        var lines = SynchronizedLyricSelector.SelectLines(_synchronizedLines, adjustedPosition);
        Publish(lines.PreviousLine, lines.CurrentLine, lines.NextLine, isSynchronized: true);
    }

    private TimeSpan GetEstimatedPosition()
    {
        return _positionEstimator.EstimatedPosition;
    }

    private void Publish(string previousLine, string currentLine, string nextLine, bool isSynchronized)
    {
        if (PreviousLine == previousLine
            && CurrentLine == currentLine
            && NextLine == nextLine
            && IsSynchronized == isSynchronized)
        {
            return;
        }

        PreviousLine = previousLine;
        CurrentLine = currentLine;
        NextLine = nextLine;
        IsSynchronized = isSynchronized;
        LinesChanged?.Invoke(this, new SynchronizedLyricsChangedEventArgs(previousLine, currentLine, nextLine, isSynchronized));
    }
}
