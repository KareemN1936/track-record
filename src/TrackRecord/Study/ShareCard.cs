using System.Globalization;
using System.Text;

namespace TrackRecord.Study;

/// <summary>What a picture to share says, whatever it is about. It never contains more than the user can see on it.</summary>
public sealed record ShareCard
{
    /// <summary>With more songs than this, nobody could read their names in a chat.</summary>
    private const int MostSongs = 6;

    /// <summary>What to call it next to another card.</summary>
    public required string Name { get; init; }

    /// <summary>The one thing it is about: a number, or the name of an artist.</summary>
    public required string Headline { get; init; }

    public bool IsNumber { get; init; } = true;

    /// <summary>What the headline means, for example "hours of".</summary>
    public required string Meaning { get; init; }

    /// <summary>The subject, or another word for it once the user hides it.</summary>
    public required string Subject { get; init; }

    /// <summary>What stands there without the subject.</summary>
    public string Instead { get; init; } = "studying";

    /// <summary>One more line, for example "mostly Ana Merle".</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>When it was.</summary>
    public required string When { get; init; }

    public required IReadOnlyList<StudyTab> Tabs { get; init; }

    /// <summary>The colour of the song that belongs to it most.</summary>
    public double Hue { get; init; }

    public double Chroma { get; init; }

    /// <summary>Drawn as the closed book of a subject instead of a page.</summary>
    public bool IsBook { get; init; }

    /// <summary>Hours that were completed with this session, or 0.</summary>
    public int Mark { get; init; }

    /// <summary>Whether the tabs are as long as their songs were heard, or all have room for a name.</summary>
    public bool IsTimed { get; init; }

    /// <summary>The card of one session.</summary>
    public static ShareCard Of(StudySession session, StudyBook book)
    {
        var (hue, chroma) = ColourOf(session.Tabs);
        return new ShareCard
        {
            Name = "This session",
            Headline = Recap.NumberOf(session.Length),
            Meaning = Recap.MeaningOf(session.Length),
            Subject = session.Subject,
            When = Say(session.Day),
            Detail = session.Line ?? MostlyIn(session, book),
            Tabs = session.Tabs,
            Hue = hue,
            Chroma = chroma,
            Mark = PageLine.MarkOf(book, session),
            IsTimed = true,
        };
    }

    /// <summary>The card of a day, a week, a month, or a whole subject.</summary>
    public static ShareCard Of(Recap recap)
    {
        var (hue, chroma) = ColourOf(recap.Tabs);
        var isBook = recap.Subject?.Length > 0 && recap.Period.Stretch == Stretch.All;
        var sessions = recap.Sessions.Count == 1 ? "1 session" : $"{recap.Sessions.Count} sessions";
        return new ShareCard
        {
            Name = recap.Period.Stretch == Stretch.Day ? "The whole day" : "Time",
            Headline = Recap.NumberOf(recap.Total),
            Meaning = Recap.MeaningOf(recap.Total),
            Subject = recap.Subject ?? string.Empty,
            When = recap.Period.Stretch == Stretch.All ? Since(recap) : recap.Period.Name,
            Detail = recap.Soundtrack.Companion is { } artist ? $"{sessions}, mostly to {artist.Name}" : sessions,
            Tabs = recap.Period.Stretch == Stretch.Day ? recap.Tabs : [.. recap.Tabs.Take(MostSongs)],
            Hue = hue,
            Chroma = chroma,
            IsBook = isBook,
        };
    }

    /// <summary>The card of the artist heard longest, or null if none was there long enough.</summary>
    public static ShareCard? OfArtist(Recap recap)
    {
        if (recap.Soundtrack.Companion is not { } artist)
        {
            return null;
        }

        return new ShareCard
        {
            Name = artist.Name,
            Headline = artist.Name,
            IsNumber = false,
            Meaning = $"got me through {Recap.NumberOf(recap.Total)} {Recap.MeaningOf(recap.Total)}",
            Subject = recap.Subject ?? string.Empty,
            Detail = $"playing for {StudyFace.Total(TimeSpan.FromSeconds(artist.Seconds))} of it",
            When = recap.Period.Stretch == Stretch.All ? Since(recap) : recap.Period.Name,
            Tabs =
            [
                .. artist
                    .Songs.OrderByDescending(static song => song.Sessions)
                    .ThenByDescending(static song => song.Seconds)
                    .Take(MostSongs)
                    .Select(static song => song.ToTab() with { Artist = StudyFace.Total(TimeSpan.FromSeconds(song.Seconds)) }),
            ],
            Hue = artist.Hue,
            Chroma = artist.Chroma,
        };
    }

    /// <summary>
    /// The card without what the user took off it. A hidden name must not come back in the sentence below, so a detail
    /// that mentions it goes as well.
    /// </summary>
    /// <param name="hidesSubject">Whether the subject stays private.</param>
    /// <param name="nameless">The tabs whose songs stay private.</param>
    public ShareCard Without(bool hidesSubject, IReadOnlySet<int> nameless)
    {
        var isTold =
            (hidesSubject && (Mentions(Subject) || PageLine.IsAboutSubject(Detail)))
            || Tabs.Where(
                    (tab, i) => nameless.Contains(i) && (Mentions(SongNames.MainArtist(tab.Artist)) || Mentions(SongNames.Clean(tab.Title)))
                )
                .Any();
        return this with { Subject = hidesSubject ? string.Empty : Subject, Detail = isTold ? string.Empty : Detail };

        bool Mentions(string name) => name.Length > 0 && Detail.Contains(name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The same in a line of words and a row of coloured squares, for chats where a picture is too much.</summary>
    public string ToText()
    {
        var subject = Subject.Length > 0 ? Subject : Instead;
        var words = new StringBuilder($"{Headline} {Meaning} {subject}");
        if (Detail.Length > 0)
        {
            words.Append(IsNumber && Detail.EndsWith('.') ? ". " : ", ").Append(Detail);
        }

        words.Append('\n');
        foreach (var tab in Tabs.Take(20))
        {
            words.Append(SquareOf(tab));
        }

        return words.ToString();
    }

    /// <summary>The square closest to the colour of a tab.</summary>
    public static string SquareOf(StudyTab tab)
    {
        if (tab.IsQuiet || tab.Chroma < 0.02)
        {
            return "\u2B1C";
        }

        var degrees = ((tab.Hue * 180 / Math.PI) + 360) % 360;
        return degrees switch
        {
            < 35 or >= 345 => "\U0001F7E5",
            < 75 => "\U0001F7E7",
            < 115 => "\U0001F7E8",
            < 195 => "\U0001F7E9",
            < 280 => "\U0001F7E6",
            _ => "\U0001F7EA",
        };
    }

    private static string MostlyIn(StudySession session, StudyBook book) =>
        Soundtrack.Of([session], book.LeftOut).Artists.FirstOrDefault() is { } artist && artist.Seconds > session.Length.TotalSeconds * 0.3
            ? $"mostly to {artist.Name}"
            : string.Empty;

    private static (double Hue, double Chroma) ColourOf(IReadOnlyList<StudyTab> tabs) =>
        tabs.Where(static tab => !tab.IsQuiet).MaxBy(static tab => tab.Seconds) is { } longest ? (longest.Hue, longest.Chroma) : (4.8, 0.1);

    private static string Since(Recap recap)
    {
        if (recap.Sessions.Count == 0)
        {
            return string.Empty;
        }

        var (first, last) = (recap.Sessions[0].Day, recap.Sessions[^1].Day);
        if (first == last)
        {
            return Say(last);
        }

        var start = first.ToString(first.Year == last.Year ? "d MMM" : "d MMM yyyy", CultureInfo.InvariantCulture);
        return $"{start} to {last.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}";
    }

    private static string Say(DateOnly day) => day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
}
