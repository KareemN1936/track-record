namespace SpotifyLyricsOverlay.App.Models;

public sealed class PlaybackStateChangedEventArgs : EventArgs
{
    public PlaybackStateChangedEventArgs(PlaybackStatus playbackStatus)
    {
        PlaybackStatus = playbackStatus;
    }

    public PlaybackStatus PlaybackStatus { get; }
}
