using SpotifyLyricsOverlay.App.Helpers;

namespace SpotifyLyricsOverlay.Tests;

public sealed class LrcParserTests
{
    [Fact]
    public void Parse_ReturnsOrderedTimestampedLines()
    {
        var lines = LrcParser.Parse("""
            [00:17.80]Second line
            [00:12.40]First line
            [01:04.250]Third line
            """);

        Assert.Equal(3, lines.Count);
        Assert.Equal(TimeSpan.FromSeconds(12.4), lines[0].Timestamp);
        Assert.Equal("First line", lines[0].Text);
        Assert.Equal(TimeSpan.FromSeconds(5.4), lines[0].Duration);
        Assert.Equal(TimeSpan.FromSeconds(64.25), lines[2].Timestamp);
        Assert.Null(lines[2].Duration);
    }

    [Fact]
    public void Parse_SupportsMultipleTimestampsOnOneLine()
    {
        var lines = LrcParser.Parse("[00:01.00][00:02.500]Repeated line");

        Assert.Equal(2, lines.Count);
        Assert.Equal(TimeSpan.FromSeconds(1), lines[0].Timestamp);
        Assert.Equal(TimeSpan.FromSeconds(2.5), lines[1].Timestamp);
        Assert.All(lines, line => Assert.Equal("Repeated line", line.Text));
    }

    [Fact]
    public void Parse_PreservesBlankTimestampedLines()
    {
        var lines = LrcParser.Parse("[00:03.00]");

        var line = Assert.Single(lines);
        Assert.Equal(TimeSpan.FromSeconds(3), line.Timestamp);
        Assert.Equal(string.Empty, line.Text);
    }

    [Fact]
    public void Parse_AppliesOffsetMetadata()
    {
        var lines = LrcParser.Parse("""
            [offset:+250]
            [00:01.00]Shifted
            """);

        var line = Assert.Single(lines);
        Assert.Equal(TimeSpan.FromMilliseconds(1250), line.Timestamp);
    }

    [Fact]
    public void Parse_ClampsNegativeOffsetAtZero()
    {
        var lines = LrcParser.Parse("""
            [offset:-2000]
            [00:01.00]Clamped
            """);

        var line = Assert.Single(lines);
        Assert.Equal(TimeSpan.Zero, line.Timestamp);
    }

    [Fact]
    public void Parse_IgnoresMetadataAndMalformedLines()
    {
        var lines = LrcParser.Parse("""
            [ar:Artist]
            [bad line
            [00:04.00]Valid
            [00:99.00]Invalid seconds
            """);

        var line = Assert.Single(lines);
        Assert.Equal("Valid", line.Text);
        Assert.Equal(TimeSpan.FromSeconds(4), line.Timestamp);
    }

    [Fact]
    public void Parse_SupportsDuplicateTimestamps()
    {
        var lines = LrcParser.Parse("""
            [00:05.00]First duplicate
            [00:05.00]Second duplicate
            [00:07.00]Next
            """);

        Assert.Equal(3, lines.Count);
        Assert.Equal(TimeSpan.FromSeconds(5), lines[0].Timestamp);
        Assert.Equal(TimeSpan.FromSeconds(5), lines[1].Timestamp);
        Assert.Equal(TimeSpan.FromSeconds(2), lines[0].Duration);
        Assert.Equal(TimeSpan.FromSeconds(2), lines[1].Duration);
    }

    [Fact]
    public void Parse_SupportsUnicodeAndRightToLeftText()
    {
        var lines = LrcParser.Parse("""
            [00:01.00]مرحبا بالعالم
            [00:02.00]こんにちは世界
            """);

        Assert.Equal("مرحبا بالعالم", lines[0].Text);
        Assert.Equal("こんにちは世界", lines[1].Text);
    }

    [Theory]
    [InlineData("[00:01.4]One digit", 1400)]
    [InlineData("[00:01.40]Two digits", 1400)]
    [InlineData("[00:01.400]Three digits", 1400)]
    public void Parse_SupportsFractionalTimestampPrecision(string input, int expectedMilliseconds)
    {
        var line = Assert.Single(LrcParser.Parse(input));

        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), line.Timestamp);
    }
}
