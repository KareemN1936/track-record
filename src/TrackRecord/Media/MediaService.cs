using System.Runtime.InteropServices;
using TrackRecord.Platform;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Windows.System;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using SessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using SessionStatus = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace TrackRecord.Media;

/// <summary>
/// Follows a music player through the media controls built into Windows, the same source the volume flyout uses.
/// No account, no player API. Everything is driven by events and handled on the thread that created the service.
/// </summary>
internal sealed class MediaService(PlaybackClock clock, TimeProvider time)
{
    /// <summary>After a skip the player reports the new title before the new length and position.</summary>
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(350);
    private const int MostSettleChecks = 4;
    private const int MostRetries = 5;
    private static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LongestRetry = TimeSpan.FromMinutes(1);
    private const uint LargestCover = 8 * 1024 * 1024;

    private readonly DispatcherQueue _queue = DispatcherQueue.GetForCurrentThread();
    private SessionManager? _manager;
    private Session? _session;
    private bool _anyPlayer;
    private bool _isStudying;
    private bool _isRefreshing;
    private bool _needsRefresh;
    private int _settleChecks;
    private DateTimeOffset _trackStarted;
    private byte[]? _cover;
    private bool _awaitsCover;
    private IReadOnlyList<Session> _watched = [];
    private int _retries;
    private (DateTimeOffset Updated, TimeSpan Position, TimeSpan End) _lastReport;

    /// <summary>A different song, or null when the player closed or has nothing loaded.</summary>
    public event Action<Track?>? TrackChanged;

    /// <summary>The song's real length arrived, so it can now be looked up.</summary>
    public event Action<Track>? TrackSettled;

    public event Action<byte[]?>? CoverChanged;

    /// <summary>The next song of the same album has the cover that is already known.</summary>
    public event Action? CoverStayed;

    /// <summary>Playing, paused, or jumped to another position.</summary>
    public event Action? PlaybackChanged;

    public Track? Track { get; private set; }

    public bool CanSeek { get; private set; }

    /// <summary>
    /// A session listens to every player, but the titles of videos are nobody's business: lyrics are only looked up for
    /// Spotify, unless the user asked for more.
    /// </summary>
    public bool MayLookUpLyrics => _anyPlayer || PlayerChoice.IsSpotify(_session?.SourceAppUserModelId);

    public async Task StartAsync(bool anyPlayer)
    {
        _anyPlayer = anyPlayer;
        for (var pause = FirstRetry; _manager is null; pause = pause < LongestRetry ? pause * 2 : pause)
        {
            try
            {
                _manager = await SessionManager.RequestAsync();
            }
            catch (Exception exception) when (IsPlayerGone(exception))
            {
                // Can happen right after signing in, before Windows has started this service.
                await Task.Delay(pause);
            }
        }

        _manager.SessionsChanged += (_, _) => Queue(OnSessionsChanged);
        _manager.CurrentSessionChanged += (_, _) => Queue(Refresh);
        WatchOthers();
        Refresh();
    }

    public void Follow(bool anyPlayer, bool isStudying)
    {
        if (_anyPlayer == anyPlayer && _isStudying == isStudying)
        {
            return;
        }

        _anyPlayer = anyPlayer;
        _isStudying = isStudying;
        WatchOthers();
        Refresh();
    }

    /// <summary>
    /// During a session any player may start playing, and Windows does not always call that a change of the current one.
    /// </summary>
    private void WatchOthers()
    {
        var before = _watched;
        _watched = [];
        try
        {
            foreach (var session in before)
            {
                session.PlaybackInfoChanged -= OnAnyPlaybackChanged;
            }

            if (_manager is null || !_isStudying)
            {
                return;
            }

            _watched = [.. _manager.GetSessions()];
            foreach (var session in _watched)
            {
                session.PlaybackInfoChanged += OnAnyPlaybackChanged;
            }
        }
        catch (Exception exception) when (IsPlayerGone(exception))
        {
            // A player closed at this very moment, which is announced and brings us back here.
        }
    }

    private void OnSessionsChanged()
    {
        WatchOthers();
        Refresh();
    }

    public void TogglePlay() => Send(static session => session.TryTogglePlayPauseAsync().AsTask());

    public void Next() => Send(static session => session.TrySkipNextAsync().AsTask());

    public void Previous() => Send(static session => session.TrySkipPreviousAsync().AsTask());

    public void Seek(TimeSpan position) => Send(session => session.TryChangePlaybackPositionAsync(position.Ticks).AsTask());

    public async void Refresh()
    {
        if (_isRefreshing)
        {
            _needsRefresh = true;
            return;
        }

        _isRefreshing = true;
        try
        {
            do
            {
                _needsRefresh = false;
                Attach(FindSession());
                await ReadAsync();
            } while (_needsRefresh);
            _retries = 0;
        }
        catch (Exception exception) when (IsPlayerGone(exception))
        {
            // The player closed between two calls, or restarted so quickly that this is still its old session.
            Attach(null);
            SetTrack(null);
            if (_retries < MostRetries)
            {
                _retries++;
                RefreshLater();
            }
        }
        finally
        {
            _isRefreshing = false;
            if (_needsRefresh)
            {
                Queue(Refresh);
            }
        }
    }

    private async void RefreshLater()
    {
        await Task.Delay(FirstRetry);
        Refresh();
    }

    private void Queue(Action action) => _queue.TryEnqueue(() => CrashReport.Guard(action));

    private static bool IsPlayerGone(Exception exception) =>
        exception
            is COMException
                or InvalidOperationException
                or UnauthorizedAccessException
                or IOException
                or InvalidCastException
                or ArgumentException;

    private Session? FindSession()
    {
        if (_manager is null)
        {
            return null;
        }

        var sessions = _manager.GetSessions();
        var current = _manager.GetCurrentSession()?.SourceAppUserModelId;
        var players = sessions
            .Select(session => new PlayerChoice.Player(
                session.SourceAppUserModelId ?? string.Empty,
                _isStudying && session.GetPlaybackInfo().PlaybackStatus == SessionStatus.Playing,
                session.SourceAppUserModelId == current
            ))
            .ToList();
        var pick = PlayerChoice.Pick(players, _anyPlayer, _isStudying, _session?.SourceAppUserModelId);
        return pick < 0 ? null : sessions[pick];
    }

    private void Attach(Session? session)
    {
        // Windows returns a new object for the same player each time, so compare the player, not the object.
        if (session?.SourceAppUserModelId == _session?.SourceAppUserModelId && _session is not null)
        {
            return;
        }

        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= OnPropertiesChanged;
            _session.PlaybackInfoChanged -= OnPlaybackChanged;
            _session.TimelinePropertiesChanged -= OnTimelineChanged;
        }

        _session = session;
        if (_session is not null)
        {
            _session.MediaPropertiesChanged += OnPropertiesChanged;
            _session.PlaybackInfoChanged += OnPlaybackChanged;
            _session.TimelinePropertiesChanged += OnTimelineChanged;
        }
    }

    private void OnPropertiesChanged(Session sender, MediaPropertiesChangedEventArgs args) => Queue(Refresh);

    private void OnPlaybackChanged(Session sender, PlaybackInfoChangedEventArgs args) => Queue(ReadPlaybackSafely);

    private void OnAnyPlaybackChanged(Session sender, PlaybackInfoChangedEventArgs args) => Queue(ChangePlayerIfNeeded);

    /// <summary>Reading a song again with its cover is work, so it is only done when another player takes over.</summary>
    private void ChangePlayerIfNeeded()
    {
        try
        {
            if (FindSession()?.SourceAppUserModelId == _session?.SourceAppUserModelId)
            {
                return;
            }
        }
        catch (Exception exception) when (IsPlayerGone(exception))
        {
            // Refreshing sorts this out.
        }

        Refresh();
    }

    private void OnTimelineChanged(Session sender, TimelinePropertiesChangedEventArgs args) => Queue(ReadPlaybackSafely);

    private async Task ReadAsync()
    {
        var session = _session;
        if (session is null)
        {
            SetTrack(null);
            return;
        }

        var properties = await session.TryGetMediaPropertiesAsync();
        var title = properties?.Title?.Trim() ?? string.Empty;
        if (properties is null || title.Length == 0)
        {
            SetTrack(null);
            return;
        }

        var track = new Track(
            title,
            properties.Artist?.Trim() ?? string.Empty,
            properties.AlbumTitle?.Trim() ?? string.Empty,
            TimeSpan.Zero
        )
        {
            IsFromSpotify = PlayerChoice.IsSpotify(session.SourceAppUserModelId),
        };
        if (!track.IsSameSong(Track))
        {
            SetTrack(track);
        }

        ReadPlayback();
        SetCover(await ReadCoverAsync(properties.Thumbnail));
    }

    private void SetTrack(Track? track)
    {
        if (track is null && Track is null)
        {
            return;
        }

        Track = track;
        _trackStarted = time.GetUtcNow();
        _settleChecks = 0;
        _lastReport = default;
        clock.Restart(TimeSpan.Zero);
        _awaitsCover = track is not null;
        if (track is null)
        {
            clock.Report(TimeSpan.Zero, TimeSpan.Zero, false, TimeSpan.Zero);
        }

        // The song goes first: taking its cover away while it still counts as playing would take its colour too.
        TrackChanged?.Invoke(track);
        if (track is null)
        {
            SetCover(null);
        }

        PlaybackChanged?.Invoke();
    }

    private void ReadPlaybackSafely()
    {
        try
        {
            ReadPlayback();
        }
        catch (Exception exception) when (IsPlayerGone(exception))
        {
            Refresh();
        }
    }

    private void ReadPlayback()
    {
        if (_session is null || Track is null)
        {
            return;
        }

        var playback = _session.GetPlaybackInfo();
        var timeline = _session.GetTimelineProperties();
        var isPlaying = playback.PlaybackStatus == SessionStatus.Playing;
        CanSeek = playback.Controls.IsPlaybackPositionEnabled;

        // A report from before the skip still describes the previous song.
        var isStale =
            _trackStarted - timeline.LastUpdatedTime > TimeSpan.FromSeconds(1.5)
            && _settleChecks < MostSettleChecks
            && Track.Duration == TimeSpan.Zero;
        if (isStale)
        {
            clock.Report(clock.Position, TimeSpan.Zero, isPlaying, TimeSpan.Zero);
            _settleChecks++;
            CheckAgainLater();
            PlaybackChanged?.Invoke();
            return;
        }

        // Pausing and resuming is announced before the position that belongs to it. Until that arrives the clock's own
        // estimate is better than an old report, whose age would include the whole pause.
        var report = (timeline.LastUpdatedTime, timeline.Position, timeline.EndTime);
        if (report == _lastReport)
        {
            clock.SetPlaying(isPlaying);
            PlaybackChanged?.Invoke();
            return;
        }

        _lastReport = report;
        var age = isPlaying ? time.GetUtcNow() - timeline.LastUpdatedTime : TimeSpan.Zero;
        var length = timeline.EndTime - timeline.StartTime;
        if (length <= TimeSpan.Zero)
        {
            // Some players clear the length for a moment; the song is still the same.
            length = Track.Duration;
        }

        clock.Report(timeline.Position - timeline.StartTime, age, isPlaying, length);
        if (Track.Duration != length && (Track.Duration == TimeSpan.Zero || (Track.Duration - length).Duration() > TimeSpan.FromSeconds(1)))
        {
            Track = Track with { Duration = length };
            TrackSettled?.Invoke(Track);
        }

        PlaybackChanged?.Invoke();
    }

    private async void CheckAgainLater()
    {
        await Task.Delay(SettleTime);
        ReadPlaybackSafely();
    }

    private void SetCover(byte[]? cover)
    {
        var isNewSong = _awaitsCover;
        _awaitsCover = false;
        if (cover is null ? _cover is null : _cover is not null && cover.AsSpan().SequenceEqual(_cover))
        {
            if (isNewSong)
            {
                CoverStayed?.Invoke();
            }

            return;
        }

        _cover = cover;
        CoverChanged?.Invoke(cover);
    }

    private static async Task<byte[]?> ReadCoverAsync(IRandomAccessStreamReference? reference)
    {
        if (reference is null)
        {
            return null;
        }

        try
        {
            using var stream = await reference.OpenReadAsync();
            if (stream.Size is 0 or > LargestCover)
            {
                return null;
            }

            var buffer = new Windows.Storage.Streams.Buffer((uint)stream.Size);
            await stream.ReadAsync(buffer, buffer.Capacity, InputStreamOptions.None);
            return System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.ToArray(buffer);
        }
        catch (Exception exception) when (IsPlayerGone(exception))
        {
            return null;
        }
    }

    private async void Send(Func<Session, Task> command)
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            await command(_session);
        }
        catch (Exception exception) when (IsPlayerGone(exception))
        {
            Refresh();
        }
    }
}
