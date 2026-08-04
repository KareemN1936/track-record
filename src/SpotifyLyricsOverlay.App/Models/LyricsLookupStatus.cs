namespace SpotifyLyricsOverlay.App.Models;

public enum LyricsLookupStatus
{
    Idle,
    Searching,
    UsingCachedLyrics,
    SynchronizedLyricsLoaded,
    PlainLyricsLoaded,
    Unavailable,
    NetworkUnavailable,
    RateLimited,
    Error
}
