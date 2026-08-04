using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Helpers;

public static class SynchronizedLyricSelector
{
    public static SynchronizedLyricsChangedEventArgs SelectLines(
        IReadOnlyList<LyricLine> lines,
        TimeSpan playbackPosition)
    {
        if (lines.Count == 0)
        {
            return new SynchronizedLyricsChangedEventArgs(string.Empty, "Lyrics unavailable", string.Empty, isSynchronized: false);
        }

        var currentIndex = FindCurrentLineIndex(lines, playbackPosition);
        var previousLine = currentIndex > 0 ? lines[currentIndex - 1].Text : string.Empty;
        var currentLine = currentIndex >= 0 ? lines[currentIndex].Text : string.Empty;
        var nextLine = currentIndex < lines.Count - 1 ? lines[currentIndex + 1].Text : string.Empty;

        if (currentIndex < 0)
        {
            currentLine = string.Empty;
            nextLine = lines[0].Text;
        }

        return new SynchronizedLyricsChangedEventArgs(previousLine, currentLine, nextLine, isSynchronized: true);
    }

    private static int FindCurrentLineIndex(IReadOnlyList<LyricLine> lines, TimeSpan playbackPosition)
    {
        var low = 0;
        var high = lines.Count - 1;
        var bestIndex = -1;

        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            if (lines[middle].Timestamp <= playbackPosition)
            {
                bestIndex = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return bestIndex;
    }
}
