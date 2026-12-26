using TrackRecord.Settings;
using TrackRecord.Study;

namespace TrackRecord.Tests;

public sealed class StudyTimerTests
{
    private readonly ManualTime _time = new();
    private readonly StudyTimer _timer;

    public StudyTimerTests() => _timer = new StudyTimer(_time);

    /// <summary>Lets time pass the way the app does: it looks at every change and at least once a minute.</summary>
    private void Pass(double seconds, double songLeft = 0)
    {
        for (var left = seconds; left > 0; left -= 30)
        {
            _time.Advance(TimeSpan.FromSeconds(Math.Min(30, left)));
            _timer.Check(TimeSpan.FromSeconds(songLeft));
        }
    }

    private void Play(string title) => _timer.Hear(title, "Someone", isPlaying: true);

    [Fact]
    public void EverySongLeavesATabAsLongAsItWasHeard()
    {
        Play("One");
        _timer.Start("Maths", TimeSpan.FromMinutes(25));
        Pass(180);
        Play("Two");
        _timer.Colour(1.5, 0.1);
        Pass(240);

        Assert.Equal(["One", "Two"], _timer.Tabs.Select(tab => tab.Title));
        Assert.Equal([180, 240], _timer.Tabs.Select(tab => Math.Round(tab.Seconds)));
        Assert.Equal(1.5, _timer.Tabs[1].Hue);
        Assert.Equal(TimeSpan.FromSeconds(420), _timer.Elapsed);
    }

    [Fact]
    public void SkippedSongsAndShortSilencesLeaveNoTabButKeepTheirTime()
    {
        Play("One");
        _timer.Start("", null);
        Pass(100);
        Play("Skipped");
        Pass(5);
        Play("Two");
        Pass(60);
        _timer.Hear("Two", "Someone", isPlaying: false);
        Pass(12);
        Play("Two");
        Pass(60);

        Assert.Equal(["One", "Two"], _timer.Tabs.Select(tab => tab.Title));
        Assert.Equal(237, Math.Round(_timer.Tabs.Sum(tab => tab.Seconds)));
        Assert.Equal(237, Math.Round(_timer.Elapsed.TotalSeconds));
    }

    [Fact]
    public void StudyingWithoutMusicCountsToo()
    {
        _timer.Start("Maths", TimeSpan.FromMinutes(10));
        Pass(599);
        Assert.Equal(StudyPhase.Focus, _timer.Phase);
        Pass(2);

        Assert.Equal(StudyPhase.Done, _timer.Phase);
        Assert.True(Assert.Single(_timer.Session.Tabs).IsQuiet);
        Assert.Equal(10, _timer.Session.Minutes);
    }

    [Fact]
    public void TheLastSongMayFinish()
    {
        Play("One");
        _timer.Start("Maths", TimeSpan.FromMinutes(1));
        Pass(60, songLeft: 90);
        Assert.Equal(StudyPhase.LastSong, _timer.Phase);
        Pass(30);
        Assert.Equal(StudyPhase.LastSong, _timer.Phase);
        Play("Two");

        Assert.Equal(StudyPhase.Done, _timer.Phase);
        Assert.Equal("One", Assert.Single(_timer.Session.Tabs).Title);
        Assert.Equal(90, _timer.Session.Tabs[0].Seconds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3000)]
    public void WithoutASensibleSongEndTheTimeEndsTheSession(double songLeft)
    {
        Play("Mix");
        _timer.Start("Maths", TimeSpan.FromMinutes(1));
        Pass(60, songLeft);
        Assert.Equal(StudyPhase.Done, _timer.Phase);
    }

    [Fact]
    public void AStuckLastSongEndsAnyway()
    {
        Play("One");
        _timer.Start("Maths", TimeSpan.FromMinutes(1));
        Pass(60, songLeft: 100);
        Pass(120, songLeft: 100);
        Assert.Equal(StudyPhase.Done, _timer.Phase);
    }

    [Fact]
    public void PausingStopsTheClockAndGoingOnContinuesIt()
    {
        _timer.Start("Maths", null);
        Pass(60);
        _timer.Pause();
        Pass(600);
        Assert.Equal(60, _timer.Elapsed.TotalSeconds);
        _timer.Resume();
        Pass(60);
        Assert.Equal(120, _timer.Elapsed.TotalSeconds);
    }

    [Fact]
    public void SleepIsNotStudying()
    {
        _timer.Start("Maths", TimeSpan.FromMinutes(50));
        Pass(60);
        _time.Advance(TimeSpan.FromHours(8));
        _timer.Check(default);

        Assert.Equal(StudyPhase.Paused, _timer.Phase);
        Assert.Equal(60, _timer.Elapsed.TotalSeconds);
    }

    [Theory]
    [InlineData("song", StudyPhase.Paused)]
    [InlineData("pause", StudyPhase.Paused)]
    [InlineData("finish", StudyPhase.Done)]
    [InlineData("shutdown", StudyPhase.Focus)]
    public void SleepIsNotCountedWhateverComesFirstAfterIt(string first, StudyPhase phase)
    {
        Play("One");
        _timer.Start("Maths", TimeSpan.FromMinutes(50));
        Pass(60);
        _time.Advance(TimeSpan.FromHours(8));
        switch (first)
        {
            case "song":
                Play("Two");
                break;
            case "pause":
                _timer.Pause();
                break;
            case "finish":
                _timer.Finish();
                break;
        }

        Assert.Equal(phase, _timer.Phase);
        Assert.Equal(60, _timer.Session.Length.TotalSeconds);
        Assert.Equal("One", Assert.Single(_timer.Session.Tabs).Title);
    }

    [Fact]
    public void KeepGoingCountsUpInTheSameSession()
    {
        _timer.Start("Maths", TimeSpan.FromMinutes(2));
        Pass(120);
        var first = _timer.Session;
        _timer.KeepGoing();
        Pass(300);
        Assert.Equal(StudyPhase.Focus, _timer.Phase);
        _timer.Finish();

        var book = new StudyBook().With(first).With(_timer.Session);
        Assert.Equal(7, Assert.Single(book.Sessions).Minutes);
    }

    [Fact]
    public void WorkNeverStartsByItselfAfterABreak()
    {
        _timer.StartBreak(TimeSpan.FromMinutes(5));
        Pass(240);
        Assert.Equal(TimeSpan.FromMinutes(1), _timer.BreakLeft);
        Pass(6000);
        Assert.Equal(StudyPhase.BreakOver, _timer.Phase);
        Assert.Null(_timer.NextChange);
    }

    [Theory]
    [InlineData(0, 25)]
    [InlineData(5, 30)]
    public void SleepingUntilEachChangeIsEnough(int songLeft, int minutes)
    {
        Play("One");
        _timer.Start("Maths", TimeSpan.FromMinutes(25));
        var looks = 0;
        while (_timer.IsStudying && looks < 100)
        {
            _time.Advance(_timer.NextChange!.Value);
            _timer.Check(TimeSpan.FromMinutes(songLeft));
            looks++;
        }

        Assert.Equal(StudyPhase.Done, _timer.Phase);
        Assert.Equal(minutes, _timer.Session.Minutes);
        Assert.InRange(looks, minutes, minutes + 2);
    }
}

public sealed class StudyBookTests
{
    private static StudySession Session(string subject, DateTimeOffset started, int minutes) =>
        new()
        {
            Subject = subject,
            Started = started,
            Tabs = [new StudyTab("Song", "Someone", 1, 0.1, minutes * 60)],
        };

    [Fact]
    public void SubjectsAreCleanedAndUnique()
    {
        var book = new StudyBook().WithSubject("  Organic \t chemistry ").WithSubject("organic chemistry").WithSubject("   ");
        Assert.Equal(["Organic chemistry"], book.Subjects.Select(subject => subject.Name));
        Assert.Equal("Organic chemistry", book.Chosen);
        Assert.Equal(StudyBook.LongestName, new StudyBook().WithSubject(new string('x', 200)).Subjects[0].Name.Length);
    }

    [Fact]
    public void RenamingAndRemovingTakeTheSessionsAlong()
    {
        var now = DateTimeOffset.Now;
        var book = new StudyBook()
            .WithSubject("Maths")
            .WithSubject("Art")
            .With(Session("Maths", now, 25))
            .With(Session("Art", now.AddHours(1), 50));

        var renamed = book.Rename("Maths", "Algebra");
        Assert.Equal([new Subject("Algebra", 0), new Subject("Art", 1)], renamed.Subjects);
        Assert.Single(renamed.SessionsOf("Algebra"));
        Assert.Same(book, book.Rename("Maths", "art"));

        var less = book.Without("Art");
        Assert.Equal(["Maths"], less.Subjects.Select(subject => subject.Name));
        Assert.Empty(less.SessionsOf("Art"));
        Assert.Equal(string.Empty, less.Chosen);
        Assert.Equal([0, 1], book.Without("Maths").WithSubject("Physics").Subjects.Select(subject => subject.Colour).Order());
    }

    [Fact]
    public void AWeekStartsOnMonday()
    {
        var sunday = new DateTimeOffset(new DateTime(2026, 12, 27, 23, 0, 0, DateTimeKind.Local));
        var book = new StudyBook()
            .With(Session("", new DateTimeOffset(new DateTime(2026, 12, 20, 23, 0, 0, DateTimeKind.Local)), 100))
            .With(Session("", new DateTimeOffset(new DateTime(2026, 12, 21, 5, 0, 0, DateTimeKind.Local)), 25));
        Assert.Equal(25, book.ThisWeek(sunday).TotalMinutes);
        Assert.Equal(0, book.ThisWeek(sunday.AddDays(1)).TotalMinutes);
    }

    [Theory]
    [InlineData("{\"subjects\":null,\"pages\":null,\"focusMinutes\":-4,\"breakMinutes\":9999}")]
    [InlineData("{\"pages\":[null,{\"seconds\":null},{\"songs\":[7],\"seconds\":[-5]}],\"songs\":[null]}")]
    [InlineData("not json")]
    public void ADamagedFileIsRepaired(string json) =>
        InFolder(folder =>
        {
            File.WriteAllText(Path.Combine(folder, "pages.json"), json);
            var book = new StudyStore(folder).Book;
            Assert.Empty(book.Sessions);
            Assert.InRange(book.FocusMinutes, 0, StudyBook.LongestFocus);
            Assert.InRange(book.BreakMinutes, 1, StudyBook.LongestBreak);
        });

    [Fact]
    public void TimeSurvivesEvenIfTheNameOfItsSongIsGone() =>
        InFolder(folder =>
        {
            const string json = "{\"pages\":[{\"songs\":[0,7],\"seconds\":[600,300]}],\"songs\":[null]}";
            File.WriteAllText(Path.Combine(folder, "pages.json"), json);
            Assert.Equal(15, Assert.Single(new StudyStore(folder).Book.Sessions).Minutes);
        });

    [Fact]
    public void ABookSurvivesSaving() =>
        InFolder(folder =>
        {
            var book = new StudyBook { FocusMinutes = 0, Sound = false }
                .WithSubject("Maths")
                .With(Session("Maths", DateTimeOffset.Now, 25));
            new StudyStore(folder).Change(book);
            var again = new StudyStore(folder).Book;
            Assert.Equal((0, "Maths", false), (again.FocusMinutes, again.Chosen, again.Sound));
            Assert.Equal(book.Sessions[0].Started, again.Sessions[0].Started);
            Assert.Equal(book.Sessions[0].Tabs, again.Sessions[0].Tabs);
        });

    [Fact]
    public void AMissingValueKeepsItsDefault() =>
        InFolder(folder =>
        {
            File.WriteAllText(Path.Combine(folder, "pages.json"), "{}");
            var book = new StudyStore(folder).Book;
            Assert.Equal((25, 5, true), (book.FocusMinutes, book.BreakMinutes, book.Sound));
        });

    [Fact]
    public void ASessionSurvivesACrash() =>
        InFolder(folder =>
        {
            new StudyStore(folder).SaveRunning(Session("Maths", DateTimeOffset.Now, 12));
            Assert.Equal(12, Assert.Single(new StudyStore(folder).Book.Sessions).Minutes);
            Assert.Equal(12, Assert.Single(new StudyStore(folder).Book.Sessions).Minutes);
            Assert.False(File.Exists(Path.Combine(folder, "session.json")));
        });

    [Fact]
    public void ASessionBringsItsSubjectBack()
    {
        var book = new StudyBook().WithSubject("Art").WithSubject("Maths").Without("Maths").With(Session("Maths", DateTimeOffset.Now, 25));
        Assert.Single(book.SessionsOf("Maths"));
        Assert.Contains(book.Subjects, subject => subject.Name == "Maths");
        Assert.Equal(string.Empty, book.Chosen);
        Assert.Single(book.With(Session("", DateTimeOffset.Now.AddHours(1), 25)).Subjects, subject => subject.Name == "Maths");
    }

    [Fact]
    public void ABookThatWasLockedAtTheStartLosesNothing() =>
        InFolder(folder =>
        {
            var now = DateTimeOffset.Now;
            new StudyStore(folder).Change(
                new StudyBook { FocusMinutes = 50 }
                    .WithSubject("Maths")
                    .With(Session("Maths", now, 25))
            );

            StudyStore store;
            using (File.Open(Path.Combine(folder, "pages.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                store = new StudyStore(folder);
                Assert.False(store.IsNew);
                store.Keep(Session("Art", now.AddHours(1), 10));
                Assert.Single(store.Book.Sessions);
            }

            // Without another word from the app, the next start still knows both.
            Assert.Equal([25, 10], new StudyStore(folder).Book.Sessions.Select(session => session.Minutes));
            store.Keep(Session("Art", now.AddHours(2), 15));
            Assert.Equal([25, 10, 15], store.Book.Sessions.Select(session => session.Minutes));
            Assert.Equal(["Maths", "Art"], store.Book.Subjects.Select(subject => subject.Name));
            Assert.Equal(50, new StudyStore(folder).Book.FocusMinutes);
        });

    [Fact]
    public void ASessionIsOnlyForgottenOnceItIsInTheBook() =>
        InFolder(folder =>
        {
            var store = new StudyStore(folder);
            store.Change(new StudyBook().WithSubject("Maths"));
            store.SaveRunning(Session("Maths", DateTimeOffset.Now, 12));

            // Neither the file for the sessions nor the one beside it can be written.
            using (File.Open(Path.Combine(folder, "pages.json"), FileMode.OpenOrCreate, FileAccess.Read, FileShare.None))
            using (File.Open(Path.Combine(folder, "pages.waiting.json"), FileMode.OpenOrCreate, FileAccess.Read, FileShare.None))
            {
                store.Keep(Session("Maths", DateTimeOffset.Now, 25));
                Assert.NotNull(store.Trouble);
            }

            Assert.True(File.Exists(Path.Combine(folder, "session.json")));
            Assert.Equal(25, Assert.Single(new StudyStore(folder).Book.Sessions).Minutes);
            Assert.False(File.Exists(Path.Combine(folder, "session.json")));
        });

    [Theory]
    [InlineData(12, 25)]
    [InlineData(40, 40)]
    public void OfTwoCopiesOfASessionTheLongerOneStays(int unfinished, int expected) =>
        InFolder(folder =>
        {
            var now = DateTimeOffset.Now;
            var store = new StudyStore(folder);
            store.Change(new StudyBook().With(Session("Maths", now, 25)));
            store.SaveRunning(Session("Maths", now, unfinished));
            Assert.Equal(expected, Assert.Single(new StudyStore(folder).Book.Sessions).Minutes);
        });

    [Fact]
    public void AMisclickIsNotKept() =>
        Assert.Empty(new StudyBook().With(new StudySession { Started = DateTimeOffset.Now, Tabs = [new StudyTab(Seconds: 20)] }).Sessions);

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

    [Fact]
    public void TheSamePlaylistEveryDayStillGivesDifferentTabs()
    {
        var songs = Enumerable.Range(0, 5).Select(i => new StudyTab($"Song {i}", "Band", i * 1.2, 0.12, 200 + i)).ToList();
        var shades = TabColours.For([.. Enumerable.Range(0, 9).Select(_ => new StudySession { Tabs = songs })]);
        Assert.True(shades.Distinct().Count() >= 3);
        Assert.All(Enumerable.Range(1, 8), i => Assert.NotEqual(shades[i], shades[i - 1]));
        Assert.Single(TabColours.For([new StudySession { Tabs = [new StudyTab(Seconds: 600)] }]));
    }

    [Fact]
    public void NeighbouringTabsCanAlwaysBeToldApart()
    {
        var album = Enumerable.Range(0, 12).Select(i => new StudyTab($"Song {i}", "One band", 2, 0.12, 200)).ToList();
        var grey = album.Select(tab => tab with { Chroma = 0 }).ToList();
        foreach (var tabs in (List<StudyTab>[])[album, grey])
        {
            var shades = TabColours.For(tabs);
            for (var i = 1; i < shades.Count; i++)
            {
                Assert.True(Math.Abs(shades[i].ToOklch().Lightness - shades[i - 1].ToOklch().Lightness) > 0.05);
            }
        }

        Assert.True(TabColours.For(grey)[0].ToOklch().Chroma < 0.01);
        Assert.True(TabColours.For(album)[0].ToOklch().Chroma > 0.08);
    }
}

public sealed class DeskTests
{
    [Theory]
    [InlineData(25, new[] { 25, 50, 90, 0 })]
    [InlineData(0, new[] { 25, 50, 90, 0 })]
    [InlineData(35, new[] { 35, 50, 90, 0 })]
    [InlineData(60, new[] { 25, 60, 90, 0 })]
    [InlineData(180, new[] { 25, 50, 180, 0 })]
    public void ALengthOfOnesOwnReplacesTheNearestUsualOne(int chosen, int[] expected) =>
        Assert.Equal(expected, StudyLengths.Around(chosen));

    [Theory]
    [InlineData(25, true, 30)]
    [InlineData(25, false, 20)]
    [InlineData(27, true, 30)]
    [InlineData(27, false, 25)]
    [InlineData(5, false, 5)]
    [InlineData(180, true, 180)]
    [InlineData(0, true, 25)]
    [InlineData(0, false, 25)]
    public void TheWheelMovesInStepsOfFive(int from, bool isLonger, int expected) =>
        Assert.Equal(expected, StudyLengths.Next(from, isLonger));

    [Theory]
    [InlineData(5, true, 10)]
    [InlineData(15, true, 15)]
    [InlineData(10, false, 5)]
    [InlineData(5, false, 5)]
    [InlineData(7, true, 10)]
    [InlineData(7, false, 5)]
    public void TheWheelGoesThroughTheBreaks(int from, bool isLonger, int expected) =>
        Assert.Equal(expected, StudyLengths.NextBreak(from, isLonger));

    [Theory]
    [InlineData(0, 180)]
    [InlineData(3, 180)]
    [InlineData(400, 180)]
    [InlineData(400, 148)]
    public void TabsOfABookAreLargeEnoughToPointAt(int sessions, float edge)
    {
        var random = new Random(sessions);
        var lengths = Enumerable.Range(0, sessions).Select(_ => TimeSpan.FromMinutes(random.Next(2, 200))).ToList();

        var (first, tabs) = BookEdge.Place(lengths, edge);

        Assert.Equal(sessions, first + tabs.Count);
        Assert.True(sessions == 0 || tabs.Count >= Math.Min(sessions, 4), $"only {tabs.Count}");
        var last = -BookEdge.Gap;
        foreach (var (start, length) in tabs)
        {
            Assert.True(length >= 9 && start >= last + BookEdge.Gap - 0.01f, $"{start} {length}");
            last = start + length;
        }

        Assert.True(last <= edge + 0.01f);
    }

    [Fact]
    public void TheWeekHasSevenDaysAndTheNoteCountsItsSessions()
    {
        // A Wednesday.
        var now = new DateTimeOffset(new DateTime(2026, 12, 23, 20, 0, 0, DateTimeKind.Local));
        var book = new StudyBook { Sessions = [At(-4), At(-2), At(-1), At(0)] };

        Assert.Equal([1, 1, 1, 0, 0, 0, 0], book.DaysOfWeek(now).Select(day => day.Count));
        Assert.Equal(new DateOnly(2026, 12, 21), StudyDay.MondayOf(StudyDay.Of(now)));
        Assert.Equal("1 song. Third session this week.", book.NoteOn(book.Sessions[3]));
        Assert.Equal("1 song. First session this week.", book.NoteOn(book.Sessions[0]));
        Assert.Equal(
            "No music at all. Third session this week.",
            (book with { Sessions = [At(-2), At(-1)] }).NoteOn(At(0) with { Tabs = [new StudyTab(Seconds: 900)] })
        );

        StudySession At(int day) => new() { Started = now.AddDays(day), Tabs = [new StudyTab("One", "Someone", 1, 0.1, 1500)] };
    }

    [Theory]
    [InlineData(StudyPhase.Break, "5", "min", "minutes left", 1)]
    [InlineData(StudyPhase.LastSong, "Last song", "", "then you're done", 2)]
    public void TheFaceSaysWhatItsNumberMeans(StudyPhase phase, string number, string unit, string words, int digits)
    {
        var time = new ManualTime();
        var timer = new StudyTimer(time);
        timer.Hear("One", "Someone", isPlaying: true);
        timer.Start("Maths", TimeSpan.FromMinutes(25));
        for (var i = 0; i < 25; i++)
        {
            time.Advance(TimeSpan.FromMinutes(1));
            timer.Check(TimeSpan.FromSeconds(60));
        }

        if (phase == StudyPhase.Break)
        {
            timer.Finish();
            timer.StartBreak(TimeSpan.FromMinutes(5));
        }

        var face = StudyFace.Of(timer, new StudyBook());

        Assert.Equal((phase, number, unit, words, digits), (face.Phase, face.Number, face.ShortUnit, face.LongUnit, face.Digits));
    }
}

public sealed class TabEdgeTests
{
    [Fact]
    public void TabsStayApartAndOnTheEdge()
    {
        var random = new Random(3);
        for (var round = 0; round < 500; round++)
        {
            var seconds = Enumerable
                .Range(0, random.Next(1, 70))
                .Select(_ => random.NextDouble() < 0.3 ? random.Next(1, 40) : random.Next(60, 600))
                .Select(static value => (double)value)
                .ToList();
            var elapsed = TimeSpan.FromSeconds(seconds.Sum());
            var length = random.Next(80, 900);
            var places = TabEdge.Place(
                seconds,
                TabEdge.Whole(elapsed, round % 2 == 0 ? null : TimeSpan.FromMinutes(random.Next(1, 180))),
                length
            );
            Assert.True(places[0].Start >= 0 && places[^1].Start + places[^1].Length <= length + 0.1f);
            for (var i = 1; i < places.Count; i++)
            {
                Assert.True(
                    places[i].Length > 0 && places[i].Start >= places[i - 1].Start + places[i - 1].Length + 0.4f,
                    $"{round}/{i} on {length}"
                );
            }
        }
    }

    [Fact]
    public void TheBareEdgeIsTheTimeLeft()
    {
        var places = TabEdge.Place([300, 450], TabEdge.Whole(TimeSpan.FromSeconds(750), TimeSpan.FromSeconds(1500)), 200);
        Assert.Equal([(0f, 38f), (40f, 58f)], places);
        Assert.Equal(TimeSpan.FromMinutes(50), TabEdge.Whole(TimeSpan.FromMinutes(26), null));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(60)]
    public void EveryNameStandsBesideItsOwnTab(int songs)
    {
        var random = new Random(songs);
        var layout = PageLayout.Create([
            .. Enumerable.Range(0, songs).Select(i => new StudyTab($"Song {i}", "Band", 1, 0.1, random.Next(30, 400))),
        ]);
        var last = 0f;
        for (var i = 0; i < songs; i++)
        {
            Assert.InRange(layout.Tabs[i].Bottom, 0, PageLayout.Height);
            if (layout.Names[i] is not { Width: > 0 } name)
            {
                continue;
            }

            Assert.Equal(layout.Tabs[i].Center.Y, name.Center.Y, 0.01f);
            Assert.True(name.Y >= last && name.Bottom <= PageLayout.Height && name.X >= PageLayout.Left.Right);
            last = name.Bottom;
        }

        // Tabs lower than a row of letters have no names. Pointing at them still says which song it was.
        Assert.Equal(songs < 30, last > 0);
    }
}
