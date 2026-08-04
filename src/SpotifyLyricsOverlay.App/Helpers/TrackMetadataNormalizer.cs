using System.Text.RegularExpressions;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Helpers;

public static partial class TrackMetadataNormalizer
{
    public static string NormalizeTitleForSearch(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return string.Empty;
        }

        var normalized = FeaturedArtistSuffixRegex().Replace(title, string.Empty);
        normalized = ParentheticalVersionRegex().Replace(normalized, string.Empty);
        normalized = DashVersionRegex().Replace(normalized, string.Empty);
        normalized = WhitespaceRegex().Replace(normalized, " ");
        return normalized.Trim();
    }

    public static string NormalizeArtistForSearch(string artist)
    {
        if (string.IsNullOrWhiteSpace(artist))
        {
            return string.Empty;
        }

        var normalized = FeaturedArtistWordRegex().Replace(artist, string.Empty);
        normalized = WhitespaceRegex().Replace(normalized, " ");
        return normalized.Trim(' ', ',', '&');
    }

    public static bool IsDurationCompatible(TrackInfo track, double resultDurationSeconds, double toleranceSeconds = 3)
    {
        if (track.Duration <= TimeSpan.Zero || resultDurationSeconds <= 0)
        {
            return true;
        }

        return Math.Abs(track.Duration.TotalSeconds - resultDurationSeconds) <= toleranceSeconds;
    }

    [GeneratedRegex(@"\s+(feat\.?|ft\.?|featuring)\s+.+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FeaturedArtistSuffixRegex();

    [GeneratedRegex(@"\s+(feat\.?|ft\.?|featuring)\s+.+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FeaturedArtistWordRegex();

    [GeneratedRegex(@"\s*[\(\[](?=.*\b(remaster(ed)?|live|radio edit|extended mix|version|mono|stereo|acoustic)\b).*?[\)\]]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ParentheticalVersionRegex();

    [GeneratedRegex(@"\s+-\s+.*\b(remaster(ed)?|live|radio edit|extended mix|version|mono|stereo|acoustic)\b.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DashVersionRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();
}
