using System.Globalization;
using System.Text.RegularExpressions;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Helpers;

public static partial class LrcParser
{
    public static IReadOnlyList<LyricLine> Parse(string? lrcText)
    {
        if (string.IsNullOrEmpty(lrcText))
        {
            return [];
        }

        var offset = ParseOffset(lrcText);
        var parsedLines = new List<LyricLine>();
        var inputLines = lrcText.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);

        foreach (var inputLine in inputLines)
        {
            ParseLine(inputLine, offset, parsedLines);
        }

        var orderedLines = parsedLines
            .OrderBy(static line => line.Timestamp)
            .ThenBy(static line => line.Text, StringComparer.Ordinal)
            .ToArray();

        return ApplyDurations(orderedLines);
    }

    private static void ParseLine(string inputLine, TimeSpan offset, ICollection<LyricLine> parsedLines)
    {
        var timestampMatches = TimestampRegex().Matches(inputLine);
        if (timestampMatches.Count == 0)
        {
            return;
        }

        var lyricText = TimestampRegex().Replace(inputLine, string.Empty);
        foreach (Match timestampMatch in timestampMatches)
        {
            if (!TryParseTimestamp(timestampMatch, out var timestamp))
            {
                continue;
            }

            var adjustedTimestamp = timestamp + offset;
            if (adjustedTimestamp < TimeSpan.Zero)
            {
                adjustedTimestamp = TimeSpan.Zero;
            }

            parsedLines.Add(new LyricLine(adjustedTimestamp, lyricText));
        }
    }

    private static IReadOnlyList<LyricLine> ApplyDurations(IReadOnlyList<LyricLine> orderedLines)
    {
        var linesWithDurations = new LyricLine[orderedLines.Count];
        for (var index = 0; index < orderedLines.Count; index++)
        {
            var current = orderedLines[index];
            TimeSpan? duration = null;

            var nextLaterLine = orderedLines
                .Skip(index + 1)
                .FirstOrDefault(nextLine => nextLine.Timestamp > current.Timestamp);
            if (nextLaterLine is not null)
            {
                duration = nextLaterLine.Timestamp - current.Timestamp;
            }

            linesWithDurations[index] = current with { Duration = duration };
        }

        return linesWithDurations;
    }

    private static TimeSpan ParseOffset(string lrcText)
    {
        var match = OffsetRegex().Match(lrcText);
        if (!match.Success)
        {
            return TimeSpan.Zero;
        }

        return int.TryParse(match.Groups["offset"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var offsetMilliseconds)
            ? TimeSpan.FromMilliseconds(offsetMilliseconds)
            : TimeSpan.Zero;
    }

    private static bool TryParseTimestamp(Match match, out TimeSpan timestamp)
    {
        timestamp = TimeSpan.Zero;

        if (!int.TryParse(match.Groups["minutes"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
            || !int.TryParse(match.Groups["seconds"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || seconds >= 60)
        {
            return false;
        }

        var milliseconds = 0;
        var fraction = match.Groups["fraction"].Value;
        if (fraction.Length > 0)
        {
            milliseconds = fraction.Length switch
            {
                1 => int.Parse(fraction, CultureInfo.InvariantCulture) * 100,
                2 => int.Parse(fraction, CultureInfo.InvariantCulture) * 10,
                _ => int.Parse(fraction[..3], CultureInfo.InvariantCulture)
            };
        }

        timestamp = TimeSpan.FromMinutes(minutes)
            + TimeSpan.FromSeconds(seconds)
            + TimeSpan.FromMilliseconds(milliseconds);
        return true;
    }

    [GeneratedRegex(@"\[(?<minutes>\d{1,2}):(?<seconds>\d{2})(?:[\.:](?<fraction>\d{1,3}))?\]", RegexOptions.CultureInvariant)]
    private static partial Regex TimestampRegex();

    [GeneratedRegex(@"\[offset:(?<offset>[+-]?\d+)\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OffsetRegex();
}
