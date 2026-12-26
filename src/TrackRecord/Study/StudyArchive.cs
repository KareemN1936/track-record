using System.Text.Json.Serialization;

namespace TrackRecord.Study;

/// <summary>A song in the file. Every other place refers to it by its number.</summary>
internal sealed record StoredSong(string Title = "", string Artist = "", double Hue = 0, double Chroma = 0);

/// <summary>A session in the file.</summary>
internal sealed record StoredSession
{
    public DateTimeOffset Started { get; set; }

    public string? Subject { get; set; }

    public bool? IsAdded { get; set; }

    public string? Line { get; set; }

    /// <summary>Number of each song in the list of songs, or -1 for quiet.</summary>
    public IReadOnlyList<int>? Songs { get; set; }

    /// <summary>How long each of them was heard.</summary>
    public IReadOnlyList<double>? Seconds { get; set; }
}

/// <summary>
/// Everything about studying as it lies on the disk. The names of a song are written once, however often it was heard,
/// which makes the file about five times smaller than a plain list and still readable for people. The file of the
/// sessions, the small one for the desk, and every copy have this same form, so any of them can be brought back.
/// </summary>
internal sealed record StudyArchive
{
    private const int Current = 2;
    private const int Quiet = -1;

    public int Version { get; set; }

    public IReadOnlyList<Subject>? Subjects { get; set; }

    public string? Chosen { get; set; }

    public int? FocusMinutes { get; set; }

    public int? BreakMinutes { get; set; }

    public bool? Sound { get; set; }

    public IReadOnlyList<string>? LeftOut { get; set; }

    public IReadOnlyList<StoredSong>? Songs { get; set; }

    public IReadOnlyList<StoredSession>? Pages { get; set; }

    /// <summary>False for a file that has nothing to do with this app.</summary>
    [JsonIgnore]
    public bool IsStudyBook => Subjects is not null || Pages is not null;

    /// <summary>What can be changed on the desk. It is small, because it is written at every click.</summary>
    public static StudyArchive OfDesk(StudyBook book) =>
        new()
        {
            Version = Current,
            Subjects = book.Subjects,
            Chosen = book.Chosen,
            FocusMinutes = book.FocusMinutes,
            BreakMinutes = book.BreakMinutes,
            Sound = book.Sound,
            LeftOut = book.LeftOut,
        };

    public static StudyArchive Of(StudyBook book)
    {
        var songs = new List<StoredSong>();
        var numbers = new Dictionary<StoredSong, int>();
        var pages = new List<StoredSession>(book.Sessions.Count);
        foreach (var session in book.Sessions)
        {
            pages.Add(
                new StoredSession
                {
                    Started = session.Started,
                    Subject = session.Subject,
                    IsAdded = session.IsAdded ? true : null,
                    Line = session.Line,
                    Songs = [.. session.Tabs.Select(NumberOf)],
                    Seconds = [.. session.Tabs.Select(static tab => tab.Seconds)],
                }
            );
        }

        return OfDesk(book) with
        {
            Songs = songs,
            Pages = pages,
        };

        int NumberOf(StudyTab tab)
        {
            if (tab.IsQuiet)
            {
                return Quiet;
            }

            // Nobody can see a finer difference between two colours.
            var song = new StoredSong(tab.Title, tab.Artist, Math.Round(tab.Hue, 2), Math.Round(tab.Chroma, 3));
            if (!numbers.TryGetValue(song, out var number))
            {
                number = songs.Count;
                numbers.Add(song, number);
                songs.Add(song);
            }

            return number;
        }
    }

    /// <param name="desk">A newer state of the desk, if there is one.</param>
    public StudyBook ToBook(StudyArchive? desk = null)
    {
        var book = new StudyBook();
        desk ??= this;
        return new StudyBook
        {
            Subjects = desk.Subjects ?? Subjects ?? [],
            Chosen = desk.Chosen ?? string.Empty,
            FocusMinutes = desk.FocusMinutes ?? book.FocusMinutes,
            BreakMinutes = desk.BreakMinutes ?? book.BreakMinutes,
            Sound = desk.Sound ?? book.Sound,
            LeftOut = desk.LeftOut ?? [],
            Sessions = [.. (Pages ?? []).Where(static page => page is not null).Select(Read)],
        }.Checked();
    }

    private StudySession Read(StoredSession page) =>
        new()
        {
            Started = page.Started,
            Subject = page.Subject ?? string.Empty,
            IsAdded = page.IsAdded == true,
            Line = page.Line,
            Tabs =
            [
                .. (page.Seconds ?? []).Select(
                    (seconds, i) =>
                    {
                        // The time is what matters most, so it survives even if the name of its song is gone.
                        var number = page.Songs is { } numbers && i < numbers.Count ? numbers[i] : Quiet;
                        return Songs is { } songs && number >= 0 && number < songs.Count && songs[number] is { } song
                            ? new StudyTab(song.Title, song.Artist, song.Hue, song.Chroma, seconds)
                            : new StudyTab(Seconds: seconds);
                    }
                ),
            ],
        };
}
