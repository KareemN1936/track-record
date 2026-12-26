namespace TrackRecord.Lyrics;

public enum LyricsKind
{
    None,
    Instrumental,
    Plain,
    Synced,
}

/// <summary>Lyrics ready to display. Plain lyrics have no usable times.</summary>
public sealed class SongLyrics
{
    public static SongLyrics None { get; } = new(LyricsKind.None, []);

    public static SongLyrics Instrumental { get; } = new(LyricsKind.Instrumental, []);

    private SongLyrics(LyricsKind kind, IReadOnlyList<LyricLine> lines)
    {
        Kind = kind;
        Lines = lines;
    }

    public LyricsKind Kind { get; }

    public IReadOnlyList<LyricLine> Lines { get; }

    public static SongLyrics Create(string? synced, string? plain, bool instrumental)
    {
        var timed = LrcParser.Parse(synced);
        if (timed.Count > 0)
        {
            return new SongLyrics(LyricsKind.Synced, timed);
        }

        var words = (plain ?? string.Empty)
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(static line => new LyricLine(TimeSpan.Zero, line))
            .ToArray();
        if (words.Length > 0)
        {
            return new SongLyrics(LyricsKind.Plain, words);
        }

        return instrumental ? Instrumental : None;
    }
}
