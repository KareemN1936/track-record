namespace SpotifyLyricsOverlay.App.Models;

public sealed class LyricsResult
{
    public string ProviderName { get; init; } = string.Empty;

    public TrackInfo Track { get; init; } = TrackInfo.SpotifyNotDetected;

    public string? SyncedLyrics { get; init; }

    public string? PlainLyrics { get; init; }

    public bool IsInstrumental { get; init; }

    public bool HasSynchronizedLyrics => !string.IsNullOrWhiteSpace(SyncedLyrics);

    public bool HasPlainLyrics => !string.IsNullOrWhiteSpace(PlainLyrics);
}
