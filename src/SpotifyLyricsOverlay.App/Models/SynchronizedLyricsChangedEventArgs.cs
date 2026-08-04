namespace SpotifyLyricsOverlay.App.Models;

public sealed class SynchronizedLyricsChangedEventArgs : EventArgs
{
    public SynchronizedLyricsChangedEventArgs(
        string previousLine,
        string currentLine,
        string nextLine,
        bool isSynchronized)
    {
        PreviousLine = previousLine;
        CurrentLine = currentLine;
        NextLine = nextLine;
        IsSynchronized = isSynchronized;
    }

    public string PreviousLine { get; }

    public string CurrentLine { get; }

    public string NextLine { get; }

    public bool IsSynchronized { get; }
}
