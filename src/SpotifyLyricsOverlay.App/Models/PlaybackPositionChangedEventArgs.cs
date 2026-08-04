namespace SpotifyLyricsOverlay.App.Models;

public sealed class PlaybackPositionChangedEventArgs : EventArgs
{
    public PlaybackPositionChangedEventArgs(TimeSpan position, TimeSpan duration)
    {
        Position = position;
        Duration = duration;
    }

    public TimeSpan Position { get; }

    public TimeSpan Duration { get; }
}
