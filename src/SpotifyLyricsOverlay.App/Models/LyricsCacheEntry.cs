namespace SpotifyLyricsOverlay.App.Models;

public sealed class LyricsCacheEntry
{
    public int SchemaVersion { get; set; } = 1;

    public string ProviderName { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Artist { get; set; } = string.Empty;

    public string Album { get; set; } = string.Empty;

    public double DurationSeconds { get; set; }

    public DateTimeOffset RetrievedAt { get; set; } = DateTimeOffset.UtcNow;

    public string? SyncedLyrics { get; set; }

    public string? PlainLyrics { get; set; }

    public bool IsInstrumental { get; set; }
}
