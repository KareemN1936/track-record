using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Services.Lyrics;

public interface ILyricsLookupService : IDisposable
{
    event EventHandler<LyricsChangedEventArgs>? LyricsChanged;

    LyricsLookupStatus CurrentStatus { get; }

    LyricsResult? CurrentLyrics { get; }

    string CacheDirectory { get; }

    void ClearCache();
}
