using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using SpotifyLyricsOverlay.App.Models;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace SpotifyLyricsOverlay.App.Services.Media;

public sealed class SpotifyMediaSessionService : IMediaSessionService
{
    private readonly Dispatcher _dispatcher;
    private readonly object _gate = new();
    private GlobalSystemMediaTransportControlsSessionManager? _sessionManager;
    private GlobalSystemMediaTransportControlsSession? _spotifySession;
    private bool _isStarted;
    private bool _isDisposed;

    public SpotifyMediaSessionService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    public event EventHandler<TrackInfo>? TrackChanged;

    public event EventHandler<PlaybackStateChangedEventArgs>? PlaybackStateChanged;

    public event EventHandler<PlaybackPositionChangedEventArgs>? PositionChanged;

    public TrackInfo? CurrentTrack { get; private set; }

    public bool IsSpotifyAvailable { get; private set; }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        if (_isStarted)
        {
            await RefreshAsync(cancellationToken);
            return;
        }

        try
        {
            _sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            cancellationToken.ThrowIfCancellationRequested();
            _sessionManager.SessionsChanged += OnSessionsChanged;
            _sessionManager.CurrentSessionChanged += OnCurrentSessionChanged;
            _isStarted = true;
            await RefreshAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or FileNotFoundException)
        {
            Debug.WriteLine($"Could not start Spotify media session service. {ex.Message}");
            PublishTrack(TrackInfo.SpotifyNotDetected);
        }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        if (_sessionManager is null)
        {
            PublishTrack(TrackInfo.SpotifyNotDetected);
            return;
        }

        GlobalSystemMediaTransportControlsSession? selectedSession;
        try
        {
            selectedSession = FindSpotifySession(_sessionManager);
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not inspect media sessions. {ex.Message}");
            selectedSession = null;
        }

        cancellationToken.ThrowIfCancellationRequested();
        SetSpotifySession(selectedSession);

        if (selectedSession is null)
        {
            PublishTrack(TrackInfo.SpotifyNotDetected);
            return;
        }

        await PublishSessionSnapshotAsync(selectedSession, cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        if (_isDisposed)
        {
            return ValueTask.CompletedTask;
        }

        _isDisposed = true;

        if (_sessionManager is not null)
        {
            _sessionManager.SessionsChanged -= OnSessionsChanged;
            _sessionManager.CurrentSessionChanged -= OnCurrentSessionChanged;
            _sessionManager = null;
        }

        SetSpotifySession(null);
        return ValueTask.CompletedTask;
    }

    public async Task TogglePlayPauseAsync(CancellationToken cancellationToken)
    {
        var session = _spotifySession;
        if (session is null)
        {
            return;
        }

        try
        {
            var playbackStatus = GetPlaybackStatus(session);
            if (playbackStatus == PlaybackStatus.Playing)
            {
                await session.TryPauseAsync();
                return;
            }

            await session.TryPlayAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not toggle Spotify playback. {ex.Message}");
        }
    }

    public async Task SkipNextAsync(CancellationToken cancellationToken)
    {
        var session = _spotifySession;
        if (session is null)
        {
            return;
        }

        try
        {
            await session.TrySkipNextAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not skip to next Spotify track. {ex.Message}");
        }
    }

    public async Task SkipPreviousAsync(CancellationToken cancellationToken)
    {
        var session = _spotifySession;
        if (session is null)
        {
            return;
        }

        try
        {
            await session.TrySkipPreviousAsync();
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not skip to previous Spotify track. {ex.Message}");
        }
    }

    private GlobalSystemMediaTransportControlsSession? FindSpotifySession(GlobalSystemMediaTransportControlsSessionManager sessionManager)
    {
        var currentSession = sessionManager.GetCurrentSession();
        if (IsSpotifySession(currentSession))
        {
            return currentSession;
        }

        return sessionManager.GetSessions().FirstOrDefault(IsSpotifySession);
    }

    private static bool IsSpotifySession(GlobalSystemMediaTransportControlsSession? session)
    {
        if (session is null)
        {
            return false;
        }

        var sourceIdentifier = session.SourceAppUserModelId;
        return !string.IsNullOrWhiteSpace(sourceIdentifier)
            && sourceIdentifier.Contains("spotify", StringComparison.OrdinalIgnoreCase);
    }

    private void SetSpotifySession(GlobalSystemMediaTransportControlsSession? session)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_spotifySession, session))
            {
                return;
            }

            if (_spotifySession is not null)
            {
                _spotifySession.MediaPropertiesChanged -= OnMediaPropertiesChanged;
                _spotifySession.PlaybackInfoChanged -= OnPlaybackInfoChanged;
                _spotifySession.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
            }

            _spotifySession = session;

            if (_spotifySession is not null)
            {
                _spotifySession.MediaPropertiesChanged += OnMediaPropertiesChanged;
                _spotifySession.PlaybackInfoChanged += OnPlaybackInfoChanged;
                _spotifySession.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
            }
        }
    }

    private async Task PublishSessionSnapshotAsync(
        GlobalSystemMediaTransportControlsSession session,
        CancellationToken cancellationToken)
    {
        var playbackStatus = GetPlaybackStatus(session);
        var timeline = GetTimelineProperties(session);
        var sourceIdentifier = session.SourceAppUserModelId ?? string.Empty;

        try
        {
            var mediaProperties = await session.TryGetMediaPropertiesAsync();
            cancellationToken.ThrowIfCancellationRequested();

            var title = mediaProperties.Title?.Trim() ?? string.Empty;
            var artist = mediaProperties.Artist?.Trim() ?? string.Empty;
            var album = mediaProperties.AlbumTitle?.Trim() ?? string.Empty;
            var artworkBytes = await ReadThumbnailBytesAsync(mediaProperties.Thumbnail, cancellationToken);

            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist))
            {
                PublishTrack(TrackInfo.NothingPlaying.WithSource(sourceIdentifier, playbackStatus, timeline.Position, timeline.Duration));
                return;
            }

            var track = new TrackInfo
            {
                Title = title,
                Artist = artist,
                Album = album,
                Duration = timeline.Duration,
                Position = timeline.Position,
                PlaybackStatus = playbackStatus,
                ArtworkBytes = artworkBytes,
                SourceApplicationIdentifier = sourceIdentifier,
                TrackIdentityKey = CreateTrackIdentityKey(sourceIdentifier, title, artist, album, timeline.Duration)
            };

            PublishTrack(track);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not read Spotify media properties. {ex.Message}");
            PublishTrack(TrackInfo.NothingPlaying.WithSource(sourceIdentifier, playbackStatus, timeline.Position, timeline.Duration));
        }
    }

    private static TimelineSnapshot GetTimelineProperties(
        GlobalSystemMediaTransportControlsSession session)
    {
        try
        {
            var timeline = session.GetTimelineProperties();
            return new TimelineSnapshot(timeline.Position, timeline.EndTime);
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not read Spotify timeline properties. {ex.Message}");
            return TimelineSnapshot.Empty;
        }
    }

    private static PlaybackStatus GetPlaybackStatus(GlobalSystemMediaTransportControlsSession session)
    {
        try
        {
            var playbackInfo = session.GetPlaybackInfo();
            return playbackInfo.PlaybackStatus switch
            {
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => PlaybackStatus.Playing,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => PlaybackStatus.Paused,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped => PlaybackStatus.Stopped,
                _ => PlaybackStatus.Unknown
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not read Spotify playback info. {ex.Message}");
            return PlaybackStatus.Unknown;
        }
    }

    private static string CreateTrackIdentityKey(
        string sourceIdentifier,
        string title,
        string artist,
        string album,
        TimeSpan duration)
    {
        return string.Join(
            '|',
            sourceIdentifier,
            title,
            artist,
            album,
            Math.Round(duration.TotalMilliseconds)).ToLowerInvariant();
    }

    private void PublishTrack(TrackInfo track)
    {
        CurrentTrack = track;
        IsSpotifyAvailable = track != TrackInfo.SpotifyNotDetected;
        RaiseOnDispatcher(() =>
        {
            TrackChanged?.Invoke(this, track);
            PlaybackStateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(track.PlaybackStatus));
            PositionChanged?.Invoke(this, new PlaybackPositionChangedEventArgs(track.Position, track.Duration));
        });
    }

    private void PublishPlaybackAndTimeline(GlobalSystemMediaTransportControlsSession session)
    {
        var playbackStatus = GetPlaybackStatus(session);
        var timeline = GetTimelineProperties(session);

        if (CurrentTrack is not null)
        {
            CurrentTrack = new TrackInfo
            {
                Title = CurrentTrack.Title,
                Artist = CurrentTrack.Artist,
                Album = CurrentTrack.Album,
                Duration = timeline.Duration,
                Position = timeline.Position,
                PlaybackStatus = playbackStatus,
                ArtworkBytes = CurrentTrack.ArtworkBytes,
                SourceApplicationIdentifier = CurrentTrack.SourceApplicationIdentifier,
                TrackIdentityKey = CurrentTrack.TrackIdentityKey
            };
        }

        RaiseOnDispatcher(() =>
        {
            PlaybackStateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(playbackStatus));
            PositionChanged?.Invoke(this, new PlaybackPositionChangedEventArgs(timeline.Position, timeline.Duration));
        });
    }

    private void RaiseOnDispatcher(Action action)
    {
        if (_dispatcher.CheckAccess())
        {
            action();
            return;
        }

        _dispatcher.BeginInvoke(action);
    }

    private static async Task<byte[]?> ReadThumbnailBytesAsync(
        IRandomAccessStreamReference? thumbnail,
        CancellationToken cancellationToken)
    {
        if (thumbnail is null)
        {
            return null;
        }

        try
        {
            using var randomAccessStream = await thumbnail.OpenReadAsync();
            cancellationToken.ThrowIfCancellationRequested();
            if (randomAccessStream.Size == 0 || randomAccessStream.Size > 10 * 1024 * 1024)
            {
                return null;
            }

            using var inputStream = randomAccessStream.GetInputStreamAt(0);
            using var dataReader = new DataReader(inputStream);
            var bytesToRead = (uint)randomAccessStream.Size;
            await dataReader.LoadAsync(bytesToRead);
            cancellationToken.ThrowIfCancellationRequested();

            var bytes = new byte[bytesToRead];
            dataReader.ReadBytes(bytes);
            return bytes;
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or IOException)
        {
            Debug.WriteLine($"Could not read Spotify artwork thumbnail. {ex.Message}");
            return null;
        }
    }

    private async void OnSessionsChanged(
        GlobalSystemMediaTransportControlsSessionManager sender,
        SessionsChangedEventArgs args)
    {
        await RefreshSafelyAsync();
    }

    private async void OnCurrentSessionChanged(
        GlobalSystemMediaTransportControlsSessionManager sender,
        CurrentSessionChangedEventArgs args)
    {
        await RefreshSafelyAsync();
    }

    private async void OnMediaPropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender,
        MediaPropertiesChangedEventArgs args)
    {
        if (!ReferenceEquals(sender, _spotifySession))
        {
            return;
        }

        await PublishSessionSnapshotSafelyAsync(sender);
    }

    private void OnPlaybackInfoChanged(
        GlobalSystemMediaTransportControlsSession sender,
        PlaybackInfoChangedEventArgs args)
    {
        if (!ReferenceEquals(sender, _spotifySession))
        {
            return;
        }

        PublishPlaybackAndTimeline(sender);
    }

    private void OnTimelinePropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender,
        TimelinePropertiesChangedEventArgs args)
    {
        if (!ReferenceEquals(sender, _spotifySession))
        {
            return;
        }

        PublishPlaybackAndTimeline(sender);
    }

    private async Task RefreshSafelyAsync()
    {
        if (_isDisposed)
        {
            return;
        }

        try
        {
            await RefreshAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Debug.WriteLine($"Could not refresh Spotify media sessions. {ex.Message}");
        }
    }

    private async Task PublishSessionSnapshotSafelyAsync(GlobalSystemMediaTransportControlsSession session)
    {
        try
        {
            await PublishSessionSnapshotAsync(session, CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Debug.WriteLine($"Could not publish Spotify media snapshot. {ex.Message}");
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
    }

    private sealed record TimelineSnapshot(TimeSpan Position, TimeSpan Duration)
    {
        public static TimelineSnapshot Empty { get; } = new(TimeSpan.Zero, TimeSpan.Zero);
    }
}

file static class TrackInfoExtensions
{
    public static TrackInfo WithSource(
        this TrackInfo track,
        string sourceApplicationIdentifier,
        PlaybackStatus playbackStatus,
        TimeSpan position,
        TimeSpan duration)
    {
        return new TrackInfo
        {
            Title = track.Title,
            Artist = track.Artist,
            Album = track.Album,
            Duration = duration,
            Position = position,
            PlaybackStatus = playbackStatus,
            ArtworkBytes = track.ArtworkBytes,
            SourceApplicationIdentifier = sourceApplicationIdentifier,
            TrackIdentityKey = track.TrackIdentityKey
        };
    }
}
