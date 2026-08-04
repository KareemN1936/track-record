using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Services.Media;

public interface IMediaSessionService : IAsyncDisposable
{
    event EventHandler<TrackInfo>? TrackChanged;

    event EventHandler<PlaybackStateChangedEventArgs>? PlaybackStateChanged;

    event EventHandler<PlaybackPositionChangedEventArgs>? PositionChanged;

    TrackInfo? CurrentTrack { get; }

    bool IsSpotifyAvailable { get; }

    Task StartAsync(CancellationToken cancellationToken);

    Task RefreshAsync(CancellationToken cancellationToken);

    Task TogglePlayPauseAsync(CancellationToken cancellationToken);

    Task SkipNextAsync(CancellationToken cancellationToken);

    Task SkipPreviousAsync(CancellationToken cancellationToken);
}
