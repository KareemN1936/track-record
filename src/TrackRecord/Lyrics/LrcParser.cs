using System.Globalization;
using System.Text.RegularExpressions;

namespace TrackRecord.Lyrics;

/// <summary>Reads the LRC format: <c>[mm:ss.xx]text</c>, repeated stamps, word stamps and the offset tag.</summary>
public static partial class LrcParser
{
    public static IReadOnlyList<LyricLine> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var offset = ReadOffset(text);
        var lines = new List<LyricLine>();
        foreach (var raw in text.EnumerateLines())
        {
            ReadLine(raw.Trim().TrimStart('\uFEFF').ToString(), offset, lines);
        }

        // List.Sort is unstable; OrderBy keeps lines that share a stamp in file order.
        return RemoveRepeatedPauses(lines.OrderBy(static line => line.Start));
    }

    private static void ReadLine(string raw, TimeSpan offset, List<LyricLine> lines)
    {
        var position = 0;
        var stamps = new List<TimeSpan>(1);
        while (LineStamp().Match(raw, position) is { Success: true } match && match.Index == position)
        {
            if (TryReadStamp(match, out var stamp))
            {
                stamps.Add(stamp);
            }

            position += match.Length;
            while (position < raw.Length && raw[position] == ' ')
            {
                position++;
            }
        }

        if (stamps.Count == 0)
        {
            return;
        }

        var text = Spaces().Replace(WordStamp().Replace(raw[position..], string.Empty), " ").Trim();
        if (text is "♪" or "♫" or "♪♪")
        {
            text = string.Empty;
        }

        foreach (var stamp in stamps)
        {
            // By convention a positive offset makes the lyrics appear sooner.
            var start = stamp - offset;
            lines.Add(new LyricLine(start < TimeSpan.Zero ? TimeSpan.Zero : start, text));
        }
    }

    private static IReadOnlyList<LyricLine> RemoveRepeatedPauses(IEnumerable<LyricLine> ordered)
    {
        var result = new List<LyricLine>();
        foreach (var line in ordered)
        {
            if (line.IsPause && (result.Count == 0 || result[^1].IsPause))
            {
                continue;
            }

            result.Add(line);
        }

        // A file with stamps but no words has nothing to show.
        return result.Exists(static line => !line.IsPause) ? result : [];
    }

    private static TimeSpan ReadOffset(string text)
    {
        var match = OffsetTag().Match(text);
        return
            match.Success
            && int.TryParse(match.Groups[1].ValueSpan, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var milliseconds)
            ? TimeSpan.FromMilliseconds(milliseconds)
            : TimeSpan.Zero;
    }

    private static bool TryReadStamp(Match match, out TimeSpan stamp)
    {
        stamp = default;
        var minutes = int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture);
        var seconds = int.Parse(match.Groups[2].ValueSpan, CultureInfo.InvariantCulture);
        if (seconds >= 60)
        {
            return false;
        }

        var fraction = match.Groups[3].Value.PadRight(3, '0');
        stamp = new TimeSpan(0, 0, minutes, seconds, int.Parse(fraction.AsSpan(0, 3), CultureInfo.InvariantCulture));
        return true;
    }

    [GeneratedRegex(@"\[([0-9]{1,3}):([0-9]{2})(?:[.:]([0-9]{1,3}))?\]", RegexOptions.CultureInvariant)]
    private static partial Regex LineStamp();

    [GeneratedRegex(@"<[0-9]{1,3}:[0-9]{2}(?:[.:][0-9]{1,3})?>", RegexOptions.CultureInvariant)]
    private static partial Regex WordStamp();

    [GeneratedRegex(@"\[offset:\s*([+-]?[0-9]{1,7})\s*\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OffsetTag();

    [GeneratedRegex(@"\s{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
