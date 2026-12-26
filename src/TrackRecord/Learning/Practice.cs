using TrackRecord.Lyrics;

namespace TrackRecord.Learning;

/// <summary>
/// Notices when a song was really listened to, so that skipping to the end does not count as practice.
/// </summary>
public sealed class Practice(IReadOnlyList<LyricLine> lines)
{
    private const double EnoughOfSong = 0.8;

    private readonly bool[] _heard = new bool[lines.Count];
    private readonly int _last = LastSung(lines);
    private int _line = -1;

    /// <summary>True from the last line on, if enough of the lines before it were heard.</summary>
    public bool IsDone { get; private set; }

    /// <summary>Takes the line being sung.</summary>
    /// <returns>True at the moment the song has been practised.</returns>
    public bool At(int line)
    {
        if (line == _line)
        {
            return false;
        }

        _line = line;
        if (line < 0 || line >= lines.Count)
        {
            return false;
        }

        _heard[line] = true;
        if (IsDone || line < _last)
        {
            return false;
        }

        var sung = 0;
        var heard = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            if (!lines[i].IsPause)
            {
                sung++;
                heard += _heard[i] ? 1 : 0;
            }
        }

        IsDone = sung > 0 && heard >= sung * EnoughOfSong;
        return IsDone;
    }

    private static int LastSung(IReadOnlyList<LyricLine> lines)
    {
        for (var i = lines.Count - 1; i >= 0; i--)
        {
            if (!lines[i].IsPause)
            {
                return i;
            }
        }

        return int.MaxValue;
    }
}
