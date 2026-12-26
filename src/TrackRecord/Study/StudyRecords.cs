using System.Text.Json.Serialization;

namespace TrackRecord.Study;

/// <summary>One song of a study session, or a stretch of quiet when the title is empty.</summary>
/// <param name="Title">Name of the song.</param>
/// <param name="Artist">Who made it.</param>
/// <param name="Hue">The colour a person would name for its cover, as an angle in OKLCH.</param>
/// <param name="Chroma">How colourful the cover is; 0 is grey.</param>
/// <param name="Seconds">How long it was heard in this session.</param>
public sealed record StudyTab(string Title = "", string Artist = "", double Hue = 0, double Chroma = 0, double Seconds = 0)
{
    [JsonIgnore]
    public bool IsQuiet => Title.Length == 0;

    public bool IsSameSong(StudyTab other) => Title == other.Title && Artist == other.Artist;
}

/// <summary>Something the user studies. Its book on the desk keeps its colour, whatever happens to the others.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Colour">Which of the colours for books it has.</param>
/// <param name="IsAway">The semester is over: the book is off the desk, and everything in it is kept.</param>
public sealed record Subject(string Name = "", int Colour = 0, bool IsAway = false);

/// <summary>A session as it is kept: what it was for, when, and the songs that went with it.</summary>
public sealed record StudySession
{
    public DateTimeOffset Started { get; set; }

    public string Subject { get; set; } = string.Empty;

    public IReadOnlyList<StudyTab> Tabs { get; set; } = [];

    /// <summary>The user forgot the timer and added this afterwards.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsAdded { get; set; }

    /// <summary>The one true sentence that was on its page, or null. Kept, because it was true on that day.</summary>
    public string? Line { get; set; }

    /// <summary>The day it counts for. It is never split, however late it got.</summary>
    [JsonIgnore]
    public DateOnly Day => StudyDay.Of(Started);

    [JsonIgnore]
    public TimeSpan Length => TimeSpan.FromSeconds(Tabs.Sum(static tab => tab.Seconds));

    /// <summary>Whole minutes, the way a person would say it.</summary>
    [JsonIgnore]
    public int Minutes => (int)Math.Round(Length.TotalMinutes, MidpointRounding.AwayFromZero);
}

/// <summary>Everything the study side of the app remembers. Read from a file, so every value is checked.</summary>
public sealed record StudyBook
{
    public const int LongestFocus = 180;
    public const int LongestBreak = 60;
    public const int LongestName = 40;

    /// <summary>More than anyone can study without a break. Only a damaged or edited file has more.</summary>
    private const double MostSeconds = 7 * 86400;

    public IReadOnlyList<Subject> Subjects { get; set; } = [];

    /// <summary>Name of the subject chosen last. Empty is studying without a subject.</summary>
    public string Chosen { get; set; } = string.Empty;

    /// <summary>Minutes of the next session; 0 counts up without an end.</summary>
    public int FocusMinutes { get; set; } = 25;

    public int BreakMinutes { get; set; } = 5;

    /// <summary>Plays two soft notes when a session or a break is over.</summary>
    public bool Sound { get; set; } = true;

    /// <summary>Songs that do not belong in a soundtrack, such as a lecture, by <see cref="SongNames.KeyOf"/>.</summary>
    public IReadOnlyList<string> LeftOut { get; set; } = [];

    public IReadOnlyList<StudySession> Sessions { get; set; } = [];

    /// <summary>The books that stand on the desk.</summary>
    [JsonIgnore]
    public IEnumerable<Subject> OnDesk => Subjects.Where(static subject => !subject.IsAway);

    private static readonly string[] Places =
    [
        "First",
        "Second",
        "Third",
        "Fourth",
        "Fifth",
        "Sixth",
        "Seventh",
        "Eighth",
        "Ninth",
        "Tenth",
    ];

    public StudyBook Checked()
    {
        var subjects = (Subjects ?? [])
            .Where(static subject => subject is not null)
            .Select(static subject => subject with { Name = Clean(subject.Name), Colour = Math.Max(0, subject.Colour) })
            .Where(static subject => subject.Name.Length > 0)
            .DistinctBy(static subject => subject.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var chosen = Clean(Chosen);
        var book = this with
        {
            Subjects = subjects,
            Chosen = subjects.Find(subject => IsSame(subject.Name, chosen) && !subject.IsAway)?.Name ?? string.Empty,
            FocusMinutes = Math.Clamp(FocusMinutes, 0, LongestFocus),
            BreakMinutes = Math.Clamp(BreakMinutes, 1, LongestBreak),
            LeftOut = [.. (LeftOut ?? []).Where(static key => !string.IsNullOrEmpty(key)).Distinct()],
            Sessions =
            [
                .. (Sessions ?? [])
                    .Where(IsWhole)
                    .Select(static session => session with { Subject = Clean(session.Subject), Tabs = Shortened(session.Tabs) }),
            ],
        };

        // A session without a book could never be found again.
        return book.WithSubjectsOf(book.Sessions);
    }

    private StudyBook WithSubjectsOf(IEnumerable<StudySession> sessions) =>
        WithAll(sessions.Select(static session => session.Subject).Distinct().Select(static name => new Subject(name)));

    private StudyBook WithAll(IEnumerable<Subject> subjects) =>
        subjects.Aggregate(this, static (book, subject) =>
            subject.Name.Length == 0 || book.Subjects.Any(known => IsSame(known.Name, subject.Name))
                ? book
                : book with
                {
                    Subjects = [.. book.Subjects, subject with { Colour = book.FreeColour(subject.Colour) }],
                }
        );

    public static string Clean(string? name)
    {
        var text = string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= LongestName ? text : text[..LongestName].TrimEnd();
    }

    public IEnumerable<StudySession> SessionsOf(string subject) => Sessions.Where(session => IsSame(session.Subject, subject));

    /// <summary>Adds the session, or replaces it if it was saved before and went on. Misclicks are not kept.</summary>
    public StudyBook With(StudySession session)
    {
        var others = Sessions.Where(kept => kept.Started != session.Started);
        if (session.Length < StudyTimer.ShortestSession)
        {
            return this with { Sessions = [.. others] };
        }

        // The subject may have been removed while the session ran. Without a book, nobody would find it again.
        return (WithSubject(session.Subject) with { Chosen = Chosen }) with
        {
            Sessions = [.. others, session],
        };
    }

    /// <summary>
    /// Joins this book with a newer one. Nothing in either of them is lost; where both know a session, the newer one is right.
    /// </summary>
    public StudyBook With(StudyBook newer)
    {
        var book = WithAll(newer.Subjects).WithSubjectsOf(newer.Sessions);
        var sessions = Sessions
            .Concat(newer.Sessions.Where(static session => session.Length >= StudyTimer.ShortestSession))
            .ToLookup(static session => session.Started);
        return book with
        {
            Chosen = newer.Chosen.Length > 0 ? newer.Chosen : Chosen,
            LeftOut = [.. LeftOut.Union(newer.LeftOut)],
            Sessions = [.. sessions.Select(static same => same.Last()).OrderBy(static session => session.Started)],
        };
    }

    /// <summary>Adds what an older book has and this one has not. What both know stays as it is here.</summary>
    public StudyBook Adding(StudyBook older) =>
        older.With(this) with
        {
            Subjects = WithAll(older.Subjects).WithSubjectsOf(older.Sessions).Subjects,
            Chosen = Chosen,
            FocusMinutes = FocusMinutes,
            BreakMinutes = BreakMinutes,
            Sound = Sound,
        };

    public StudyBook Without(StudySession session) => this with { Sessions = [.. Sessions.Where(kept => kept.Started != session.Started)] };

    /// <summary>Chooses the subject, adding it first if it is new.</summary>
    public StudyBook WithSubject(string name)
    {
        name = Clean(name);
        if (name.Length == 0)
        {
            return this;
        }

        if (Subjects.FirstOrDefault(subject => IsSame(subject.Name, name)) is { } known)
        {
            return PutAway(known.Name, isAway: false) with { Chosen = known.Name };
        }

        return this with
        {
            Subjects = [.. Subjects, new Subject(name, FreeColour(0))],
            Chosen = name,
        };
    }

    /// <summary>Takes a book off the desk without losing anything in it, or puts it back.</summary>
    public StudyBook PutAway(string name, bool isAway = true)
    {
        var book = this with
        {
            Subjects = [.. Subjects.Select(subject => IsSame(subject.Name, name) ? subject with { IsAway = isAway } : subject)],
        };
        return isAway && IsSame(Chosen, name) ? book with { Chosen = book.OnDesk.LastOrDefault()?.Name ?? string.Empty } : book;
    }

    /// <summary>The first colour from here on that no other book on the desk has.</summary>
    private int FreeColour(int colour)
    {
        while (OnDesk.Any(subject => subject.Colour == colour))
        {
            colour++;
        }

        return colour;
    }

    /// <summary>Puts a session right that was already kept.</summary>
    public StudyBook Replace(StudySession session) =>
        session.Length < StudyTimer.ShortestSession
            ? Without(session)
            : this with
            {
                Sessions = [.. Sessions.Select(kept => kept.Started == session.Started ? session : kept)],
            };

    public StudyBook Rename(string old, string name)
    {
        name = Clean(name);
        if (name.Length == 0 || (!IsSame(old, name) && Subjects.Any(subject => IsSame(subject.Name, name))))
        {
            return this;
        }

        return this with
        {
            Subjects = [.. Subjects.Select(subject => IsSame(subject.Name, old) ? subject with { Name = name } : subject)],
            Chosen = IsSame(Chosen, old) ? name : Chosen,
            Sessions =
            [
                .. Sessions.Select(session =>
                    IsSame(session.Subject, old)
                        ? session with
                        {
                            Subject = name,
                            Line = session.Line is { } line ? PageLine.Rename(line, old, name) : null,
                        }
                        : session
                ),
            ],
        };
    }

    /// <summary>Removes the subject and everything studied for it.</summary>
    public StudyBook Without(string subject) =>
        this with
        {
            Subjects = [.. Subjects.Where(known => !IsSame(known.Name, subject))],
            Chosen = IsSame(Chosen, subject) ? string.Empty : Chosen,
            Sessions = [.. Sessions.Where(session => !IsSame(session.Subject, subject))],
        };

    private static bool IsSame(string first, string second) => first.Equals(second, StringComparison.OrdinalIgnoreCase);

    private static bool IsWhole(StudySession? session) =>
        session?.Tabs is { Count: > 0 } tabs
        && tabs.All(static tab =>
            tab is { Title: not null, Artist: not null, Seconds: >= 0 } && double.IsFinite(tab.Hue) && double.IsFinite(tab.Chroma)
        );

    private static IReadOnlyList<StudyTab> Shortened(IReadOnlyList<StudyTab> tabs) =>
        tabs.Any(static tab => tab.Seconds > MostSeconds)
            ? [.. tabs.Select(static tab => tab with { Seconds = Math.Min(tab.Seconds, MostSeconds) })]
            : tabs;

    /// <summary>A few words that put a session in its place among the others, for example "13 songs. Third session this week."</summary>
    public string NoteOn(StudySession session)
    {
        if (session.IsAdded)
        {
            return "Added afterwards.";
        }

        var songs = session.Tabs.Where(static tab => !tab.IsQuiet).DistinctBy(static tab => (tab.Title, tab.Artist)).Count();
        var week = new Period(Stretch.Week, session.Day);
        var before = Sessions.Count(other => other.Started < session.Started && week.Contains(other));
        var heard =
            songs == 0 ? "No music at all."
            : songs == 1 ? "1 song."
            : $"{songs} songs.";
        return before < Places.Length ? $"{heard} {Places[before]} session this week." : $"{heard} Session {before + 1} this week.";
    }

    public IEnumerable<StudySession> In(Period period) => Sessions.Where(period.Contains);

    /// <summary>Time studied since Monday, for one subject or for all.</summary>
    public TimeSpan ThisWeek(DateTimeOffset now, string? subject = null)
    {
        var week = new Period(Stretch.Week, StudyDay.Of(now));
        return Total((subject is null ? Sessions : SessionsOf(subject)).Where(week.Contains));
    }

    public static TimeSpan Total(IEnumerable<StudySession> sessions) =>
        TimeSpan.FromSeconds(sessions.Sum(static session => session.Length.TotalSeconds));

    /// <summary>The sessions of each day of this week, Monday first.</summary>
    public IReadOnlyList<IReadOnlyList<StudySession>> DaysOfWeek(DateTimeOffset now)
    {
        var monday = StudyDay.MondayOf(StudyDay.Of(now));
        var week = In(new Period(Stretch.Week, monday)).ToLookup(static session => session.Day);
        return [.. Enumerable.Range(0, 7).Select(day => week[monday.AddDays(day)].ToList())];
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
)]
[JsonSerializable(typeof(StudyArchive))]
[JsonSerializable(typeof(StudySession))]
internal sealed partial class StudyJson : JsonSerializerContext;
