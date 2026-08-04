using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services.Lyrics;
using SpotifyLyricsOverlay.App.Services.Media;

namespace SpotifyLyricsOverlay.Tests;

public sealed class LyricsLookupServiceTests : IDisposable
{
    private readonly string _cacheDirectory = Path.Combine(Path.GetTempPath(), $"SpotifyLyricsOverlay.Lookup.Tests.{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_cacheDirectory))
        {
            Directory.Delete(_cacheDirectory, recursive: true);
        }
    }

    [Fact]
    public async Task TrackChanged_UsesCachedLyricsBeforeProvider()
    {
        var mediaSession = new FakeMediaSessionService();
        var provider = new CountingLyricsProvider();
        var cache = new LyricsCacheService(_cacheDirectory);
        var track = CreateTrack("Cached song");
        cache.Save(new LyricsResult
        {
            ProviderName = "Cached provider",
            Track = track,
            SyncedLyrics = "[00:01.00]Cached line"
        });

        using var service = new LyricsLookupService(mediaSession, provider, cache);
        var lyricsChanged = WaitForStatusAsync(service, LyricsLookupStatus.UsingCachedLyrics);

        mediaSession.PublishTrack(track);
        var eventArgs = await lyricsChanged.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(LyricsLookupStatus.UsingCachedLyrics, eventArgs.Status);
        Assert.Equal("Cached provider", eventArgs.LyricsResult?.ProviderName);
        Assert.Equal(0, provider.RequestCount);
    }

    [Fact]
    public async Task TrackChanged_IgnoresProviderResultFromStaleTrack()
    {
        var mediaSession = new FakeMediaSessionService();
        var provider = new DelayedLyricsProvider();
        using var service = new LyricsLookupService(mediaSession, provider, new LyricsCacheService(_cacheDirectory));
        var newTrackLoaded = WaitForTrackLyricsAsync(service, "New song");

        mediaSession.PublishTrack(CreateTrack("Old song"));
        mediaSession.PublishTrack(CreateTrack("New song"));
        var loadedArgs = await newTrackLoaded.WaitAsync(TimeSpan.FromSeconds(3));

        provider.ReleaseOldTrack();
        await Task.Delay(250);

        Assert.Equal("New song", loadedArgs.LyricsResult?.Track.Title);
        Assert.Equal("New song", service.CurrentLyrics?.Track.Title);
        Assert.Equal(LyricsLookupStatus.SynchronizedLyricsLoaded, service.CurrentStatus);
    }

    private static Task<LyricsChangedEventArgs> WaitForStatusAsync(
        LyricsLookupService service,
        LyricsLookupStatus expectedStatus)
    {
        var completionSource = new TaskCompletionSource<LyricsChangedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.LyricsChanged += OnLyricsChanged;
        return completionSource.Task;

        void OnLyricsChanged(object? sender, LyricsChangedEventArgs e)
        {
            if (e.Status != expectedStatus)
            {
                return;
            }

            service.LyricsChanged -= OnLyricsChanged;
            completionSource.TrySetResult(e);
        }
    }

    private static Task<LyricsChangedEventArgs> WaitForTrackLyricsAsync(
        LyricsLookupService service,
        string expectedTitle)
    {
        var completionSource = new TaskCompletionSource<LyricsChangedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.LyricsChanged += OnLyricsChanged;
        return completionSource.Task;

        void OnLyricsChanged(object? sender, LyricsChangedEventArgs e)
        {
            if (e.LyricsResult?.Track.Title != expectedTitle)
            {
                return;
            }

            service.LyricsChanged -= OnLyricsChanged;
            completionSource.TrySetResult(e);
        }
    }

    private static TrackInfo CreateTrack(string title)
    {
        return new TrackInfo
        {
            Title = title,
            Artist = "Artist",
            Album = "Album",
            Duration = TimeSpan.FromSeconds(180),
            PlaybackStatus = PlaybackStatus.Playing,
            TrackIdentityKey = title
        };
    }

    private sealed class CountingLyricsProvider : ILyricsProvider
    {
        public int RequestCount { get; private set; }

        public Task<LyricsResult?> GetLyricsAsync(TrackInfo track, CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult<LyricsResult?>(new LyricsResult
            {
                ProviderName = "Provider",
                Track = track,
                SyncedLyrics = "[00:01.00]Provider line"
            });
        }
    }

    private sealed class DelayedLyricsProvider : ILyricsProvider
    {
        private readonly TaskCompletionSource _oldTrackGate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<LyricsResult?> GetLyricsAsync(TrackInfo track, CancellationToken cancellationToken)
        {
            if (track.Title == "Old song")
            {
                await _oldTrackGate.Task;
            }

            return new LyricsResult
            {
                ProviderName = "Provider",
                Track = track,
                SyncedLyrics = $"[00:01.00]{track.Title}"
            };
        }

        public void ReleaseOldTrack()
        {
            _oldTrackGate.TrySetResult();
        }
    }

    private sealed class FakeMediaSessionService : IMediaSessionService
    {
        public event EventHandler<TrackInfo>? TrackChanged;

        public event EventHandler<PlaybackStateChangedEventArgs>? PlaybackStateChanged;

        public event EventHandler<PlaybackPositionChangedEventArgs>? PositionChanged;

        public TrackInfo? CurrentTrack { get; private set; }

        public bool IsSpotifyAvailable => CurrentTrack?.HasTrackMetadata == true;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task RefreshAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task TogglePlayPauseAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task SkipNextAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task SkipPreviousAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }

        public void PublishTrack(TrackInfo track)
        {
            CurrentTrack = track;
            TrackChanged?.Invoke(this, track);
            PlaybackStateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(track.PlaybackStatus));
            PositionChanged?.Invoke(this, new PlaybackPositionChangedEventArgs(track.Position, track.Duration));
        }
    }
}
