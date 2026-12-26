using TrackRecord.Study;

namespace TrackRecord.Tests;

public sealed class SharingTests
{
    private static readonly DateTimeOffset Friday = new(2026, 12, 11, 20, 0, 0, TimeSpan.FromHours(1));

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

    private static StudyBook Month() =>
        new()
        {
            Subjects = [new Subject("Maths", 0), new Subject("Art", 1)],
            Chosen = "Maths",
            FocusMinutes = 50,
            Sessions =
            [
                .. Enumerable
                    .Range(0, 6)
                    .Select(i => Session(Friday.AddDays(-i), "Maths", ("Salt", "Ana Merle", 30), ("Every Boat", "Ferry & Co", 20))),
                Session(Friday.AddDays(-1).AddHours(2), "Art", ("Night Bus", "The Harbour Lights", 40)),
            ],
        };

    [Fact]
    public void ARecapOnlyCountsItsTimeAndSubject()
    {
        var book = Month();
        Assert.Equal((7, 340), Count(Recap.Of(book, new Period(Stretch.All, default))));
        Assert.Equal((6, 300), Count(Recap.Of(book, new Period(Stretch.All, default), "Maths")));
        Assert.Equal((2, 90), Count(Recap.Of(book, new Period(Stretch.Day, new DateOnly(2026, 12, 10)))));
        Assert.Equal((0, 0), Count(Recap.Of(book, new Period(Stretch.Month, new DateOnly(2026, 11, 1)))));
        Assert.Equal(
            ["Maths", "Art"],
            Recap.Of(book, new Period(Stretch.Month, new DateOnly(2026, 12, 1))).BySubject.Select(static entry => entry.Subject)
        );

        static (int, int) Count(Recap recap) => (recap.Sessions.Count, (int)recap.Total.TotalMinutes);
    }

    [Fact]
    public void ADayShowsItsSongsInTheirOrder()
    {
        var day = Recap.Of(Month(), new Period(Stretch.Day, new DateOnly(2026, 12, 10)));
        Assert.Equal(["Salt", "Every Boat", "Night Bus"], day.Tabs.Select(static tab => tab.Title));
        var month = Recap.Of(Month(), new Period(Stretch.Month, new DateOnly(2026, 12, 1)));
        Assert.Equal(3, month.Tabs.Count);
    }

    [Theory]
    [InlineData(1, "1", "minute of")]
    [InlineData(99, "99", "minutes of")]
    [InlineData(100, "1h40", "of")]
    [InlineData(120, "2", "hours of")]
    [InlineData(599, "9h59", "of")]
    [InlineData(630, "11", "hours of")]
    public void ALargeNumberStaysShort(int minutes, string number, string meaning) =>
        Assert.Equal((number, meaning), (Recap.NumberOf(TimeSpan.FromMinutes(minutes)), Recap.MeaningOf(TimeSpan.FromMinutes(minutes))));

    [Fact]
    public void WeeksEndWithThisOne()
    {
        var weeks = Recap.Weeks(Month(), "Maths", new DateOnly(2026, 12, 11), 3);
        Assert.Equal([0, 50, 250], weeks.Select(static week => week.TotalMinutes));
    }

    [Fact]
    public void ACardSaysWhatTheSessionWas()
    {
        var book = Month();
        var card = ShareCard.Of(book.Sessions.Single(static session => session.Subject == "Art"), book);
        Assert.Equal(("40", "minutes of", "Art", "10 December 2026"), (card.Headline, card.Meaning, card.Subject, card.When));
        Assert.StartsWith("40 minutes of Art, mostly to The Harbour Lights\n", card.ToText());
    }

    [Fact]
    public void WhatIsHiddenIsNotToldInAnotherSentence()
    {
        var book = Month();
        var card = ShareCard.Of(book.Sessions.Single(static session => session.Subject == "Art"), book);
        Assert.DoesNotContain("Harbour", card.Without(false, new HashSet<int> { 0 }).ToText());
        Assert.DoesNotContain("Art", card.Without(true, new HashSet<int>()).ToText());
        Assert.Contains("Harbour", card.Without(true, new HashSet<int>()).ToText());

        var named = card with { Detail = "Third session of Art this week." };
        Assert.Equal("40 minutes of studying", named.Without(true, new HashSet<int>()).ToText().Split('\n')[0]);
    }

    [Fact]
    public void AnArtistNeedsMoreThanOneEveningToBeNamed()
    {
        var month = new Period(Stretch.Month, new DateOnly(2026, 12, 1));
        var card = ShareCard.OfArtist(Recap.Of(Month(), month))!;
        Assert.Equal("Ana Merle got me through 5h40 of studying, playing for 3 h of it", card.ToText().Split('\n')[0]);
        Assert.Null(ShareCard.OfArtist(Recap.Of(Month(), month, "Art")));
        Assert.Equal(
            "Ana Merle got me through 5 hours of Maths, playing for 3 h of it",
            ShareCard.OfArtist(Recap.Of(Month(), month, "Maths"))!.ToText().Split('\n')[0]
        );
    }

    [Fact]
    public void ASubjectIsSharedAsItsBook()
    {
        var book = Month();
        var all = ShareCard.Of(Recap.Of(book, new Period(Stretch.All, default), "Maths"));
        Assert.True(all.IsBook);
        Assert.Equal("6 Dec to 11 Dec 2026", all.When);
        Assert.False(ShareCard.Of(Recap.Of(book, new Period(Stretch.All, default))).IsBook);
        Assert.Empty(ShareCard.Of(Recap.Of(new StudyBook(), new Period(Stretch.All, default))).When);
    }

    [Theory]
    [InlineData(0.4, 0.15, "\U0001F7E5")]
    [InlineData(1.0, 0.15, "\U0001F7E7")]
    [InlineData(1.7, 0.15, "\U0001F7E8")]
    [InlineData(2.6, 0.15, "\U0001F7E9")]
    [InlineData(4.4, 0.15, "\U0001F7E6")]
    [InlineData(-1.2, 0.15, "\U0001F7EA")]
    [InlineData(1, 0, "\u2B1C")]
    public void ASongBecomesTheNearestSquare(double hue, double chroma, string square) =>
        Assert.Equal(square, ShareCard.SquareOf(new StudyTab("A", "B", hue, chroma, 60)));

    [Fact]
    public void TheDeskSaysOneThingAtATime()
    {
        var book = Month();
        var monday = new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.FromHours(1));
        var note = DeskNote.Of(book, monday)!;
        Assert.Equal("Last week: 4 h 50 min, mostly to Ana Merle", note.Text);
        Assert.Equal(new DateOnly(2026, 12, 7), note.Period!.First);

        // Later in the week that is old news. Five hours of maths are done, and the next mark is far away.
        Assert.Null(DeskNote.Of(book, monday.AddDays(4)));
        var close = book with { Sessions = [.. book.Sessions.Skip(1)] };
        Assert.Equal("50 min to 5 hours of Maths", DeskNote.Of(close, monday.AddDays(4))!.Text);
        Assert.Null(DeskNote.Of(new StudyBook(), monday));
        Assert.Contains("coloured tab", DeskNote.Of(new StudyBook { Subjects = [new Subject("Maths", 0)] }, monday)!.Text);
    }

    [Fact]
    public void AnOldEveningComesBackAndStaysForTheWeek()
    {
        var book = Month();
        var monday = new DateTimeOffset(2027, 1, 18, 9, 0, 0, TimeSpan.FromHours(1));
        var note = DeskNote.Of(book, monday)!;
        Assert.NotNull(note.Session);
        Assert.Contains("December 2026", note.Text);
        Assert.Equal(note, DeskNote.Of(book, monday.AddDays(6)));
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(4, 397)]
    [InlineData(9, 400)]
    public void AFewTabsAllHaveRoomForAName(int count, float end)
    {
        var places = TabEdge.Share([.. Enumerable.Range(1, count).Select(static i => i * 100.0)], 400, 38);
        Assert.All(places, static place => Assert.True(place.Length >= 38));
        Assert.True(places[^1].Start + places[^1].Length <= end + 0.5, $"{places[^1]}");
        for (var i = 1; i < places.Count; i++)
        {
            Assert.True(places[i].Start >= places[i - 1].Start + places[i - 1].Length);
        }
    }

    [Fact]
    public void ASecondCopyNeverDestroysAnOlderOne()
    {
        var root = Directory.CreateTempSubdirectory("track-record-test-").FullName;
        try
        {
            var path = Path.Combine(root, "Documents", "Study book.json");
            var first = new StudyStore(Path.Combine(root, "a"));
            first.Change(Month());
            first.StartCopying(path);
            Assert.True(File.Exists(path));

            // A new installation takes over what is there.
            var second = new StudyStore(Path.Combine(root, "b"));
            second.StartCopying(path);
            Assert.Equal(7, second.Book.Sessions.Count);

            // One that has its own pages already leaves the old copy beside its own.
            var third = new StudyStore(Path.Combine(root, "c"));
            third.Change(new StudyBook { Sessions = [Session(Friday.AddDays(20), "Art", ("A", "B", 25))] });
            third.StartCopying(path);
            Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(path)!).Length);
            Assert.Equal(
                7,
                new StudyStore(Path.Combine(root, "d")).BringBack(
                    Directory.GetFiles(Path.GetDirectoryName(path)!).Single(file => file != path)
                )
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AHiddenSubjectStaysHiddenUnderItsOldName()
    {
        var session = Session(Friday, "Therapy", ("A", "B", 30)) with { Line = "25 hours of Therapy." };
        var book = new StudyBook { Subjects = [new Subject("Therapy", 0)], Sessions = [session] }.Rename("Therapy", "Writing");
        Assert.Equal("25 hours of Writing.", book.Sessions[0].Line);
        Assert.Equal("Your longest Writing session.", PageLine.Rename("Your longest Therapy session.", "Therapy", "Writing"));
        Assert.Equal("First session with Therapy.", PageLine.Rename("First session with Therapy.", "Therapy", "Writing"));

        var card = ShareCard.Of(session with { Subject = "Writing" }, book);
        Assert.Equal("30 minutes of studying", card.Without(true, new HashSet<int>()).ToText().Split('\n')[0]);
    }

    [Fact]
    public void TwoSpellingsOfOneSongNeverEndTheApp()
    {
        Assert.Equal("Salt", SongNames.Clean("Salt (Official Audio) ft. Someone"));
        Assert.Equal("Salt", SongNames.Clean("Salt - Radio Edit (feat. Someone)"));
        var book = new StudyBook
        {
            Sessions =
            [
                Session(Friday.AddDays(-4), "Maths", ("Salt (Official Video) ft. Y", "Ana Merle", 25)),
                Session(Friday.AddDays(-3), "Maths", ("Salt (Official Audio) ft. Y", "Ana Merle", 25)),
                Session(Friday.AddDays(-2), "Maths", ("Salt", "Ana Merle", 25)),
            ],
        };
        Assert.Equal(3, Assert.Single(Recap.Of(book, new Period(Stretch.All, default)).Soundtrack.Songs).Sessions);
        _ = PageLine.Of(book, Session(Friday, "Maths", ("Salt", "Ana Merle", 25)));
    }

    [Fact]
    public void ASongLeftOutIsGoneFromADayToo()
    {
        var book = Month() with { LeftOut = [SongNames.KeyOf("Salt", "Ana Merle")] };
        Assert.Equal(
            ["Every Boat", "Night Bus"],
            Recap.Of(book, new Period(Stretch.Day, new DateOnly(2026, 12, 10))).Tabs.Select(static tab => tab.Title)
        );
    }

    [Fact]
    public void HoursWithoutASubjectAreNotAllTheHours() =>
        Assert.Equal(
            0,
            PageLine.MarkOf(
                new StudyBook { Sessions = [Session(Friday.AddDays(-1), string.Empty, ("A", "B", 290))] },
                Session(Friday, string.Empty, ("A", "B", 25))
            )
        );

    [Fact]
    public void WhatIsHereWinsOverACopy()
    {
        var old = new StudyBook
        {
            Subjects = [new Subject("Maths", 3), new Subject("Art", 1)],
            Chosen = "Art",
            Sessions = [Session(Friday, "Maths", ("A", "B", 50))],
        };
        var now = new StudyBook
        {
            Subjects = [new Subject("Maths", 0) { IsAway = true }],
            Sessions = [Session(Friday, "Maths", ("A", "B", 25))],
            FocusMinutes = 90,
        };
        var both = now.Adding(old);
        Assert.Equal(
            [("Maths", 0, true), ("Art", 1, false)],
            both.Subjects.Select(static subject => (subject.Name, subject.Colour, subject.IsAway))
        );
        Assert.Equal((25, 90, string.Empty), (Assert.Single(both.Sessions).Minutes, both.FocusMinutes, both.Chosen));
    }

    [Fact]
    public void SessionsWaitBesideAFileThatIsHeld() =>
        InFolder(root =>
        {
            var store = new StudyStore(root);
            store.Change(Month());
            var pages = Path.Combine(root, "pages.json");
            using (File.Open(pages, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                store.Keep(Session(Friday.AddDays(1), "Art", ("A", "B", 25)));
                store.SaveRunning(Session(Friday.AddDays(2), "Art", ("A", "B", 5)));
                Assert.Null(store.Trouble);
                Assert.True(File.Exists(Path.Combine(root, "pages.waiting.json")));
            }

            // The app was closed before the file was free. Both sessions are there at the next start.
            var next = new StudyStore(root);
            Assert.Equal(9, next.Book.Sessions.Count);
            Assert.False(File.Exists(Path.Combine(root, "pages.waiting.json")));
            Assert.Equal(9, new StudyStore(root).Book.Sessions.Count);
        });

    [Fact]
    public void ACopyThatCannotBeReadIsNotReplaced() =>
        InFolder(root =>
        {
            var path = Path.Combine(root, "copy.json");
            new StudyStore(Path.Combine(root, "a")).SaveCopy(path);
            File.WriteAllText(path, "precious");
            var store = new StudyStore(Path.Combine(root, "b"));
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.False(store.StartCopying(path));
                Assert.Null(store.CopyTo);
            }

            Assert.Equal("precious", File.ReadAllText(path));
            Assert.True(store.StartCopying(path));
            Assert.Contains(Directory.GetFiles(root), static file => File.ReadAllText(file) == "precious");
        });

    [Fact]
    public void TheDeskOnlyIntroducesItselfOnce() =>
        InFolder(root =>
        {
            var store = new StudyStore(root);
            Assert.True(store.IsNew);
            store.Change(store.Book);
            Assert.False(new StudyStore(root).IsNew);
        });

    private static void InFolder(Action<string> test)
    {
        var root = Directory.CreateTempSubdirectory("track-record-test-").FullName;
        try
        {
            test(root);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
