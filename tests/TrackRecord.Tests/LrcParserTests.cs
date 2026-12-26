using TrackRecord.Lyrics;

namespace TrackRecord.Tests;

public sealed class LrcParserTests
{
    [Fact]
    public void SortsLinesAndKeepsFileOrderForEqualStamps()
    {
        var lines = LrcParser.Parse("[00:17.80]c\n[00:05.00]a\r\n[00:05.00]b\n");

        Assert.Equal(["a", "b", "c"], lines.Select(static line => line.Text));
    }

    [Theory]
    [InlineData("[00:01]x", 1000)]
    [InlineData("[00:01.4]x", 1400)]
    [InlineData("[00:01.40]x", 1400)]
    [InlineData("[00:01.400]x", 1400)]
    [InlineData("[00:01:40]x", 1400)]
    [InlineData("[102:01.00]x", 6_121_000)]
    [InlineData("  \uFEFF[00:01.00] x", 1000)]
    public void ReadsStampFormats(string text, int milliseconds)
    {
        var line = Assert.Single(LrcParser.Parse(text));

        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), line.Start);
        Assert.Equal("x", line.Text);
    }

    [Fact]
    public void RepeatsLineForEachStamp() =>
        Assert.Equal([1, 9], LrcParser.Parse("[00:01.00] [00:09.00]chorus").Select(static line => line.Start.TotalSeconds));

    [Theory]
    [InlineData("+500", 1500)]
    [InlineData("500", 1500)]
    [InlineData("-500", 2500)]
    [InlineData("9000", 0)]
    public void PositiveOffsetShowsLyricsSooner(string offset, int expected) =>
        Assert.Equal(expected, LrcParser.Parse($"[offset:{offset}]\n[00:02.00]x")[0].Start.TotalMilliseconds);

    [Fact]
    public void RemovesWordStampsAndTidiesSpaces() =>
        Assert.Equal("one two", LrcParser.Parse("[00:01.00]<00:01.00>one  <00:01.50> two ")[0].Text);

    [Fact]
    public void KeepsOnePausePerGapAndNoneAtTheStart()
    {
        var lines = LrcParser.Parse("[00:00.00]\n[00:01.00]a\n[00:02.00]\n[00:03.00]♪\n[00:04.00]b\n[00:05.00]");

        Assert.Equal(["a", "", "b", ""], lines.Select(static line => line.Text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("[ar:Someone]\n[00:99.00]bad\n[xx:yy]bad\nwords only")]
    [InlineData("[00:01.00]\n[00:02.00]")]
    [InlineData("[٠١:٢٣]مرحبا")]
    public void ReturnsNothingWhenThereIsNothingToShow(string? text) => Assert.Empty(LrcParser.Parse(text));

    [Fact]
    public void KeepsBracketsInsideWords() => Assert.Equal("wait [what] (yeah)", LrcParser.Parse("[00:01.00]wait [what] (yeah)")[0].Text);

    [Fact]
    public void KeepsOtherScripts() =>
        Assert.Equal(
            ["مرحبا بالعالم", "こんにちは", "👋🏽 hi"],
            LrcParser.Parse("[00:01.00]مرحبا بالعالم\n[00:02.00]こんにちは\n[00:03.00]👋🏽 hi").Select(static line => line.Text)
        );
}
