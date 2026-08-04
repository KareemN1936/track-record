namespace SpotifyLyricsOverlay.App.Models;

public sealed class TrackInfo
{
    public static TrackInfo SpotifyNotDetected { get; } = new()
    {
        Title = "Spotify not detected",
        Artist = "Open Spotify Desktop to begin.",
        PlaybackStatus = PlaybackStatus.Stopped,
        TrackIdentityKey = "spotify:not-detected"
    };

    public static TrackInfo NothingPlaying { get; } = new()
    {
        Title = "Nothing currently playing",
        Artist = "Start playback in Spotify Desktop.",
        PlaybackStatus = PlaybackStatus.Stopped,
        TrackIdentityKey = "spotify:nothing-playing"
    };

    public string Title { get; init; } = string.Empty;

    public string Artist { get; init; } = string.Empty;

    public string Album { get; init; } = string.Empty;

    public TimeSpan Duration { get; init; }

    public TimeSpan Position { get; init; }

    public PlaybackStatus PlaybackStatus { get; init; } = PlaybackStatus.Unknown;

    public byte[]? ArtworkBytes { get; init; }

    public string SourceApplicationIdentifier { get; init; } = string.Empty;

    public string TrackIdentityKey { get; init; } = string.Empty;

    public bool HasTrackMetadata => !string.IsNullOrWhiteSpace(Title)
        && Title != SpotifyNotDetected.Title
        && Title != NothingPlaying.Title;
}
