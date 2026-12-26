namespace TrackRecord.Lyrics;

/// <summary>What should be on screen at a moment in the song, and when that next changes.</summary>
/// <param name="Line">Index of the line being sung, or -1 before the first one.</param>
/// <param name="ShowCover">True in an instrumental stretch long enough to give the space to the cover.</param>
/// <param name="NextChange">Song position of the next change, or null if nothing else will change.</param>
public readonly record struct LyricMoment(int Line, bool ShowCover, TimeSpan? NextChange);

/// <summary>Turns a song position into a <see cref="LyricMoment"/>, so the app can sleep between changes.</summary>
public sealed class LyricTimeline
{
    /// <summary>Shorter pauses keep the lyrics up; switching for a breath would feel restless.</summary>
    public static readonly TimeSpan ShortestCoverMoment = TimeSpan.FromSeconds(9);

    private static readonly TimeSpan LongestLastLine = TimeSpan.FromSeconds(12);

    private static readonly TimeSpan CoverDelay = TimeSpan.FromSeconds(1.2);
    private static readonly TimeSpan LyricsLead = TimeSpan.FromSeconds(1.8);

    private readonly IReadOnlyList<LyricLine> _lines;

    public LyricTimeline(IReadOnlyList<LyricLine> lines)
    {
        _lines = lines;
    }

    public IReadOnlyList<LyricLine> Lines => _lines;

    /// <summary>
    /// Many lyrics files do not say when the last line ends. Adds that, so the song can close with its cover.
    /// </summary>
    public static IReadOnlyList<LyricLine> WithEnding(IReadOnlyList<LyricLine> lines, TimeSpan duration)
    {
        if (lines.Count == 0 || lines[^1].IsPause)
        {
            return lines;
        }

        var end = lines[^1].Start + LongestLastLine;
        return end + ShortestCoverMoment < duration ? [.. lines, new LyricLine(end, string.Empty)] : lines;
    }

    public LyricMoment At(TimeSpan position)
    {
        if (_lines.Count == 0)
        {
            return new LyricMoment(-1, true, null);
        }

        var index = IndexAt(position);
        var isPause = index < 0 || _lines[index].IsPause;
        TimeSpan? next = index + 1 < _lines.Count ? _lines[index + 1].Start : null;
        if (!isPause)
        {
            return new LyricMoment(index, false, next);
        }

        var start = index < 0 ? TimeSpan.Zero : _lines[index].Start + CoverDelay;
        if (next is null)
        {
            // The singing is over: leave the cover up until the song ends.
            return position < start ? new LyricMoment(index, false, start) : new LyricMoment(index, true, null);
        }

        var end = next.Value - LyricsLead;
        var isLongEnough = next.Value - (index < 0 ? TimeSpan.Zero : _lines[index].Start) >= ShortestCoverMoment;
        if (!isLongEnough || position >= end)
        {
            return new LyricMoment(index, false, next);
        }

        return position < start ? new LyricMoment(index, false, start) : new LyricMoment(index, true, end);
    }

    private int IndexAt(TimeSpan position)
    {
        var low = 0;
        var high = _lines.Count - 1;
        while (low <= high)
        {
            var middle = (low + high) >>> 1;
            if (_lines[middle].Start <= position)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return high;
    }
}
