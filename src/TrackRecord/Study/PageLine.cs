namespace TrackRecord.Study;

/// <summary>
/// One true sentence about a session, for when there is something to say. It speaks about the sessions it knows, never
/// about the person: no praise, no advice and nothing that got worse.
/// </summary>
public static class PageLine
{
    /// <summary>Before this many earlier sessions everything would be a first.</summary>
    private const int FewestBefore = 3;

    private const int LongestTitle = 32;
    private const string HoursOf = " hours of ";
    private const string LongestOf = "Your longest ";
    private static readonly int[] Rounds = [5, 10, 25, 50, 100];

    /// <returns>The sentence, or null if this was a session like others.</returns>
    public static string? Of(StudyBook book, StudySession session)
    {
        if (MarkOf(book, session) is var mark and > 0)
        {
            return $"{mark}{HoursOf}{session.Subject}.";
        }

        var before = book.Sessions.Where(other => other.Started < session.Started).OrderBy(static other => other.Started).ToList();
        if (before.Count < FewestBefore || session.IsAdded)
        {
            return null;
        }

        // The same kind of sentence twice in a row would sound like a machine.
        return Candidates(before, session, book.LeftOut)
            .FirstOrDefault(line => before[^1].Line is not { } last || BeginningOf(line) != BeginningOf(last));

        static string BeginningOf(string line) => string.Join(' ', line.Split(' ').Take(2));
    }

    /// <summary>Whether it names the subject, even one that has another name by now.</summary>
    public static bool IsAboutSubject(string line) =>
        line.Contains(HoursOf, StringComparison.Ordinal) || line.StartsWith(LongestOf, StringComparison.Ordinal);

    /// <summary>The same sentence after the subject got a new name.</summary>
    public static string Rename(string line, string old, string name)
    {
        if (!IsAboutSubject(line) || line.LastIndexOf(old, StringComparison.OrdinalIgnoreCase) is not (var at and >= 0))
        {
            return line;
        }

        return string.Concat(line.AsSpan(0, at), name, line.AsSpan(at + old.Length));
    }

    /// <returns>The hours this session completed for its subject, or 0.</returns>
    public static int MarkOf(StudyBook book, StudySession session)
    {
        // Hours without a subject are not all the hours there are, so there is nothing true to say about them.
        if (session.Subject.Length == 0)
        {
            return 0;
        }

        var before = TimeSpan.FromSeconds(
            book.SessionsOf(session.Subject).Where(other => other.Started < session.Started).Sum(static other => other.Length.TotalSeconds)
        );
        var reached = HourMarks.Reached(before + session.Length);
        return reached > HourMarks.Reached(before) ? reached : 0;
    }

    private static IEnumerable<string> Candidates(IReadOnlyList<StudySession> before, StudySession session, IReadOnlyList<string> leftOut)
    {
        var here = Soundtrack.Of([session], leftOut);
        if (
            here.Songs is [{ Title.Length: <= LongestTitle } only]
            && only.Seconds > 20 * 60
            && only.Seconds > session.Length.TotalSeconds * 0.9
        )
        {
            yield return $"One song all the way: {only.Title}.";
        }

        var same = before.Where(other => other.Subject.Equals(session.Subject, StringComparison.OrdinalIgnoreCase)).ToList();
        if (
            session.Subject.Length > 0
            && same.Count >= FewestBefore
            && session.Length.TotalMinutes >= same.Max(static other => other.Length.TotalMinutes) + 5
        )
        {
            yield return $"{LongestOf}{session.Subject} session.";
        }

        var all = Soundtrack.Of(before, leftOut);
        var known = all.Songs.ToDictionary(static song => song.Key, static song => song.Sessions);
        foreach (var song in here.Songs.Where(static song => song.Title.Length <= LongestTitle))
        {
            if (known.TryGetValue(song.Key, out var times) && Rounds.Contains(times + 1))
            {
                yield return $"In {times + 1} sessions now: {song.Title}.";
                break;
            }
        }

        var artists = all.Artists.Select(static artist => artist.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var strangers = here.Artists.Where(artist => !artists.Contains(artist.Name)).ToList();
        if (strangers.Count is 1 or 2 && strangers[0].Name.Length <= LongestTitle)
        {
            yield return $"First session with {strangers[0].Name}.";
        }

        if (IsLate(session) && !before.Any(IsLate))
        {
            yield return "First session after midnight.";
        }

        if (IsEarly(session) && !before.Any(IsEarly))
        {
            yield return "First session before 8 in the morning.";
        }
    }

    private static bool IsLate(StudySession session) => session.Started.Hour < 4;

    private static bool IsEarly(StudySession session) => session.Started.Hour is >= 4 and < 8;
}
