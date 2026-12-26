using TrackRecord.Lyrics;
using TrackRecord.Media;

namespace TrackRecord.Tests;

public sealed class LyricTimelineTests
{
    private static readonly LyricTimeline Song = new(
        LrcParser.Parse("[00:20.00]a\n[00:24.00]b\n[00:28.00]\n[00:30.00]c\n[00:34.00]\n[01:00.00]d\n[01:04.00]")
    );

    [Theory]
    [InlineData(5, -1, true)] // long introduction
    [InlineData(18.5, -1, false)] // lyrics return just before the first line
    [InlineData(20, 0, false)]
    [InlineData(27.9, 1, false)]
    [InlineData(28.5, 2, false)] // a two second breath
    [InlineData(34.5, 4, false)]
    [InlineData(36, 4, true)] // long solo
    [InlineData(59, 4, false)]
    [InlineData(64.5, 6, false)]
    [InlineData(70, 6, true)] // after the last word
    public void ChoosesLineAndCover(double seconds, int line, bool cover)
    {
        var moment = Song.At(TimeSpan.FromSeconds(seconds));

        Assert.Equal((line, cover), (moment.Line, moment.ShowCover));
    }

    [Fact]
    public void AnUnfinishedFileEndsWithTheCover()
    {
        LyricLine[] lines = [new(TimeSpan.FromSeconds(10), "a"), new(TimeSpan.FromSeconds(20), "b")];

        var ended = LyricTimeline.WithEnding(lines, TimeSpan.FromSeconds(60));

        Assert.True(new LyricTimeline(ended).At(TimeSpan.FromSeconds(40)).ShowCover);
        Assert.False(new LyricTimeline(ended).At(TimeSpan.FromSeconds(28)).ShowCover);
        Assert.Same(ended, LyricTimeline.WithEnding(ended, TimeSpan.FromSeconds(60)));
        Assert.Same(lines, LyricTimeline.WithEnding(lines, TimeSpan.FromSeconds(30)));
        Assert.Empty(LyricTimeline.WithEnding([], TimeSpan.FromSeconds(60)));
    }

    [Fact]
    public void SleepingUntilEachChangeNeverMissesOne()
    {
        // Jumping from change to change must give the same story as looking every 10 ms.
        var changes = new List<(int, bool)>();
        var position = TimeSpan.Zero;
        for (var i = 0; i < 100; i++)
        {
            var moment = Song.At(position);
            changes.Add((moment.Line, moment.ShowCover));
            if (moment.NextChange is not { } next)
            {
                break;
            }

            Assert.True(next > position, "The next change must be in the future.");
            position = next;
        }

        var seen = new List<(int, bool)>();
        for (var time = 0.0; time < 80; time += 0.01)
        {
            var moment = Song.At(TimeSpan.FromSeconds(time));
            if (seen.Count == 0 || seen[^1] != (moment.Line, moment.ShowCover))
            {
                seen.Add((moment.Line, moment.ShowCover));
            }
        }

        Assert.Equal(seen, changes);
    }

    [Fact]
    public void EmptySongShowsCover() => Assert.Equal(new LyricMoment(-1, true, null), new LyricTimeline([]).At(TimeSpan.Zero));

    [Fact]
    public void EstimatedTimesRiseAndStayInsideTheSong()
    {
        var lines = Enumerable.Range(0, 50).Select(static i => new LyricLine(TimeSpan.Zero, new string('a', i % 7))).ToArray();
        var spread = EstimatedTimes.Spread(lines, TimeSpan.FromMinutes(3));

        Assert.Equal(spread.OrderBy(static line => line.Start), spread);
        Assert.True(spread[^1].Start < TimeSpan.FromMinutes(3));
    }
}

public sealed class PlaybackClockTests
{
    private readonly ManualTime _time = new();
    private readonly PlaybackClock _clock;

    public PlaybackClockTests() => _clock = new PlaybackClock(_time);

    private static TimeSpan Seconds(double value) => TimeSpan.FromSeconds(value);

    [Fact]
    public void RunsWhilePlayingAndAddsTheAgeOfTheReport()
    {
        _clock.Report(Seconds(10), Seconds(4), true, Seconds(200));
        _time.Advance(Seconds(2));

        Assert.Equal(Seconds(16), _clock.Position);
    }

    [Fact]
    public void StandsStillWhilePaused()
    {
        _clock.Report(Seconds(10), Seconds(4), false, Seconds(200));
        _time.Advance(Seconds(60));

        Assert.Equal(Seconds(10), _clock.Position);
    }

    [Fact]
    public void IgnoresJitterButFollowsSeeks()
    {
        _clock.Report(Seconds(10), TimeSpan.Zero, true, Seconds(200));
        _time.Advance(Seconds(1));

        Assert.False(_clock.Report(Seconds(11.1), TimeSpan.Zero, true, Seconds(200)));
        Assert.Equal(Seconds(11), _clock.Position);
        Assert.True(_clock.Report(Seconds(50), TimeSpan.Zero, true, Seconds(200)));
        Assert.Equal(Seconds(50), _clock.Position);
    }

    [Fact]
    public void StopsAtTheEndOfTheSong()
    {
        _clock.Report(Seconds(199), TimeSpan.Zero, true, Seconds(200));
        _time.Advance(Seconds(30));

        Assert.Equal(Seconds(200), _clock.Position);
    }

    [Fact]
    public void PausingAndResumingWithoutAReportKeepsThePosition()
    {
        _clock.Report(Seconds(10), TimeSpan.Zero, true, Seconds(200));
        _time.Advance(Seconds(5));
        _clock.SetPlaying(false);
        _time.Advance(Seconds(600));
        Assert.Equal(Seconds(15), _clock.Position);

        _clock.SetPlaying(true);
        _time.Advance(Seconds(3));
        Assert.Equal(Seconds(18), _clock.Position);
    }

    [Fact]
    public void ResumesFromWhereItPaused()
    {
        _clock.Report(Seconds(10), TimeSpan.Zero, true, Seconds(200));
        _time.Advance(Seconds(5));
        _clock.Report(Seconds(15), TimeSpan.Zero, false, Seconds(200));
        _time.Advance(Seconds(100));
        _clock.Report(Seconds(15), Seconds(0), true, Seconds(200));
        _time.Advance(Seconds(1));

        Assert.Equal(Seconds(16), _clock.Position);
    }
}

public sealed class TimingStopsTests
{
    [Fact]
    public void EveryStopIsItsOwnPlaceAndTheMiddleIsInTime()
    {
        for (var stop = 0; stop < TimingStops.Count; stop++)
        {
            Assert.Equal(stop, TimingStops.PositionOf(TimingStops.At(stop)));
        }

        Assert.Equal(0, TimingStops.At(TimingStops.InTime));
    }

    [Theory]
    [InlineData(400, 11.5f)]
    [InlineData(-400, 4.5f)]
    [InlineData(9000, 16)]
    [InlineData(-9000, 0)]
    public void ATimingSetWithTheKeysStandsBetweenTheStopsOrAtTheEnd(int milliseconds, float expected) =>
        Assert.Equal(expected, TimingStops.PositionOf(milliseconds), 3);
}
