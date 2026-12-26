using System.Text.RegularExpressions;

namespace TrackRecord.Study;

/// <summary>
/// Finds out whether two names mean the same song. "Salt (Remastered 2011)" is "Salt", but a live or acoustic version
/// sounds different and stays a song of its own. Only used for counting: what the player said is kept as it was.
/// </summary>
public static partial class SongNames
{
    /// <summary>What a player says when it does not know the artist.</summary>
    private static readonly string[] Nobody = ["Various Artists", "Unknown Artist"];

    public static string Clean(string title)
    {
        // "Salt (Official Audio) ft. Ana Merle" only shows its first note once the guest is gone.
        var name = title.Trim();
        while (Guest().Replace(Edition().Replace(name, string.Empty), string.Empty).Trim() is { Length: > 0 } shorter && shorter != name)
        {
            name = shorter;
        }

        return name;
    }

    /// <summary>
    /// The artist whose song it is, without guests. Commas and ampersands stay, because many names contain them.
    /// Empty if there is none.
    /// </summary>
    public static string MainArtist(string artist)
    {
        var name = Channel().Replace(Guest().Replace(artist, string.Empty), string.Empty).Trim();
        return Nobody.Contains(name, StringComparer.OrdinalIgnoreCase) ? string.Empty : name;
    }

    /// <summary>The same for every spelling of the same song.</summary>
    public static string KeyOf(string title, string artist) => $"{Clean(title)}\n{MainArtist(artist)}".ToUpperInvariant();

    /// <summary>Endings that say which release this is, not which recording.</summary>
    [GeneratedRegex(
        @"\s*(?:[\(\[]|\s[-–]\s)\s*(?:(?:\d{4}\s+)?(?:digital(?:ly)?\s+)?remaster(?:ed)?(?:\s+\d{4})?(?:\s+version)?|(?:single|album|original|radio)\s+(?:version|edit|mix)|official\s+(?:music\s+|lyrics?\s+)?(?:video|audio|visuali[sz]er)|lyrics?(?:\s+video)?|audio|visuali[sz]er)\s*[\)\]]?\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex Edition();

    [GeneratedRegex(
        @"\s*[\(\[]\s*(?:feat\.?|ft\.?|featuring)\s[^\)\]]*[\)\]]|\s+(?:feat\.|ft\.|featuring)\s.*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex Guest();

    /// <summary>YouTube makes channels like "Ana Merle - Topic" for the artists it plays.</summary>
    [GeneratedRegex(@"\s-\sTopic$", RegexOptions.CultureInvariant)]
    private static partial Regex Channel();
}
