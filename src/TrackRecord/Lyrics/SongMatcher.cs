using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TrackRecord.Media;
using TrackRecord.Platform;

namespace TrackRecord.Lyrics;

/// <summary>Cleans up player titles for searching and decides which search results are the same recording.</summary>
public static partial class SongMatcher
{
    private const double LowestScore = 0.62;
    private const double LargestDurationGap = 6;

    /// <summary>Removes parts that name an edition or guest and are rarely written the same way twice.</summary>
    public static string CleanTitle(string title)
    {
        var clean = GuestInBrackets().Replace(title, string.Empty);
        clean = EditionInBrackets().Replace(clean, string.Empty);
        clean = EditionAfterDash().Replace(clean, string.Empty);
        clean = GuestAtEnd().Replace(clean, string.Empty).Trim();
        return clean.Length > 0 ? clean : title.Trim();
    }

    /// <summary>Players join artists with commas; lyric databases usually file a song under the first one.</summary>
    public static string MainArtist(string artist)
    {
        var clean = GuestAtEnd().Replace(artist, string.Empty);
        var cut = clean.IndexOfAny([',', ';']);
        return (cut > 0 ? clean[..cut] : clean).Trim();
    }

    /// <summary>Best match first. Results that are probably another song are left out.</summary>
    public static IReadOnlyList<LyricsRecord> Rank(Track track, IEnumerable<LyricsRecord> records) =>
        [
            .. records
                .Select(record => (record, score: Score(track, record)))
                .Where(static pair => pair.score >= LowestScore)
                .OrderByDescending(static pair => pair.score)
                .Select(static pair => pair.record),
        ];

    public static double Score(Track track, LyricsRecord record)
    {
        if (!record.HasContent)
        {
            return 0;
        }

        var gap = track.Duration > TimeSpan.Zero && record.Duration > 0 ? Math.Abs(track.Duration.TotalSeconds - record.Duration) : 2;
        if (gap > LargestDurationGap)
        {
            return 0;
        }

        var title = Similarity(CleanTitle(track.Title), CleanTitle(record.TrackName ?? string.Empty));
        var artist = Math.Max(
            Similarity(track.Artist, record.ArtistName ?? string.Empty),
            Similarity(MainArtist(track.Artist), MainArtist(record.ArtistName ?? string.Empty))
        );
        if (title < 0.55 || artist < 0.4)
        {
            return 0;
        }

        // Timing matters most among real matches: a two second gap already means another edit.
        var length = 1 - (gap / LargestDurationGap);
        var synced = string.IsNullOrWhiteSpace(record.SyncedLyrics) ? 0 : 1;
        return (title * 0.4) + (artist * 0.25) + (length * 0.2) + (synced * 0.15);
    }

    /// <summary>Compares names by shared letter pairs, ignoring case, accents and punctuation. 1 is identical.</summary>
    public static double Similarity(string left, string right)
    {
        var a = Simplify(left);
        var b = Simplify(right);
        if (a == b)
        {
            return 1;
        }

        if (a.Length < 2 || b.Length < 2)
        {
            return 0;
        }

        var pairs = new Dictionary<(char, char), int>();
        for (var i = 1; i < a.Length; i++)
        {
            var pair = (a[i - 1], a[i]);
            pairs[pair] = pairs.GetValueOrDefault(pair) + 1;
        }

        var shared = 0;
        for (var i = 1; i < b.Length; i++)
        {
            var pair = (b[i - 1], b[i]);
            if (pairs.TryGetValue(pair, out var count) && count > 0)
            {
                pairs[pair] = count - 1;
                shared++;
            }
        }

        return 2.0 * shared / (a.Length + b.Length - 2);
    }

    private static string Simplify(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var letter in WindowsText.Decompose(text))
        {
            if (char.IsLetterOrDigit(letter) && CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(letter));
            }
        }

        // Titles made only of symbols still need something to compare.
        return builder.Length > 0 ? builder.ToString() : text.Trim();
    }

    private const string Editions =
        @"remaster(?:ed)?|live|radio edit|single|edit|extended|version|mono|stereo|acoustic|deluxe|bonus|explicit|clean|demo|mix|anniversary|soundtrack|from";

    [GeneratedRegex(
        @"\s*[\(\[]\s*(?:feat\.?|ft\.?|featuring|with)\s[^\)\]]*[\)\]]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex GuestInBrackets();

    [GeneratedRegex(@"\s+(?:feat\.?|ft\.?|featuring)\s.+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GuestAtEnd();

    [GeneratedRegex(@"\s*[\(\[][^\)\]]*\b(?:" + Editions + @")\b[^\)\]]*[\)\]]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EditionInBrackets();

    [GeneratedRegex(@"\s+[-–]\s+(?=.*\b(?:" + Editions + @")\b).*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EditionAfterDash();
}
