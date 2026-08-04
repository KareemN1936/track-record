using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services.Media;

namespace SpotifyLyricsOverlay.App.Services.Lyrics;

public sealed class LyricsLookupService : ILyricsLookupService
{
    private readonly IMediaSessionService _mediaSessionService;
    private readonly ILyricsProvider _lyricsProvider;
    private readonly LyricsCacheService _lyricsCacheService;
    private CancellationTokenSource? _lookupCancellationTokenSource;
    private int _lookupGeneration;

    public LyricsLookupService(
        IMediaSessionService mediaSessionService,
        ILyricsProvider lyricsProvider,
        LyricsCacheService lyricsCacheService)
    {
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _lyricsProvider = lyricsProvider ?? throw new ArgumentNullException(nameof(lyricsProvider));
        _lyricsCacheService = lyricsCacheService ?? throw new ArgumentNullException(nameof(lyricsCacheService));
        _mediaSessionService.TrackChanged += OnTrackChanged;
    }

    public event EventHandler<LyricsChangedEventArgs>? LyricsChanged;

    public LyricsLookupStatus CurrentStatus { get; private set; } = LyricsLookupStatus.Idle;

    public LyricsResult? CurrentLyrics { get; private set; }

    public string CacheDirectory => _lyricsCacheService.CacheDirectory;

    public void ClearCache()
    {
        _lyricsCacheService.Clear();
    }

    public void Dispose()
    {
        _mediaSessionService.TrackChanged -= OnTrackChanged;
        _lookupCancellationTokenSource?.Cancel();
        _lookupCancellationTokenSource?.Dispose();
    }

    private void OnTrackChanged(object? sender, TrackInfo track)
    {
        _lookupCancellationTokenSource?.Cancel();
        _lookupCancellationTokenSource?.Dispose();
        _lookupCancellationTokenSource = null;
        CurrentLyrics = null;

        if (!track.HasTrackMetadata)
        {
            Publish(LyricsLookupStatus.Unavailable, null);
            return;
        }

        _lookupCancellationTokenSource = new CancellationTokenSource();
        var generation = Interlocked.Increment(ref _lookupGeneration);
        Publish(LyricsLookupStatus.Searching, null);
        _ = LookupLyricsAsync(track, generation, _lookupCancellationTokenSource.Token);
    }

    private async Task LookupLyricsAsync(TrackInfo track, int generation, CancellationToken cancellationToken)
    {
        try
        {
            var cachedResult = _lyricsCacheService.TryGet(track);
            if (cachedResult is not null)
            {
                PublishIfCurrent(generation, cachedResult.HasSynchronizedLyrics
                    ? LyricsLookupStatus.SynchronizedLyricsLoaded
                    : LyricsLookupStatus.PlainLyricsLoaded, cachedResult);
                return;
            }

            var result = await _lyricsProvider.GetLyricsAsync(track, cancellationToken);
            if (generation != _lookupGeneration || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (result is null)
            {
                Publish(LyricsLookupStatus.Unavailable, null);
                return;
            }

            var status = result.HasSynchronizedLyrics
                ? LyricsLookupStatus.SynchronizedLyricsLoaded
                : LyricsLookupStatus.PlainLyricsLoaded;
            _lyricsCacheService.Save(result);
            Publish(status, result);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            Debug.WriteLine($"Lyrics provider timed out. {ex.Message}");
            PublishIfCurrent(generation, LyricsLookupStatus.NetworkUnavailable, null);
        }
        catch (LrcLibRateLimitException)
        {
            PublishIfCurrent(generation, LyricsLookupStatus.RateLimited, null);
        }
        catch (HttpRequestException ex)
        {
            Debug.WriteLine($"Could not reach lyrics provider. {ex.Message}");
            PublishIfCurrent(generation, LyricsLookupStatus.NetworkUnavailable, null);
        }
        catch (OperationCanceledException)
        {
            Debug.WriteLine("Lyrics lookup was canceled.");
        }
        catch (JsonException ex)
        {
            Debug.WriteLine($"Lyrics provider returned invalid JSON. {ex.Message}");
            PublishIfCurrent(generation, LyricsLookupStatus.Error, null);
        }
    }

    private void PublishIfCurrent(int generation, LyricsLookupStatus status, LyricsResult? result)
    {
        if (generation == _lookupGeneration)
        {
            Publish(status, result);
        }
    }

    private void Publish(LyricsLookupStatus status, LyricsResult? result)
    {
        CurrentStatus = status;
        CurrentLyrics = result;
        LyricsChanged?.Invoke(this, new LyricsChangedEventArgs(status, result));
    }
}
