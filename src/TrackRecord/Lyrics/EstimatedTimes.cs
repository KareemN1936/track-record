namespace TrackRecord.Lyrics;

/// <summary>
/// Lets lyrics without times drift past at roughly the right pace. The overlay never highlights a line of these,
/// because it does not know which one is being sung.
/// </summary>
public static class EstimatedTimes
{
    private const double SingingStarts = 0.07;
    private const double SingingEnds = 0.93;

    public static IReadOnlyList<LyricLine> Spread(IReadOnlyList<LyricLine> lines, TimeSpan duration)
    {
        if (lines.Count == 0 || duration <= TimeSpan.Zero)
        {
            return lines;
        }

        // Long lines take longer to sing, so time is shared out by length.
        var total = lines.Sum(static line => line.Text.Length + 8);
        var before = 0;
        var result = new LyricLine[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            var part = SingingStarts + ((SingingEnds - SingingStarts) * before / total);
            result[i] = lines[i] with { Start = i == 0 ? TimeSpan.Zero : duration * part };
            before += lines[i].Text.Length + 8;
        }

        return result;
    }
}
