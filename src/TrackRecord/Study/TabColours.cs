using TrackRecord.Rendering;

namespace TrackRecord.Study;

/// <summary>
/// Colours for the tabs. All are equally light and take their hue from the cover, so any evening's music gives a set
/// that belongs together, and a tab is still recognisable as its song.
/// </summary>
public static class TabColours
{
    private const double Usual = 0.76;
    private const double Darker = 0.68;
    private const double Lighter = 0.84;
    private const double MostChroma = 0.15;

    /// <summary>Covers with hardly any colour stay grey instead of being given one they do not have.</summary>
    private const double LeastChroma = 0.02;
    private const double SimilarHue = 0.35;

    public static IReadOnlyList<Shade> For(IReadOnlyList<StudyTab> tabs)
    {
        var shades = new Shade[tabs.Count];
        var before = (Hue: 0.0, IsGrey: true, Lightness: 0.0);
        for (var i = 0; i < tabs.Count; i++)
        {
            var isGrey = tabs[i].IsQuiet || tabs[i].Chroma < LeastChroma;
            var isSimilar = i > 0 && isGrey == before.IsGrey && (isGrey || Distance(tabs[i].Hue, before.Hue) < SimilarHue);
            var lightness =
                !isSimilar ? Usual
                : before.Lightness == Usual ? Darker
                : before.Lightness == Darker ? Lighter
                : Usual;
            shades[i] = tabs[i].IsQuiet
                ? Shade.FromOklch(0.6, 0.006, 1.2)
                : Shade.FromOklch(lightness, isGrey ? 0.004 : Math.Clamp(tabs[i].Chroma * 1.25, 0.05, MostChroma), tabs[i].Hue);
            before = (tabs[i].Hue, isGrey, lightness);
        }

        return shades;
    }

    /// <summary>
    /// One colour for each session: that of the song heard longest, or of the next one if the session before already has
    /// that colour. The same few songs every day still give a book that is nice to look at.
    /// </summary>
    public static IReadOnlyList<Shade> For(IReadOnlyList<StudySession> sessions)
    {
        var chosen = new List<StudyTab>();
        foreach (var session in sessions)
        {
            var songs = session.Tabs.Where(static tab => !tab.IsQuiet).OrderByDescending(static tab => tab.Seconds).ToList();
            var song = songs.Find(tab =>
                tab.Chroma >= LeastChroma && !chosen.TakeLast(4).Any(before => Distance(before.Hue, tab.Hue) < SimilarHue)
            );
            chosen.Add(song ?? songs.FirstOrDefault() ?? new StudyTab());
        }

        return For(chosen);
    }

    private static double Distance(double a, double b)
    {
        var turn = Math.Abs(a - b) % (2 * Math.PI);
        return Math.Min(turn, (2 * Math.PI) - turn);
    }
}
