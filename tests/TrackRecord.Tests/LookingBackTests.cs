using TrackRecord.Media;
using TrackRecord.Study;

namespace TrackRecord.Tests;

public sealed class LookingBackTests
{
    private static readonly DateTimeOffset Tuesday = new(2026, 12, 8, 21, 10, 0, TimeSpan.FromHours(1));

    private static StudySession Session(
        DateTimeOffset started,
        string subject,
        params (string Title, string Artist, double Minutes)[] songs
    ) =>
        new()
        {
            Started = started,
            Subject = subject,
            Tabs = [.. songs.Select(song => new StudyTab(song.Title, song.Artist, 1, 0.1, song.Minutes * 60))],
        };

    [Theory]
    [InlineData("2026-12-08T23:50:00+01:00", "2026-12-08")]
    [InlineData("2026-12-09T00:40:00+01:00", "2026-12-08")]
    [InlineData("2026-12-09T03:59:59+01:00", "2026-12-08")]
    [InlineData("2026-12-09T04:00:00+01:00", "2026-12-09")]
    [InlineData("2026-12-09T00:40:00-08:00", "2026-12-08")]
    [InlineData("0001-01-01T00:00:00+00:00", "0001-01-01")]
    public void ANightBelongsToTheDayBefore(string moment, string day) =>
        Assert.Equal(DateOnly.Parse(day), StudyDay.Of(DateTimeOffset.Parse(moment)));

    [Fact]
    public void AWeekEndsOnSundayNight()
    {
        var sunday = new DateTimeOffset(2026, 12, 13, 23, 50, 0, TimeSpan.Zero);
        var book = new StudyBook
        {
            Sessions = [Session(sunday, "Maths", ("A", "B", 25)), Session(sunday.AddMinutes(50), "Maths", ("A", "B", 25))],
        };
        Assert.Equal(50, book.ThisWeek(sunday).TotalMinutes);
        Assert.Equal(0, book.ThisWeek(sunday.AddHours(8)).TotalMinutes);
        Assert.Equal(0, book.ThisWeek(sunday, "Art").TotalMinutes);
    }

    [Theory]
    [InlineData(Stretch.Day, "Tuesday 8 December", 1)]
    [InlineData(Stretch.Week, "7 to 13 December", 7)]
    [InlineData(Stretch.Month, "December 2026", 31)]
    public void APeriodKnowsItsNameAndDays(Stretch stretch, string name, int days)
    {
        var period = new Period(stretch, new DateOnly(2026, 12, 8));
        Assert.Equal((name, days), (period.Name, period.End.DayNumber - period.First.DayNumber));
        Assert.True(period.Contains(period.First) && !period.Contains(period.End));
        Assert.Equal("28 December to 3 January", new Period(Stretch.Week, new DateOnly(2027, 1, 1)).Name);
        Assert.True(new Period(Stretch.All, default).Contains(new DateOnly(2026, 1, 1)));
    }

    [Theory]
    [InlineData("Salt (Remastered 2011)", "Salt")]
    [InlineData("Salt - 2011 Remaster", "Salt")]
    [InlineData("Salt - Remastered", "Salt")]
    [InlineData("Salt (feat. June Harlow)", "Salt")]
    [InlineData("Salt - Single Version", "Salt")]
    [InlineData("Salt [Official Music Video]", "Salt")]
    [InlineData("Salt (Official Video)", "Salt")]
    [InlineData("Salt (Live)", "Salt (Live)")]
    [InlineData("Salt - Acoustic", "Salt - Acoustic")]
    [InlineData("Salt (Night Remix)", "Salt (Night Remix)")]
    [InlineData("Remastered", "Remastered")]
    [InlineData("Left - Right", "Left - Right")]
    [InlineData("(feat. nobody)", "(feat. nobody)")]
    public void OnlyNotesAboutTheReleaseAreLeftOut(string title, string clean) => Assert.Equal(clean, SongNames.Clean(title));

    [Theory]
    [InlineData("Ana Merle feat. June Harlow", "Ana Merle")]
    [InlineData("Ana Merle ft. June Harlow", "Ana Merle")]
    [InlineData("Simon & Garfunkel", "Simon & Garfunkel")]
    [InlineData("Earth, Wind & Fire", "Earth, Wind & Fire")]
    [InlineData("Ana Merle - Topic", "Ana Merle")]
    [InlineData("Various Artists", "")]
    [InlineData("Daft", "Daft")]
    [InlineData("", "")]
    public void AGuestIsNotTheArtist(string artist, string main) => Assert.Equal(main, SongNames.MainArtist(artist));

    [Fact]
    public void ASongThatComesBackBeatsOneNightOnRepeat()
    {
        var track = Soundtrack.Of([
            Session(Tuesday, "Maths", ("Loop", "Band", 90), ("Salt", "Ana Merle", 4)),
            Session(Tuesday.AddDays(1), "Maths", ("Salt - Remastered", "Ana Merle", 3), ("Salt", "Ana Merle", 2), ("Scrap", "Band", 0.4)),
            Session(Tuesday.AddDays(2), "Art", ("salt", "Ana Merle feat. Guest", 5), ("Porch", "Ana Merle", 20)),
        ]);

        Assert.Equal(["Salt", "Loop", "Porch"], track.Songs.Select(song => song.Title));
        Assert.Equal((3, 14 * 60), (track.Songs[0].Sessions, track.Songs[0].Seconds));
        Assert.Equal(["Band", "Ana Merle"], track.Artists.Select(artist => artist.Name));
        Assert.Equal(3, track.Artists[1].Sessions);

        // 90 minutes in one evening is not a companion yet; three evenings are.
        Assert.Equal("Ana Merle", track.Companion?.Name);
    }

    [Fact]
    public void ALectureCanBeLeftOut()
    {
        StudySession[] sessions = [Session(Tuesday, "Maths", ("Lecture 4", "Professor", 60), ("Salt", "Ana Merle", 4))];
        var track = Soundtrack.Of(sessions, [SongNames.KeyOf("Lecture 4", "Professor")]);
        Assert.Equal(["Salt"], track.Songs.Select(song => song.Title));
        Assert.Equal(["Ana Merle"], track.Artists.Select(artist => artist.Name));
        Assert.Equal(64, sessions[0].Minutes);
        Assert.Empty(Soundtrack.Of([]).Songs);
    }

    [Theory]
    [InlineData(0, 0, 5)]
    [InlineData(299, 0, 5)]
    [InlineData(299.6, 5, 10)]
    [InlineData(1500, 25, 50)]
    [InlineData(5999, 50, 100)]
    [InlineData(6000, 100, 150)]
    [InlineData(16000, 250, 300)]
    public void HoursLeaveMarks(double minutes, int reached, int next)
    {
        var total = TimeSpan.FromMinutes(minutes);
        Assert.Equal((reached, next), (HourMarks.Reached(total), HourMarks.After(total)));
    }

    [Fact]
    public void APageOnlySpeaksWhenThereIsSomethingToSay()
    {
        var usual = Enumerable
            .Range(0, 4)
            .Select(day => Session(Tuesday.AddDays(day), "Maths", ("Salt", "Ana Merle", 25), ("Loop", "Band", 25)))
            .ToList();
        var book = new StudyBook { Sessions = usual };
        Assert.Null(PageLine.Of(book, usual[0]));
        Assert.Null(PageLine.Of(book, usual[3]));

        Assert.Equal("In 5 sessions now: Salt.", Line(("Salt", "Ana Merle", 25), ("Else", "Band", 9)));
        Assert.Equal("First session with Newcomer.", Line(("Else", "Newcomer", 25), ("Other", "Band", 9)));
        Assert.Equal("Your longest Maths session.", Line(("Else", "Band", 40), ("Other", "Band", 40)));
        Assert.Equal("One song all the way: Porch.", Line(("Porch", "Band", 50)));
        Assert.Null(Line(("Porch", "Band", 10), ("Else", "Band", 10)));

        string? Line(params (string, string, double)[] songs) => PageLine.Of(book, Session(Tuesday.AddDays(9), "Maths", songs));
    }

    [Fact]
    public void AMarkIsNamedOnceAndTheSameSentenceNeverTwiceInARow()
    {
        var sessions = Enumerable
            .Range(0, 8)
            .Select(day => Session(Tuesday.AddDays(day), "Maths", ($"Song {day}", $"Artist {day}", 50)))
            .ToList();
        var book = new StudyBook { Sessions = sessions };
        for (var i = 0; i < sessions.Count; i++)
        {
            sessions[i] = sessions[i] with { Line = PageLine.Of(book, sessions[i]) };
            book = book.Replace(sessions[i]);
        }

        var lines = sessions.Select(session => session.Line).ToList();

        // The sixth fifty minutes complete five hours.
        Assert.Equal("5 hours of Maths.", lines[5]);
        Assert.Equal(5, PageLine.MarkOf(book, sessions[5]));
        Assert.Equal(0, PageLine.MarkOf(book, sessions[6]));
        Assert.All(Enumerable.Range(4, 4), i => Assert.NotEqual(Start(lines[i - 1]), Start(lines[i]) ?? "nothing"));

        static string? Start(string? line) => line is null ? null : string.Join(' ', line.Split(' ').Take(2));
    }

    [Fact]
    public void ASongCanBeTakenOffAndItsMinutesStay()
    {
        var session = Session(Tuesday, "Maths", ("A", "X", 4), ("Guilty", "Y", 3), ("B", "X", 5), ("Guilty", "Y", 3));
        var tabs = StudyEdits.TakeOff(session.Tabs, session.Tabs[1]);
        Assert.Equal(["A", "", "B", ""], tabs.Select(tab => tab.Title));
        Assert.Equal(15 * 60, tabs.Sum(tab => tab.Seconds));
    }

    [Theory]
    [InlineData(5, 10, 3)]
    [InlineData(12, 3, 1)]
    [InlineData(99, 0, 0)]
    public void TimeCanBeTakenOffTheEnd(int by, int left, int tabs)
    {
        var session = Session(Tuesday, "Maths", ("A", "X", 4), ("B", "Y", 3), ("C", "X", 8));
        var kept = StudyEdits.Shorten(session.Tabs, TimeSpan.FromMinutes(by));
        Assert.Equal((left * 60, tabs), ((int)kept.Sum(tab => tab.Seconds), kept.Count));
    }

    [Fact]
    public void ABookThatIsPutAwayKeepsEverything()
    {
        var book = new StudyBook().WithSubject("Maths").WithSubject("Art").With(Session(Tuesday, "Maths", ("A", "X", 25))) with
        {
            Chosen = "Maths",
        };
        var away = book.PutAway("Maths");
        Assert.Equal(["Art"], away.OnDesk.Select(subject => subject.Name));
        Assert.Equal("Art", away.Chosen);
        Assert.Single(away.SessionsOf("Maths"));
        Assert.Equal("Maths", away.Checked().WithSubject("maths").Chosen);
        Assert.Equal(["Maths", "Art"], away.WithSubject("maths").OnDesk.Select(subject => subject.Name));

        // The colour is free for a new book, because the two do not stand side by side.
        Assert.Equal(0, away.WithSubject("Physics").Subjects[^1].Colour);
    }

    [Fact]
    public void CorrectingASessionReplacesIt()
    {
        var session = Session(Tuesday, "Maths", ("A", "X", 25));
        var book = new StudyBook().With(session).With(Session(Tuesday.AddHours(2), "Art", ("A", "X", 25)));
        var moved = book.Replace(session with { Subject = "Art" });
        Assert.Equal((0, 2), (moved.SessionsOf("Maths").Count(), moved.SessionsOf("Art").Count()));
        Assert.Single(book.Replace(session with { Tabs = StudyEdits.Shorten(session.Tabs, TimeSpan.FromMinutes(25)) }).Sessions);
    }

    [Fact]
    public void SongsHeardBeforeTheSessionCanStillBeCounted()
    {
        var time = new ManualTime();
        var lately = new Lately(time);
        lately.Hear("A", "X", true);
        lately.Colour(2, 0.2);
        time.Advance(TimeSpan.FromMinutes(10));
        lately.Hear("A", "X", false);
        time.Advance(TimeSpan.FromMinutes(5));
        lately.Hear("B", "Y", true);
        time.Advance(TimeSpan.FromMinutes(20));

        var tabs = lately.Take(TimeSpan.FromMinutes(50));
        Assert.Equal([("", 15.0), ("A", 10), ("", 5), ("B", 20)], tabs.Select(tab => (tab.Title, Math.Round(tab.Seconds / 60, 2))));
        Assert.Equal(2, tabs[1].Hue);
        Assert.Equal(
            [("A", 5.0), ("", 5), ("B", 20)],
            lately.Take(TimeSpan.FromMinutes(30)).Select(tab => (tab.Title, Math.Round(tab.Seconds / 60, 2)))
        );

        lately.Forget();
        time.Advance(TimeSpan.FromMinutes(3));
        Assert.Equal(
            [("", 22.0), ("B", 3)],
            lately.Take(TimeSpan.FromMinutes(25)).Select(tab => (tab.Title, Math.Round(tab.Seconds / 60, 2)))
        );
        time.Advance(TimeSpan.FromHours(9));
        Assert.Equal("", Assert.Single(lately.Take(TimeSpan.FromMinutes(25))).Title);
    }

    [Theory]
    [InlineData("Advertisement", "Someone", "", false, true)]
    [InlineData("\u2014", "", "", true, true)]
    [InlineData("Buy this", "", "", true, true)]
    [InlineData("A video", "", "", false, false)]
    [InlineData("Salt", "Ana Merle", "", true, false)]
    [InlineData("Listen without ads", "Spotify", "", true, true)]
    public void AdvertsAreRecognised(string title, string artist, string album, bool isSpotify, bool isAdvert) =>
        Assert.Equal(isAdvert, new Track(title, artist, album, TimeSpan.FromSeconds(30)) { IsFromSpotify = isSpotify }.IsAdvert);

    [Fact]
    public void ASemesterIsSmallOnTheDisk() =>
        InFolder(folder =>
        {
            var random = new Random(5);
            var sessions = Enumerable
                .Range(0, 500)
                .Select(i =>
                    Session(
                        Tuesday.AddHours(6 * i),
                        "Organic chemistry",
                        [
                            .. Enumerable
                                .Range(0, 12)
                                .Select(_ => random.Next(300))
                                .Select(song => ($"A song with a name {song}", $"Artist {song % 40}", 3 + random.NextDouble())),
                        ]
                    )
                )
                .ToList();
            var book = new StudyBook { Sessions = sessions }.WithSubject("Organic chemistry");
            var store = new StudyStore(folder);
            store.Change(book);

            var size = new FileInfo(Path.Combine(folder, "pages.json")).Length;
            Assert.InRange(size, 1, 500 * 420);
            var again = new StudyStore(folder).Book;
            Assert.Equal(500, again.Sessions.Count);
            Assert.Equal(sessions[77].Tabs, again.Sessions[77].Tabs);
            Assert.Equal(sessions[77].Started.Offset, again.Sessions[77].Started.Offset);

            // Turning the wheel on the desk must not write months of sessions again.
            var written = File.GetLastWriteTimeUtc(Path.Combine(folder, "pages.json"));
            store.Change(store.Book with { FocusMinutes = 90 });
            Assert.Equal(written, File.GetLastWriteTimeUtc(Path.Combine(folder, "pages.json")));
            Assert.Equal(90, new StudyStore(folder).Book.FocusMinutes);
        });

    [Fact]
    public void ADamagedFileIsReplacedByTheNewestCopy() =>
        InFolder(folder =>
        {
            var path = Path.Combine(folder, "pages.json");
            new StudyStore(folder).Change(new StudyBook().WithSubject("Maths").With(Session(Tuesday, "Maths", ("A", "X", 25))));
            File.WriteAllText(path, "{\"pages\":[{\"seconds\":\"oops\"");
            var store = new StudyStore(folder);
            Assert.Single(store.Book.Sessions);
            Assert.StartsWith("Your sessions could not be read. This is the copy of ", store.Trouble);
            Assert.True(File.Exists(path + ".damaged"));
            Assert.Null(new StudyStore(folder).Trouble);

            // Without any copy there is nothing to show, but the user is told, and both damaged files are kept.
            Directory.Delete(Path.Combine(folder, "copies"), recursive: true);
            File.WriteAllText(path, "worse");
            store = new StudyStore(folder);
            Assert.Empty(store.Book.Sessions);
            Assert.Equal(["Maths"], store.Book.Subjects.Select(subject => subject.Name));
            Assert.NotNull(store.Trouble);
            Assert.True(File.Exists(path + ".damaged") && File.Exists(path + ".damaged2"));
        });

    [Fact]
    public void AWeekOfCopiesIsKept() =>
        InFolder(folder =>
        {
            var time = new ManualTime();
            var store = new StudyStore(folder, time) { CopyTo = Path.Combine(folder, "documents", "copy.json") };
            for (var day = 0; day < 12; day++)
            {
                store.Keep(Session(Tuesday.AddDays(day), "Maths", ("A", "X", 25)));
                time.Advance(TimeSpan.FromDays(1));
            }

            Assert.Equal(7, Directory.GetFiles(Path.Combine(folder, "copies")).Length);
            Assert.Equal(12, new StudyStore(Empty(folder)).BringBack(store.CopyTo));
        });

    [Fact]
    public void ACopyBringsBackWhatIsMissingAndChangesNothingElse() =>
        InFolder(folder =>
        {
            var first = Session(Tuesday, "Maths", ("A", "X", 25));
            var second = Session(Tuesday.AddDays(1), "Art", ("B", "Y", 50));
            var copy = Path.Combine(folder, "copy.json");
            var store = new StudyStore(folder);
            store.Change(
                new StudyBook { FocusMinutes = 50 }
                    .With(first)
                    .With(second)
            );
            Assert.True(store.SaveCopy(copy));

            store.Change(
                (store.Book with { FocusMinutes = 90 }).Without(second).Replace(first with { Subject = "Physics" }).WithSubject("Physics")
            );
            Assert.Equal(1, store.BringBack(copy));
            Assert.Equal(["Physics", "Art"], store.Book.Sessions.Select(session => session.Subject));
            Assert.Equal((90, "Physics"), (store.Book.FocusMinutes, store.Book.Chosen));
            Assert.Equal(0, store.BringBack(copy));

            File.WriteAllText(copy, "{\"theme\":\"ink\"}");
            Assert.Null(store.BringBack(copy));
            Assert.Null(store.BringBack(Path.Combine(folder, "missing.json")));
            Assert.Equal(2, new StudyStore(folder).Book.Sessions.Count);
        });

    [Fact]
    public void AStretchOfMoreThanADayStays() =>
        InFolder(folder =>
        {
            // It used to take the whole session with it.
            new StudyStore(folder).Change(new StudyBook().With(Session(Tuesday, "Maths", ("A", "X", 1500), ("", "", 1))));
            var session = Assert.Single(new StudyStore(folder).Book.Sessions);
            Assert.Equal((90060, Tuesday), (session.Length.TotalSeconds, session.Started));
        });

    private static string Empty(string folder) => Directory.CreateDirectory(Path.Combine(folder, "empty")).FullName;

    private static void InFolder(Action<string> test)
    {
        var folder = Directory.CreateTempSubdirectory("track-record").FullName;
        try
        {
            test(folder);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
