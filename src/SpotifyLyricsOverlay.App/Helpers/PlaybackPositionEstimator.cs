using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Helpers;

public sealed class PlaybackPositionEstimator
{
    private readonly TimeProvider _timeProvider;
    private long _lastTimestamp;
    private TimeSpan _lastReportedPosition;
    private PlaybackStatus _playbackStatus = PlaybackStatus.Unknown;

    public PlaybackPositionEstimator(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _lastTimestamp = _timeProvider.GetTimestamp();
    }

    public TimeSpan EstimatedPosition
    {
        get
        {
            if (_playbackStatus != PlaybackStatus.Playing)
            {
                return _lastReportedPosition;
            }

            return _lastReportedPosition + _timeProvider.GetElapsedTime(_lastTimestamp);
        }
    }

    public PlaybackStatus PlaybackStatus => _playbackStatus;

    public void ReportPosition(TimeSpan position)
    {
        _lastReportedPosition = position;
        _lastTimestamp = _timeProvider.GetTimestamp();
    }

    public void ReportPlaybackStatus(PlaybackStatus playbackStatus)
    {
        _lastReportedPosition = EstimatedPosition;
        _playbackStatus = playbackStatus;
        _lastTimestamp = _timeProvider.GetTimestamp();
    }

    public void Reset(TimeSpan position, PlaybackStatus playbackStatus)
    {
        _lastReportedPosition = position;
        _playbackStatus = playbackStatus;
        _lastTimestamp = _timeProvider.GetTimestamp();
    }
}
