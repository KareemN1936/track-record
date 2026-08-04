using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.Tests;

public sealed class SynchronizedLyricSelectorTests
{
    [Fact]
    public void SelectLines_BeforeFirstTimestamp_ReturnsNextLineOnly()
    {
        var result = SynchronizedLyricSelector.SelectLines(CreateLines(), TimeSpan.FromSeconds(1));

        Assert.Equal(string.Empty, result.PreviousLine);
        Assert.Equal(string.Empty, result.CurrentLine);
        Assert.Equal("First", result.NextLine);
    }

    [Fact]
    public void SelectLines_AtMiddleTimestamp_ReturnsPreviousCurrentAndNext()
    {
        var result = SynchronizedLyricSelector.SelectLines(CreateLines(), TimeSpan.FromSeconds(12));

        Assert.Equal("First", result.PreviousLine);
        Assert.Equal("Second", result.CurrentLine);
        Assert.Equal("Third", result.NextLine);
    }

    [Fact]
    public void SelectLines_AfterFinalTimestamp_ReturnsFinalLine()
    {
        var result = SynchronizedLyricSelector.SelectLines(CreateLines(), TimeSpan.FromSeconds(99));

        Assert.Equal("Second", result.PreviousLine);
        Assert.Equal("Third", result.CurrentLine);
        Assert.Equal(string.Empty, result.NextLine);
    }

    [Fact]
    public void SelectLines_UsesLastDuplicateTimestampAsCurrent()
    {
        var lines = new[]
        {
            new LyricLine(TimeSpan.FromSeconds(10), "First duplicate"),
            new LyricLine(TimeSpan.FromSeconds(10), "Second duplicate"),
            new LyricLine(TimeSpan.FromSeconds(15), "Next")
        };

        var result = SynchronizedLyricSelector.SelectLines(lines, TimeSpan.FromSeconds(10));

        Assert.Equal("First duplicate", result.PreviousLine);
        Assert.Equal("Second duplicate", result.CurrentLine);
        Assert.Equal("Next", result.NextLine);
    }

    [Theory]
    [InlineData(-500, "First")]
    [InlineData(1000, "Second")]
    public void SelectLines_ReflectsAdjustedOffsetPosition(int offsetMilliseconds, string expectedCurrentLine)
    {
        var basePosition = TimeSpan.FromSeconds(10);
        var adjustedPosition = basePosition + TimeSpan.FromMilliseconds(offsetMilliseconds);

        var result = SynchronizedLyricSelector.SelectLines(CreateLines(), adjustedPosition);

        Assert.Equal(expectedCurrentLine, result.CurrentLine);
    }

    private static IReadOnlyList<LyricLine> CreateLines()
    {
        return
        [
            new LyricLine(TimeSpan.FromSeconds(5), "First"),
            new LyricLine(TimeSpan.FromSeconds(10), "Second"),
            new LyricLine(TimeSpan.FromSeconds(15), "Third")
        ];
    }
}
