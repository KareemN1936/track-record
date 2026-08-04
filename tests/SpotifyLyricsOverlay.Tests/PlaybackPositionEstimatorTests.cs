using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.Tests;

public sealed class PlaybackPositionEstimatorTests
{
    [Fact]
    public void EstimatedPosition_AdvancesWhilePlaying()
    {
        var timeProvider = new ManualTimeProvider();
        var estimator = new PlaybackPositionEstimator(timeProvider);
        estimator.Reset(TimeSpan.FromSeconds(10), PlaybackStatus.Playing);

        timeProvider.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(TimeSpan.FromSeconds(13), estimator.EstimatedPosition);
    }

    [Fact]
    public void EstimatedPosition_FreezesWhilePaused()
    {
        var timeProvider = new ManualTimeProvider();
        var estimator = new PlaybackPositionEstimator(timeProvider);
        estimator.Reset(TimeSpan.FromSeconds(10), PlaybackStatus.Playing);

        timeProvider.Advance(TimeSpan.FromSeconds(3));
        estimator.ReportPlaybackStatus(PlaybackStatus.Paused);
        timeProvider.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(TimeSpan.FromSeconds(13), estimator.EstimatedPosition);
    }

    [Fact]
    public void EstimatedPosition_ResumesFromPausedPosition()
    {
        var timeProvider = new ManualTimeProvider();
        var estimator = new PlaybackPositionEstimator(timeProvider);
        estimator.Reset(TimeSpan.FromSeconds(10), PlaybackStatus.Playing);

        timeProvider.Advance(TimeSpan.FromSeconds(3));
        estimator.ReportPlaybackStatus(PlaybackStatus.Paused);
        timeProvider.Advance(TimeSpan.FromSeconds(5));
        estimator.ReportPlaybackStatus(PlaybackStatus.Playing);
        timeProvider.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(TimeSpan.FromSeconds(15), estimator.EstimatedPosition);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(5)]
    public void ReportPosition_ImmediatelyReflectsSeek(int seekSeconds)
    {
        var timeProvider = new ManualTimeProvider();
        var estimator = new PlaybackPositionEstimator(timeProvider);
        estimator.Reset(TimeSpan.FromSeconds(10), PlaybackStatus.Playing);
        timeProvider.Advance(TimeSpan.FromSeconds(3));

        estimator.ReportPosition(TimeSpan.FromSeconds(seekSeconds));

        Assert.Equal(TimeSpan.FromSeconds(seekSeconds), estimator.EstimatedPosition);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            return _timestamp;
        }

        public void Advance(TimeSpan duration)
        {
            _timestamp += duration.Ticks;
        }
    }
}
