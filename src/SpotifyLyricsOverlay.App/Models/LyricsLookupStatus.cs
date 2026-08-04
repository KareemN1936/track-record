namespace SpotifyLyricsOverlay.App.Models;

public enum LyricsLookupStatus
{
    Idle,
    Searching,
    SynchronizedLyricsLoaded,
    PlainLyricsLoaded,
    Unavailable,
    NetworkUnavailable,
    RateLimited,
    Error
}
