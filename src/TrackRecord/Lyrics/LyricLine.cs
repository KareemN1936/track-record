namespace TrackRecord.Lyrics;

/// <summary>One timed line. An empty text marks a pause in the singing.</summary>
public readonly record struct LyricLine(TimeSpan Start, string Text)
{
    public bool IsPause => Text.Length == 0;
}
