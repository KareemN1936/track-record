using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Services.Lyrics;

public sealed class LrcLibLyricsProvider : ILyricsProvider
{
    private const string ProviderName = "LRCLIB";
    private readonly HttpClient _httpClient;

    public LrcLibLyricsProvider(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public async Task<LyricsResult?> GetLyricsAsync(TrackInfo track, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(track);

        if (!track.HasTrackMetadata)
        {
            return null;
        }

        var attempts = CreateLookupAttempts(track).DistinctBy(static attempt => attempt.ToString()).ToArray();
        foreach (var attempt in attempts)
        {
            var exactResult = await TryGetExactAsync(track, attempt, cancellationToken);
            if (exactResult is not null)
            {
                return exactResult;
            }
        }

        return await SearchBestMatchAsync(track, cancellationToken);
    }

    private static IEnumerable<LrcLibLookupAttempt> CreateLookupAttempts(TrackInfo track)
    {
        yield return new LrcLibLookupAttempt(track.Title, track.Artist, track.Album, track.Duration);

        var normalizedTitle = TrackMetadataNormalizer.NormalizeTitleForSearch(track.Title);
        var normalizedArtist = TrackMetadataNormalizer.NormalizeArtistForSearch(track.Artist);
        if (!string.IsNullOrWhiteSpace(normalizedTitle) && !string.IsNullOrWhiteSpace(normalizedArtist))
        {
            yield return new LrcLibLookupAttempt(normalizedTitle, normalizedArtist, track.Album, track.Duration);
            yield return new LrcLibLookupAttempt(normalizedTitle, normalizedArtist, string.Empty, track.Duration);
        }
    }

    private async Task<LyricsResult?> TryGetExactAsync(
        TrackInfo track,
        LrcLibLookupAttempt attempt,
        CancellationToken cancellationToken)
    {
        var query = new Dictionary<string, string?>
        {
            ["track_name"] = attempt.TrackName,
            ["artist_name"] = attempt.ArtistName
        };

        if (!string.IsNullOrWhiteSpace(attempt.AlbumName))
        {
            query["album_name"] = attempt.AlbumName;
        }

        if (attempt.Duration > TimeSpan.Zero)
        {
            query["duration"] = Math.Round(attempt.Duration.TotalSeconds).ToString();
        }

        var uri = BuildUri("api/get", query);
        using var response = await SendAsync(uri, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new LrcLibRateLimitException();
        }

        if (!response.IsSuccessStatusCode)
        {
            Debug.WriteLine($"LRCLIB exact lookup failed with status {(int)response.StatusCode}.");
            return null;
        }

        var item = await response.Content.ReadFromJsonAsync<LrcLibLyricsItem>(cancellationToken);
        return ToLyricsResult(track, item);
    }

    private async Task<LyricsResult?> SearchBestMatchAsync(TrackInfo track, CancellationToken cancellationToken)
    {
        var query = new Dictionary<string, string?>
        {
            ["track_name"] = TrackMetadataNormalizer.NormalizeTitleForSearch(track.Title),
            ["artist_name"] = TrackMetadataNormalizer.NormalizeArtistForSearch(track.Artist)
        };

        var uri = BuildUri("api/search", query);
        using var response = await SendAsync(uri, cancellationToken);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new LrcLibRateLimitException();
        }

        if (!response.IsSuccessStatusCode)
        {
            Debug.WriteLine($"LRCLIB search failed with status {(int)response.StatusCode}.");
            return null;
        }

        var results = await response.Content.ReadFromJsonAsync<IReadOnlyList<LrcLibLyricsItem>>(cancellationToken);
        var bestMatch = results?
            .Where(item => TrackMetadataNormalizer.IsDurationCompatible(track, item.Duration))
            .OrderByDescending(static item => !string.IsNullOrWhiteSpace(item.SyncedLyrics))
            .ThenByDescending(static item => !string.IsNullOrWhiteSpace(item.PlainLyrics))
            .ThenBy(item => Math.Abs(track.Duration.TotalSeconds - item.Duration))
            .FirstOrDefault();

        return ToLyricsResult(track, bestMatch);
    }

    private async Task<HttpResponseMessage> SendAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    }

    private Uri BuildUri(string path, IReadOnlyDictionary<string, string?> query)
    {
        var builder = new UriBuilder(new Uri(_httpClient.BaseAddress ?? new Uri("https://lrclib.net/"), path));
        var queryParts = query
            .Where(static pair => !string.IsNullOrWhiteSpace(pair.Value))
            .Select(static pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value!)}");
        builder.Query = string.Join("&", queryParts);
        return builder.Uri;
    }

    private static LyricsResult? ToLyricsResult(TrackInfo track, LrcLibLyricsItem? item)
    {
        if (item is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(item.SyncedLyrics) && string.IsNullOrWhiteSpace(item.PlainLyrics) && !item.Instrumental)
        {
            return null;
        }

        return new LyricsResult
        {
            ProviderName = ProviderName,
            Track = track,
            SyncedLyrics = item.SyncedLyrics,
            PlainLyrics = item.PlainLyrics,
            IsInstrumental = item.Instrumental
        };
    }

    private sealed record LrcLibLookupAttempt(string TrackName, string ArtistName, string AlbumName, TimeSpan Duration);

    private sealed class LrcLibLyricsItem
    {
        [JsonPropertyName("trackName")]
        public string TrackName { get; init; } = string.Empty;

        [JsonPropertyName("artistName")]
        public string ArtistName { get; init; } = string.Empty;

        [JsonPropertyName("albumName")]
        public string AlbumName { get; init; } = string.Empty;

        [JsonPropertyName("duration")]
        public double Duration { get; init; }

        [JsonPropertyName("instrumental")]
        public bool Instrumental { get; init; }

        [JsonPropertyName("plainLyrics")]
        public string? PlainLyrics { get; init; }

        [JsonPropertyName("syncedLyrics")]
        public string? SyncedLyrics { get; init; }
    }
}

public sealed class LrcLibRateLimitException : Exception
{
    public LrcLibRateLimitException()
        : base("LRCLIB rate limit was reached.")
    {
    }
}
