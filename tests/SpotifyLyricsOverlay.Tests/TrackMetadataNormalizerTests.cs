using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.Tests;

public sealed class TrackMetadataNormalizerTests
{
    [Theory]
    [InlineData("Song Title (Remastered 2011)", "Song Title")]
    [InlineData("Song Title [Live at Wembley]", "Song Title")]
    [InlineData("Song Title - Radio Edit", "Song Title")]
    [InlineData("Song Title feat. Guest Artist", "Song Title")]
    public void NormalizeTitleForSearch_RemovesCommonVersionNoise(string input, string expected)
    {
        var normalized = TrackMetadataNormalizer.NormalizeTitleForSearch(input);

        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("Main Artist feat. Guest", "Main Artist")]
    [InlineData("Main Artist ft Guest", "Main Artist")]
    [InlineData("Main Artist featuring Guest", "Main Artist")]
    public void NormalizeArtistForSearch_RemovesFeaturedArtistSuffix(string input, string expected)
    {
        var normalized = TrackMetadataNormalizer.NormalizeArtistForSearch(input);

        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(120, 122, true)]
    [InlineData(120, 130, false)]
    [InlineData(0, 130, true)]
    [InlineData(120, 0, true)]
    public void IsDurationCompatible_UsesToleranceWhenBothDurationsExist(int trackSeconds, double resultSeconds, bool expected)
    {
        var track = new TrackInfo
        {
            Title = "Song",
            Artist = "Artist",
            Duration = TimeSpan.FromSeconds(trackSeconds)
        };

        var compatible = TrackMetadataNormalizer.IsDurationCompatible(track, resultSeconds);

        Assert.Equal(expected, compatible);
    }
}
