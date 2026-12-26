using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TrackRecord.Media;

namespace TrackRecord.Lyrics;

public enum LookupFailure
{
    Offline,
    Busy,
}

public sealed class LyricsLookupException(LookupFailure failure, Exception? inner = null) : Exception(failure.ToString(), inner)
{
    public LookupFailure Failure { get; } = failure;
}

/// <summary>
/// Reads lyrics from LRCLIB and follows its usage rules: say who is asking, send one request at a time
/// with a gap between them, and stay away for as long as the server says when it is busy.
/// </summary>
public sealed class LrcLibClient(HttpClient http, TimeProvider time)
{
    private static readonly TimeSpan RequestGap = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan DefaultBackOff = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan LongestBackOff = TimeSpan.FromHours(1);

    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private DateTimeOffset _nextRequest = DateTimeOffset.MinValue;
    private DateTimeOffset _busyUntil = DateTimeOffset.MinValue;

    /// <summary>Best match first; empty if LRCLIB does not have the song.</summary>
    public async Task<IReadOnlyList<LyricsRecord>> FindAsync(Track track, bool includeAlternatives, CancellationToken cancellation)
    {
        var title = SongMatcher.CleanTitle(track.Title);
        var artist = SongMatcher.MainArtist(track.Artist);
        if (!includeAlternatives)
        {
            var exact = await GetExactAsync(track, cancellation).ConfigureAwait(false);
            if (exact is not null && !string.IsNullOrWhiteSpace(exact.SyncedLyrics) && SongMatcher.Score(track, exact) > 0)
            {
                return [exact];
            }
        }

        var found = SongMatcher.Rank(
            track,
            await SearchAsync($"track_name={Escape(title)}&artist_name={Escape(artist)}", cancellation).ConfigureAwait(false)
        );
        if (found.Count > 0 && !(includeAlternatives && found.Count < 3))
        {
            return found;
        }

        // Some songs are filed under a translated or joined artist name, which only the loose search finds.
        var loose = SongMatcher.Rank(track, await SearchAsync($"q={Escape($"{title} {artist}")}", cancellation).ConfigureAwait(false));
        return [.. found.Concat(loose).DistinctBy(static record => record.Id)];
    }

    private async Task<LyricsRecord?> GetExactAsync(Track track, CancellationToken cancellation)
    {
        var query =
            $"api/get?track_name={Escape(track.Title)}&artist_name={Escape(track.Artist)}"
            + $"&album_name={Escape(track.Album)}&duration={Math.Round(track.Duration.TotalSeconds)}";
        using var response = await SendAsync(query, cancellation).ConfigureAwait(false);
        return response.IsSuccessStatusCode
            ? await ReadAsync(response, LyricsJson.Default.LyricsRecord, cancellation).ConfigureAwait(false)
            : null;
    }

    private async Task<LyricsRecord[]> SearchAsync(string query, CancellationToken cancellation)
    {
        using var response = await SendAsync($"api/search?{query}", cancellation).ConfigureAwait(false);
        return response.IsSuccessStatusCode
            ? await ReadAsync(response, LyricsJson.Default.LyricsRecordArray, cancellation).ConfigureAwait(false) ?? []
            : [];
    }

    private static async Task<T?> ReadAsync<T>(
        HttpResponseMessage response,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type,
        CancellationToken cancellation
    )
    {
        try
        {
            return await response.Content.ReadFromJsonAsync(type, cancellation).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is JsonException or HttpRequestException or IOException)
        {
            throw new LyricsLookupException(LookupFailure.Offline, exception);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(string query, CancellationToken cancellation)
    {
        await _oneAtATime.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            if (time.GetUtcNow() < _busyUntil)
            {
                throw new LyricsLookupException(LookupFailure.Busy);
            }

            var wait = _nextRequest - time.GetUtcNow();
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, time, cancellation).ConfigureAwait(false);
            }

            var response = await http.GetAsync(query, cancellation).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest || response.IsSuccessStatusCode)
            {
                return response;
            }

            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable or HttpStatusCode.Forbidden)
            {
                _busyUntil = time.GetUtcNow() + ReadRetryAfter(response);
                response.Dispose();
                throw new LyricsLookupException(LookupFailure.Busy);
            }

            // Any other refusal is not "this song has no lyrics", so it must not be remembered as one.
            response.Dispose();
            throw new LyricsLookupException(LookupFailure.Offline);
        }
        catch (HttpRequestException exception)
        {
            throw new LyricsLookupException(LookupFailure.Offline, exception);
        }
        catch (OperationCanceledException exception) when (!cancellation.IsCancellationRequested)
        {
            throw new LyricsLookupException(LookupFailure.Offline, exception);
        }
        finally
        {
            _nextRequest = time.GetUtcNow() + RequestGap;
            _oneAtATime.Release();
        }
    }

    private TimeSpan ReadRetryAfter(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        var asked = header?.Delta ?? (header?.Date is { } date ? date - time.GetUtcNow() : DefaultBackOff);
        var wait =
            asked < TimeSpan.FromSeconds(1) ? DefaultBackOff
            : asked > LongestBackOff ? LongestBackOff
            : asked;

        // Spread out returning clients so they do not all come back in the same second.
        return wait + TimeSpan.FromMilliseconds(Random.Shared.Next(250, 2500));
    }

    private static string Escape(string value) => Uri.EscapeDataString(value);
}
