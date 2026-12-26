namespace TrackRecord.Learning;

/// <summary>
/// Estimates when each hidden word has just been sung. Lyrics only say when a line starts, so the time is shared out by
/// length, and a word comes a moment late rather than early: seeing it first would spoil the point.
/// </summary>
public static class RevealTimes
{
    private const double SecondsPerLetter = 0.14;
    private const double Settling = 0.9;

    /// <summary>The time after a word in which the singer, or the listener, has finished it.</summary>
    private const double Late = 0.25;

    /// <summary>Every word can be read for at least this long before the next line takes over.</summary>
    private const double Reading = 0.55;

    /// <param name="textLength">Length of the whole line.</param>
    /// <param name="words">The hidden words, in order.</param>
    /// <param name="length">Time until the next line, or null for the last one.</param>
    public static IReadOnlyList<TimeSpan> For(int textLength, IReadOnlyList<WordSpan> words, TimeSpan? length)
    {
        // A line followed by music is not sung for all of that time.
        var sung = (textLength * SecondsPerLetter) + Settling;
        var latest = double.MaxValue;
        if (length is { } time)
        {
            sung = Math.Min(sung, time.TotalSeconds * 0.9);
            latest = Math.Max(time.TotalSeconds - Reading, time.TotalSeconds * 0.5);
        }

        return [.. words.Select(word => TimeSpan.FromSeconds(Math.Min(latest, (sung * word.End / Math.Max(1, textLength)) + Late)))];
    }
}
