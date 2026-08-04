using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Services.Lyrics;

public sealed class LyricsCacheService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly Dictionary<string, LyricsResult> _memoryCache = [];
    private readonly TimeSpan _cacheLifetime = TimeSpan.FromDays(30);

    public LyricsCacheService()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SpotifyLyricsOverlay",
            "cache"))
    {
    }

    public LyricsCacheService(string cacheDirectory)
    {
        CacheDirectory = cacheDirectory ?? throw new ArgumentNullException(nameof(cacheDirectory));
    }

    public string CacheDirectory { get; }

    public LyricsResult? TryGet(TrackInfo track)
    {
        var cacheKey = CreateCacheKey(track);
        if (_memoryCache.TryGetValue(cacheKey, out var memoryResult))
        {
            return memoryResult;
        }

        var cachePath = GetCachePath(cacheKey);
        if (!File.Exists(cachePath))
        {
            return null;
        }

        try
        {
            var entry = JsonSerializer.Deserialize<LyricsCacheEntry>(File.ReadAllText(cachePath), SerializerOptions);
            if (entry is null || !IsValidEntry(entry))
            {
                return null;
            }

            if (DateTimeOffset.UtcNow - entry.RetrievedAt > _cacheLifetime)
            {
                return null;
            }

            var result = new LyricsResult
            {
                ProviderName = entry.ProviderName,
                Track = track,
                SyncedLyrics = entry.SyncedLyrics,
                PlainLyrics = entry.PlainLyrics,
                IsInstrumental = entry.IsInstrumental
            };
            _memoryCache[cacheKey] = result;
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Debug.WriteLine($"Could not read lyrics cache entry. {ex.Message}");
            return null;
        }
    }

    public void Save(LyricsResult lyricsResult)
    {
        ArgumentNullException.ThrowIfNull(lyricsResult);

        if (!lyricsResult.HasSynchronizedLyrics && !lyricsResult.HasPlainLyrics && !lyricsResult.IsInstrumental)
        {
            return;
        }

        var cacheKey = CreateCacheKey(lyricsResult.Track);
        _memoryCache[cacheKey] = lyricsResult;

        var cachePath = GetCachePath(cacheKey);
        var temporaryPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";

        try
        {
            Directory.CreateDirectory(CacheDirectory);
            var entry = new LyricsCacheEntry
            {
                ProviderName = lyricsResult.ProviderName,
                Title = lyricsResult.Track.Title,
                Artist = lyricsResult.Track.Artist,
                Album = lyricsResult.Track.Album,
                DurationSeconds = lyricsResult.Track.Duration.TotalSeconds,
                RetrievedAt = DateTimeOffset.UtcNow,
                SyncedLyrics = lyricsResult.SyncedLyrics,
                PlainLyrics = lyricsResult.PlainLyrics,
                IsInstrumental = lyricsResult.IsInstrumental
            };

            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(entry, SerializerOptions));
            File.Move(temporaryPath, cachePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not save lyrics cache entry. {ex.Message}");
            TryDeleteTemporaryFile(temporaryPath);
        }
    }

    public void Clear()
    {
        _memoryCache.Clear();
        try
        {
            if (Directory.Exists(CacheDirectory))
            {
                Directory.Delete(CacheDirectory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not clear lyrics cache. {ex.Message}");
        }
    }

    public static string CreateCacheKey(TrackInfo track)
    {
        ArgumentNullException.ThrowIfNull(track);

        var normalizedIdentity = string.Join(
            "|",
            track.Title.Trim().ToLowerInvariant(),
            track.Artist.Trim().ToLowerInvariant(),
            track.Album.Trim().ToLowerInvariant(),
            Math.Round(track.Duration.TotalSeconds));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalizedIdentity));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private string GetCachePath(string cacheKey)
    {
        return Path.Combine(CacheDirectory, $"{cacheKey}.json");
    }

    private static bool IsValidEntry(LyricsCacheEntry? entry)
    {
        return entry is not null
            && !string.IsNullOrWhiteSpace(entry.ProviderName)
            && (entry.IsInstrumental || !string.IsNullOrWhiteSpace(entry.SyncedLyrics) || !string.IsNullOrWhiteSpace(entry.PlainLyrics));
    }

    private static void TryDeleteTemporaryFile(string temporaryPath)
    {
        try
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
        catch (IOException ex)
        {
            Debug.WriteLine($"Could not delete temporary lyrics cache file. {ex.Message}");
        }
    }
}
