namespace SpotifyLyricsOverlay.App.Models;

public sealed record LyricLine(TimeSpan Timestamp, string Text, TimeSpan? Duration = null);
