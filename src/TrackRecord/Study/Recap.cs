using System.Globalization;

namespace TrackRecord.Study;

/// <summary>What can be said about any number of sessions: one subject or all, one day or all time.</summary>
public sealed record Recap
{
    /// <summary>More songs than this would be too thin to read.</summary>
    public const int MostSongs = 9;

    public required Period Period { get; init; }

    /// <summary>The subject it is about, or null for all of them. Empty is studying without a subject.</summary>
    public string? Subject { get; init; }

    /// <summary>The oldest first.</summary>
    public required IReadOnlyList<StudySession> Sessions { get; init; }

    public required Soundtrack Soundtrack { get; init; }

    public required TimeSpan Total { get; init; }

    /// <summary>What sticks out at the side: every song of a day in its order, or the ones that came back most in a longer time.</summary>
    public required IReadOnlyList<StudyTab> Tabs { get; init; }

    public static Recap Of(StudyBook book, Period period, string? subject = null)
    {
        var sessions = (subject is null ? book.Sessions : book.SessionsOf(subject))
            .Where(period.Contains)
            .OrderBy(static session => session.Started)
            .ToList();
        var soundtrack = Soundtrack.Of(sessions, book.LeftOut);
        var inOrder = sessions
            .SelectMany(static session => session.Tabs)
            .Where(tab => !tab.IsQuiet && (book.LeftOut.Count == 0 || !book.LeftOut.Contains(SongNames.KeyOf(tab.Title, tab.Artist))))
            .ToList();
        var isShort = period.Stretch == Stretch.Day && inOrder.Count <= MostSongs;
        return new Recap
        {
            Period = period,
            Subject = subject,
            Sessions = sessions,
            Soundtrack = soundtrack,
            Total = StudyBook.Total(sessions),
            Tabs = isShort ? inOrder : [.. soundtrack.Songs.Take(MostSongs).Select(static song => song.ToTab())],
        };
    }

    /// <summary>Hours of each subject, the most first.</summary>
    public IReadOnlyList<(string Subject, TimeSpan Total)> BySubject =>
        [
            .. Sessions
                .GroupBy(static session => session.Subject, StringComparer.OrdinalIgnoreCase)
                .Select(static group => (group.Key, StudyBook.Total(group)))
                .OrderByDescending(static entry => entry.Item2),
        ];

    /// <summary>The large number: minutes, then hours and minutes, and from ten hours on whole hours.</summary>
    public static string NumberOf(TimeSpan total)
    {
        var minutes = (int)Math.Round(total.TotalMinutes, MidpointRounding.AwayFromZero);
        return minutes < 100 ? minutes.ToString(CultureInfo.InvariantCulture)
            : minutes < 600 && minutes % 60 > 0 ? $"{minutes / 60}h{minutes % 60:00}"
            : ((int)Math.Round(minutes / 60.0, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The words between the number and what it was for: "49 minutes of", "5h40 of", "23 hours of".</summary>
    public static string MeaningOf(TimeSpan total) =>
        (int)Math.Round(total.TotalMinutes, MidpointRounding.AwayFromZero) switch
        {
            1 => "minute of",
            < 100 => "minutes of",
            < 600 and var minutes when minutes % 60 > 0 => "of",
            _ => "hours of",
        };

    /// <summary>Hours of the last weeks, this one last, for a small chart.</summary>
    public static IReadOnlyList<TimeSpan> Weeks(StudyBook book, string? subject, DateOnly today, int count)
    {
        var monday = StudyDay.MondayOf(today);
        var weeks = new TimeSpan[count];
        foreach (var session in subject is null ? book.Sessions : book.SessionsOf(subject))
        {
            var back = (monday.DayNumber - StudyDay.MondayOf(session.Day).DayNumber) / 7;
            if (back >= 0 && back < count)
            {
                weeks[count - 1 - back] += session.Length;
            }
        }

        return weeks;
    }
}
