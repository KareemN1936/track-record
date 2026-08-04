using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Services.Lyrics;

public interface ILyricsSynchronizationService : IDisposable
{
    event EventHandler<SynchronizedLyricsChangedEventArgs>? LinesChanged;

    string PreviousLine { get; }

    string CurrentLine { get; }

    string NextLine { get; }

    bool IsSynchronized { get; }

    bool IsPaused { get; }

    void TogglePaused();
}
