namespace SpotifyLyricsOverlay.App.Models;

public sealed class LyricsChangedEventArgs : EventArgs
{
    public LyricsChangedEventArgs(LyricsLookupStatus status, LyricsResult? lyricsResult)
    {
        Status = status;
        LyricsResult = lyricsResult;
    }

    public LyricsLookupStatus Status { get; }

    public LyricsResult? LyricsResult { get; }
}
