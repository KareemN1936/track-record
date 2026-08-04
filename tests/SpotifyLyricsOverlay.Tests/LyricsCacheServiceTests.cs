using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services.Lyrics;

namespace SpotifyLyricsOverlay.Tests;

public sealed class LyricsCacheServiceTests : IDisposable
{
    private readonly string _cacheDirectory = Path.Combine(Path.GetTempPath(), $"SpotifyLyricsOverlay.Tests.{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_cacheDirectory))
        {
            Directory.Delete(_cacheDirectory, recursive: true);
        }
    }

    [Fact]
    public void CreateCacheKey_ReturnsSafeStableHash()
    {
        var track = CreateTrack();

        var first = LyricsCacheService.CreateCacheKey(track);
        var second = LyricsCacheService.CreateCacheKey(track);

        Assert.Equal(first, second);
        Assert.Matches("^[a-f0-9]{64}$", first);
    }

    [Fact]
    public void SaveAndTryGet_RoundTripsLyrics()
    {
        var service = new LyricsCacheService(_cacheDirectory);
        var track = CreateTrack();
        var result = new LyricsResult
        {
            ProviderName = "Test",
            Track = track,
            SyncedLyrics = "[00:01.00]Hello"
        };

        service.Save(result);
        var cachedResult = service.TryGet(track);

        Assert.NotNull(cachedResult);
        Assert.Equal("Test", cachedResult.ProviderName);
        Assert.Equal("[00:01.00]Hello", cachedResult.SyncedLyrics);
    }

    [Fact]
    public void TryGet_IgnoresCorruptedCacheEntry()
    {
        var service = new LyricsCacheService(_cacheDirectory);
        var track = CreateTrack();
        Directory.CreateDirectory(_cacheDirectory);
        var cachePath = Path.Combine(_cacheDirectory, $"{LyricsCacheService.CreateCacheKey(track)}.json");
        File.WriteAllText(cachePath, "{ malformed json");

        var cachedResult = service.TryGet(track);

        Assert.Null(cachedResult);
    }

    [Fact]
    public void Clear_RemovesPersistedAndMemoryCacheEntries()
    {
        var service = new LyricsCacheService(_cacheDirectory);
        var track = CreateTrack();
        var result = new LyricsResult
        {
            ProviderName = "Test",
            Track = track,
            PlainLyrics = "Plain cached lyrics"
        };

        service.Save(result);
        Assert.NotNull(service.TryGet(track));

        service.Clear();

        Assert.Null(service.TryGet(track));
        Assert.False(Directory.Exists(_cacheDirectory));
    }

    private static TrackInfo CreateTrack()
    {
        return new TrackInfo
        {
            Title = "Song / unsafe",
            Artist = "Artist",
            Album = "Album",
            Duration = TimeSpan.FromSeconds(123)
        };
    }
}
