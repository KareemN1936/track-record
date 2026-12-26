using System.Globalization;

namespace TrackRecord.Study;

/// <summary>
/// One quiet line on the desk that gives a reason to look back, or to go on for a little. It never says that something
/// is missing, and it says the same thing all week instead of asking for attention every time.
/// </summary>
/// <param name="Text">The line.</param>
/// <param name="Session">The session it is about, to open it.</param>
/// <param name="Period">The time it is about, to open the book there.</param>
public sealed record DeskNote(string Text, StudySession? Session = null, Period? Period = null)
{
    private const int DaysUntilOld = 30;
    private const int DaysUnheard = 21;

    /// <returns>The line for now, or null if there is nothing worth saying.</returns>
    public static DeskNote? Of(StudyBook book, DateTimeOffset now)
    {
        var today = StudyDay.Of(now);
        return LastWeek(book, today) ?? AlmostThere(book) ?? FromThePast(book, today) ?? First(book);
    }

    /// <summary>What the tabs are and that a book opens. Someone who has done it a few times knows.</summary>
    private static DeskNote? First(StudyBook book) =>
        book switch
        {
            { Subjects.Count: 0 } => null,
            { Sessions.Count: 0 } => new DeskNote("Every session adds a coloured tab to its book"),
            { Sessions.Count: <= 3 } => new DeskNote("Click the large book to open it and look back"),
            _ => null,
        };

    /// <summary>A week is worth a look on its first days, until the new one has begun.</summary>
    private static DeskNote? LastWeek(StudyBook book, DateOnly today)
    {
        var monday = StudyDay.MondayOf(today);
        if (today.DayNumber - monday.DayNumber > 2 || book.In(new Period(Stretch.Week, today)).Any())
        {
            return null;
        }

        var last = Recap.Of(book, new Period(Stretch.Week, monday.AddDays(-7)));
        if (last.Sessions.Count < 2)
        {
            return null;
        }

        var company = last.Soundtrack.Companion is { } artist ? $", mostly to {artist.Name}" : string.Empty;
        return new DeskNote($"Last week: {StudyFace.Total(last.Total)}{company}", Period: last.Period);
    }

    /// <summary>One more session of the chosen length would complete a mark.</summary>
    private static DeskNote? AlmostThere(StudyBook book)
    {
        if (book.Chosen.Length == 0)
        {
            return null;
        }

        var total = StudyBook.Total(book.SessionsOf(book.Chosen));
        var mark = HourMarks.After(total);
        var left = TimeSpan.FromHours(mark) - total;
        return total > TimeSpan.Zero && left.TotalMinutes <= (book.FocusMinutes > 0 ? book.FocusMinutes : 50)
            ? new DeskNote($"{Math.Max(1, (int)Math.Ceiling(left.TotalMinutes))} min to {mark} hours of {book.Chosen}")
            : null;
    }

    /// <summary>An evening from long ago, chosen for its song: one that has not been heard here for weeks.</summary>
    private static DeskNote? FromThePast(StudyBook book, DateOnly today)
    {
        var recent = Soundtrack
            .Of(book.Sessions.Where(session => today.DayNumber - session.Day.DayNumber < DaysUnheard))
            .Songs.Select(static song => song.Key)
            .ToHashSet();
        var old = book
            .Sessions.Where(session => today.DayNumber - session.Day.DayNumber >= DaysUntilOld && session.Minutes >= 20)
            .Select(session => (Session: session, Song: Soundtrack.Of([session], book.LeftOut).Songs.MaxBy(static song => song.Seconds)))
            .Where(entry => entry.Song is { Title.Length: <= 40 } song && !recent.Contains(song.Key))
            .OrderBy(static entry => entry.Session.Started)
            .ToList();
        if (old.Count == 0)
        {
            return null;
        }

        // The same one for a whole week, then another.
        var (session, song) = old[StudyDay.MondayOf(today).DayNumber / 7 * 7919 % old.Count];
        var subject = session.Subject.Length > 0 ? " of " + session.Subject : string.Empty;
        var day = session.Day.ToString(session.Day.Year == today.Year ? "d MMMM" : "d MMMM yyyy", CultureInfo.InvariantCulture);
        return new DeskNote($"{day}: {session.Minutes} minutes{subject}, with {song!.Title}", session);
    }
}
