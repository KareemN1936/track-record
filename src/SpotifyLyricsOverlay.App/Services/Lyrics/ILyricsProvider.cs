using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Services.Lyrics;

public interface ILyricsProvider
{
    Task<LyricsResult?> GetLyricsAsync(TrackInfo track, CancellationToken cancellationToken);
}
