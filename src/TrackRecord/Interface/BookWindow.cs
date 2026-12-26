using System.Globalization;
using System.Numerics;
using TrackRecord.Platform;
using TrackRecord.Rendering;
using TrackRecord.Study;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace TrackRecord.Interface;

/// <summary>What the open book shows: which subject, or null for all, which time, and which month is open on the left.</summary>
internal sealed record BookView(string? Subject, Period Period, DateOnly Month);

internal interface IBookHost
{
    StudyBook Book { get; }

    Palette Palette { get; }

    /// <summary>Remembered, so that coming back from a session leads to the same place.</summary>
    BookView View { get; set; }

    void Change(StudyBook book);

    void OpenSession(StudySession session);

    void Share(Recap recap);

    void CloseBook();
}

/// <summary>
/// The place to look back: a book that lies open. On the left is when, a calendar with a piece for every session. On the
/// right is how much, and beside it a tab for every song of that time. Pointing at another day, week or subject changes
/// both, so there is no second screen to learn.
/// </summary>
internal sealed class BookWindow : PanelWindow
{
    private const float PanelHeight = 440;
    private const float Fold = 328;
    private const float CoverWidth = 598;
    private const float TabReach = 176;

    private const float GridX = 24;
    private const float GridY = 90;
    private const float CellWidth = 41;
    private const float CellHeight = 54;

    private const float RightX = Fold + 24;
    private const float RightWidth = CoverWidth - RightX - 26;
    private const float ListY = 236;
    private const float RowHeight = 27;
    private const int MostRows = 5;
    private const int Weeks = 12;
    private const float NumberSize = 74;

    /// <summary>Less than this and a tab has no room for a name.</summary>
    private const float LeastTab = 38;

    private readonly IBookHost _host;
    private Recap _recap;

    public BookWindow(GraphicsDevice device, TextEngine text, Motion motion, IBookHost host, PanelPlace place)
        : base(device, text, motion, "Track Record book", new Vector2(CoverWidth + TabReach + 2, PanelHeight))
    {
        _host = host;
        _recap = Recap.Of(Book, View.Period, View.Subject);
        AddItems();
        Open(place);
    }

    protected override Palette Palette => _host.Palette;

    private StudyBook Book => _host.Book;

    private BookView View => _host.View;

    private Shade Quiet => Palette.Text.WithAlpha(Palette.Strength(0.62f));

    private static DateOnly Today => StudyDay.Of(DateTimeOffset.Now);

    public static BookView ViewOf(StudyBook book, string? subject, Period? period = null)
    {
        // A new month begins empty. The last session is a better place to start than a blank page.
        var last = (subject is null ? book.Sessions : book.SessionsOf(subject))
            .Select(static session => session.Day)
            .DefaultIfEmpty(Today)
            .Max();
        var day = last > Today ? Today : last;
        period ??= new Period(Stretch.Month, day);
        return new BookView(subject, period, StudyDay.FirstOfMonth(period.Stretch == Stretch.All ? day : period.Day));
    }

    protected override void DrawSurface(Canvas canvas)
    {
        var hue = View.Subject is { } subject ? Cloth.HueOf(Book, subject) : 1.2;
        var cloth = View.Subject is null ? Shade.FromOklch(Palette.IsLight ? 0.36 : 0.42, 0.012, 4.8) : Cloth.Strong(hue, Palette.IsLight);
        Stationery.OpenBook(canvas, new Box(0, 0, CoverWidth, PanelHeight), Fold, cloth, Palette.Surface);
    }

    protected override void Draw(Canvas canvas)
    {
        DrawChosenDays(canvas);
        for (var i = 0; i < 7; i++)
        {
            Write(canvas, "MTWTFSS"[i].ToString(), new Box(GridX + (i * CellWidth) + 5, GridY - 24, CellWidth, 18), Quiet, 12);
        }

        if (_recap.Sessions.Count == 0)
        {
            var words = View.Period.Stretch switch
            {
                Stretch.All => "Nothing here yet. Every session you study ends up on these pages.",
                Stretch.Week => $"No session from {View.Period.Name}.",
                Stretch.Day => $"No session on {View.Period.Name}.",
                _ => $"No session in {View.Period.Name}.",
            };
            using var none = Text.Create(words, Text.Interface, 14.5f, Weight.Regular, RightWidth);
            canvas.Text(none, new Vector2(RightX, 112), Quiet);
            return;
        }

        Write(
            canvas,
            View.Period.Stretch == Stretch.All
                ? $"Since {_recap.Sessions[0].Day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}"
                : View.Period.Name,
            new Box(RightX, 58, RightWidth, 20),
            Quiet,
            13
        );
        using (var number = Text.CreateNumber(Recap.NumberOf(_recap.Total), Text.Interface, NumberSize))
        {
            canvas.Text(number, new Vector2(RightX - number.Lean, 147 - NumberSize), Palette.Text);
        }

        Write(canvas, Recap.MeaningOf(_recap.Total), new Box(RightX, 158, RightWidth, 20), Quiet, 14);
        var sessions = _recap.Sessions.Count == 1 ? "1 session" : $"{_recap.Sessions.Count} sessions";
        Write(
            canvas,
            _recap.Soundtrack.Companion is { } artist && !ShowsCompanion ? $"{sessions}, mostly to {artist.Name}" : sessions,
            new Box(RightX, 202, RightWidth, 20),
            Quiet,
            13
        );
        if (View.Period.Stretch != Stretch.Day && View.Subject is not null)
        {
            DrawWeeks(canvas);
            DrawCompanion(canvas);
        }
    }

    /// <summary>A book tells more about its music than a single line can hold.</summary>
    private bool ShowsCompanion => View.Subject is not null && View.Period.Stretch != Stretch.Day;

    /// <summary>The days the right page is about.</summary>
    private void DrawChosenDays(Canvas canvas)
    {
        if (View.Period.Stretch is Stretch.Month or Stretch.All)
        {
            return;
        }

        var boxes = DaysInMonth().Where(View.Period.Contains).Select(BoxOf).ToList();
        if (boxes.Count > 0)
        {
            var row = new Box(boxes[0].X, boxes[0].Y, boxes[^1].Right - boxes[0].X, boxes[0].Height);
            canvas.Box(row.Shrink(1), 8, Palette.Text.WithAlpha(0.09));
        }
    }

    private void DrawWeeks(Canvas canvas)
    {
        const float height = 42;
        const float step = RightWidth / Weeks;
        var weeks = Recap.Weeks(Book, View.Subject, Today, Weeks);
        var most = Math.Max(1, weeks.Max(static week => week.TotalHours));
        var mark = Cloth.Mark(Cloth.HueOf(Book, View.Subject!), Palette.IsLight);
        const float bottom = ListY + height;
        canvas.Box(new Box(RightX, bottom, RightWidth, 1), 0, Palette.Text.WithAlpha(0.16));
        for (var i = 0; i < Weeks; i++)
        {
            if (weeks[i] > TimeSpan.Zero)
            {
                var high = MathF.Max(2, (float)(weeks[i].TotalHours / most * height));
                canvas.Box(new Box(RightX + (i * step), bottom - high, step - 4, high), 2, i == Weeks - 1 ? mark : mark.WithAlpha(0.55));
            }
        }

        Write(
            canvas,
            weeks[^1] < StudyTimer.ShortestSession ? "The last 12 weeks" : $"This week: {StudyFace.Total(weeks[^1])}",
            new Box(RightX, bottom + 4, RightWidth, 18),
            Quiet,
            12.5f
        );
    }

    private void DrawCompanion(Canvas canvas)
    {
        if (_recap.Soundtrack.Companion is not { } artist)
        {
            return;
        }

        const float y = ListY + 78;
        Write(canvas, "Most time with", new Box(RightX, y, RightWidth, 18), Quiet, 12.5f);
        using var name = Text.CreateFitting(artist.Name, Text.Interface, 17, 13, Weight.Semibold, RightWidth);
        canvas.Text(name, new Vector2(RightX, y + 17), Palette.Text);
        Write(canvas, StudyFace.Total(TimeSpan.FromSeconds(artist.Seconds)), new Box(RightX, y + 39, RightWidth, 18), Quiet, 12.5f);
    }

    protected override bool OnKey(VIRTUAL_KEY key)
    {
        switch (key)
        {
            case VIRTUAL_KEY.VK_PRIOR:
                TurnTo(-1);
                return true;
            case VIRTUAL_KEY.VK_NEXT:
                TurnTo(1);
                return true;
            case VIRTUAL_KEY.VK_BACK:
                _host.CloseBook();
                return true;
            default:
                return false;
        }
    }

    protected override void OnWheel(Vector2 at, float notches, bool control) => TurnTo(notches > 0 ? -1 : 1);

    protected override void OnItemMenu(Item item)
    {
        switch (item.Subject)
        {
            case StudyTab { Title.Length: > 0 } song when View.Period.Stretch != Stretch.Day || _recap.Tabs.Count > 0:
                var key = SongNames.KeyOf(song.Title, song.Artist);
                ShowMenu([
                    new("Leave out of soundtracks", () => ChangeBook(Book with { LeftOut = [.. Book.LeftOut.Union([key])] })),
                    .. LeftOutMenu(),
                ]);
                break;
            case StudySession session:
                ShowMenu([new("Open", () => _host.OpenSession(session))]);
                break;
            case Recap when Book.LeftOut.Count > 0:
                ShowMenu(LeftOutMenu());
                break;
        }

        IReadOnlyList<MenuEntry> LeftOutMenu() =>
            Book.LeftOut.Count == 0
                ? []
                :
                [
                    new(
                        Book.LeftOut.Count == 1 ? "Bring back the song left out" : $"Bring back the {Book.LeftOut.Count} songs left out",
                        () => ChangeBook(Book with { LeftOut = [] })
                    ),
                ];
    }

    private void ChangeBook(StudyBook book)
    {
        _host.Change(book);
        Show(View);
    }

    private void Show(BookView view)
    {
        _host.View = view;
        _recap = Recap.Of(Book, view.Period, view.Subject);
        AddItems();
        Refresh();
    }

    private void Show(Period period) =>
        Show(View with { Period = period, Month = period.Stretch == Stretch.All ? View.Month : StudyDay.FirstOfMonth(period.Day) });

    /// <summary>Turns the calendar. What the right page is about follows, unless it is about everything.</summary>
    private void TurnTo(int months)
    {
        var month = View.Month.AddMonths(months);
        if (month <= LastMonth && month >= FirstMonth)
        {
            TurnTo(month);
        }
    }

    private void TurnTo(DateOnly month)
    {
        var days = Sessions.Where(new Period(Stretch.Month, month).Contains).Select(static session => session.Day).DefaultIfEmpty(month);
        Show(
            View with
            {
                Month = month,
                Period = View.Period.Stretch == Stretch.All ? View.Period : new Period(Stretch.Month, days.Max()),
            }
        );
    }

    private IEnumerable<StudySession> Sessions => View.Subject is { } subject ? Book.SessionsOf(subject) : Book.Sessions;

    private DateOnly FirstMonth => StudyDay.FirstOfMonth(Sessions.Select(static session => session.Day).DefaultIfEmpty(Today).Min());

    private static DateOnly LastMonth => StudyDay.FirstOfMonth(Today);

    private void AddItems()
    {
        Items.Clear();
        AddIcon("\uE72B", 17, new Box(16, 20, 34, 34), _host.CloseBook, "To the desk");
        AddMonth();
        AddDays();
        AddStretches();
        if (_recap.Sessions.Count == 0)
        {
            AddSubjectChoice(82);
            return;
        }

        AddSubjectChoice(178);
        if (View.Period.Stretch == Stretch.Day)
        {
            AddSessions();
        }
        else if (View.Subject is null)
        {
            AddSubjects();
        }

        var share = new Box(RightX, PanelHeight - 26 - 34, 104, 34);
        Items.Add(
            new Item(
                share,
                () => _host.Share(_recap),
                (canvas, item) =>
                {
                    canvas.Box(share, 17, Palette.Text.WithAlpha(item == Hovered ? 1 : 0.9));
                    WriteCentred(canvas, "Share", share, Palette.Surface, 14, Weight.Semibold);
                }
            )
        );
        if (View.Period.Stretch != Stretch.Day && _recap.Tabs.Count > 1)
        {
            // A day shows its songs in their order. Any longer time shows the ones that came back.
            Items.Add(
                new Item(
                    new Box(RightX + RightWidth - 90, share.Y, 90, share.Height),
                    static () => { },
                    (canvas, item) =>
                    {
                        using var arrow = Text.Create("\uE76C", Text.Icons, 8.5f, Weight.Regular, 20, 1);
                        canvas.Text(
                            arrow,
                            new Vector2(item.Box.Right - arrow.Width, item.Box.Y + ((item.Box.Height - arrow.Height) / 2) + 1.5f),
                            Quiet
                        );
                        Write(canvas, "Most heard", item.Box with { Width = item.Box.Width - 14 }, Quiet, 12.5f, alignRight: true);
                    }
                )
                {
                    IsButton = false,
                    TakesFocus = false,
                    Tip = "The songs that were there in most sessions",
                }
            );
        }

        AddSongs();
    }

    private void AddMonth()
    {
        var title = View.Month.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        Items.Add(
            new Item(new Box(56, 22, 176, 30), ChooseMonth, (canvas, item) => WriteWithArrow(canvas, title, item, 19))
            {
                Tip = "Choose another month",
            }
        );
        AddIcon("\uE76B", 13, new Box(Fold - 86, 22, 30, 30), () => TurnTo(-1), "Earlier", isEnabled: () => View.Month > FirstMonth);
        AddIcon("\uE76C", 13, new Box(Fold - 54, 22, 30, 30), () => TurnTo(1), "Later", isEnabled: () => View.Month < LastMonth);
    }

    /// <summary>Words that open a menu, with the small arrow that says so.</summary>
    private void WriteWithArrow(Canvas canvas, string words, Item item, float size)
    {
        using var block = Text.CreateFitting(words, Text.Interface, size, 13, Weight.Semibold, item.Box.Width - 20);
        canvas.Text(block, new Vector2(item.Box.X, item.Box.Y + ((item.Box.Height - block.Height) / 2)), Palette.Text);
        using var arrow = Text.Create("\uE70D", Text.Icons, 9.5f, Weight.Regular, 20, 1);
        canvas.Text(
            arrow,
            new Vector2(
                item.Box.X + MathF.Min(block.Width, item.Box.Width - 20) + 7,
                item.Box.Y + ((item.Box.Height - arrow.Height) / 2) + 2
            ),
            Palette.Text.WithAlpha(item == Hovered ? 1 : 0.6)
        );
    }

    private void ChooseMonth() =>
        ShowMenu([
            .. Sessions
                .GroupBy(static session => StudyDay.FirstOfMonth(session.Day))
                .OrderByDescending(static month => month.Key)
                .GroupBy(static month => month.Key.Year)
                .Select(year => new MenuEntry(
                    year.Key.ToString(CultureInfo.InvariantCulture),
                    Children:
                    [
                        .. year.Select(month => new MenuEntry(
                            $"{month.Key.ToString("MMMM", CultureInfo.InvariantCulture)}, {StudyFace.Total(StudyBook.Total(month))}",
                            () => TurnTo(month.Key),
                            month.Key == View.Month
                        )),
                    ]
                )),
        ]);

    private IEnumerable<DateOnly> DaysInMonth() =>
        Enumerable.Range(0, DateTime.DaysInMonth(View.Month.Year, View.Month.Month)).Select(View.Month.AddDays);

    private Box BoxOf(DateOnly day)
    {
        var lead = ((int)View.Month.DayOfWeek + 6) % 7;
        var place = lead + day.Day - 1;
        return new Box(GridX + (place % 7 * CellWidth), GridY + (place / 7 * CellHeight), CellWidth, CellHeight - 2);
    }

    private void AddDays()
    {
        var inMonth = Sessions.Where(new Period(Stretch.Month, View.Month).Contains).OrderBy(static session => session.Started).ToList();

        // Within one book all would have the same colour, so there the music gives it, like on the edge of the book.
        var shades = View.Subject is null
            ? [.. inMonth.Select(session => Cloth.Mark(Cloth.HueOf(Book, session.Subject), Palette.IsLight))]
            : TabColours.For(inMonth);
        var byDay = inMonth.Zip(shades).ToLookup(static entry => entry.First.Day);
        foreach (var day in DaysInMonth())
        {
            var sessions = byDay[day].ToList();
            var total = StudyBook.Total(sessions.Select(static entry => entry.First));
            Items.Add(
                new Item(BoxOf(day), () => ChooseDay(day), (canvas, item) => DrawDay(canvas, item, day, sessions))
                {
                    IsEnabled = () => sessions.Count > 0,
                    Tip = sessions.Count == 0 ? null : $"{new Period(Stretch.Day, day).Name}, {StudyFace.Total(total)}",
                }
            );
        }
    }

    private void ChooseDay(DateOnly day) =>
        Show(View.Period == new Period(Stretch.Day, day) ? new Period(Stretch.Month, day) : new Period(Stretch.Day, day));

    private void DrawDay(Canvas canvas, Item item, DateOnly day, List<(StudySession Session, Shade Shade)> sessions)
    {
        var box = item.Box;
        if (item == Hovered && sessions.Count > 0)
        {
            canvas.Box(box.Shrink(1), 8, Palette.Text.WithAlpha(0.06));
        }

        var isToday = day == Today;
        var ink = Palette.Text.WithAlpha(
            isToday ? 1
            : sessions.Count > 0 ? 0.85
            : Palette.Strength(0.42f)
        );
        using (
            var number = Text.Create(
                day.Day.ToString(CultureInfo.InvariantCulture),
                Text.Interface,
                12,
                isToday ? Weight.Semibold : Weight.Regular,
                24,
                1
            )
        )
        {
            var at = new Vector2(box.X + 6, box.Y + 11 - (number.Height / 2));
            if (isToday)
            {
                const float radius = 9;
                canvas.Box(new Box(at.X + (number.Width / 2) - radius, box.Y + 11 - radius, radius * 2, radius * 2), radius, Palette.Text);
                ink = Palette.Surface;
            }

            canvas.Text(number, at, ink);
        }

        // One piece for each session, the first at the top, as long as it took.
        const float room = 29;
        const float gap = 1.5f;
        var height = MathF.Min(6, (room - (gap * (sessions.Count - 1))) / Math.Max(1, sessions.Count));
        var y = box.Y + 21;
        foreach (var (session, shade) in sessions)
        {
            var width = 9 + ((CellWidth - 20) * (float)Math.Min(1, session.Length.TotalHours / 2));
            canvas.Tab(new Box(box.X + 6, y, width, height), height / 2.6f, shade);
            y += height + gap;
        }
    }

    private void AddStretches()
    {
        var x = RightX - 8;
        foreach (
            var (stretch, width) in ((Stretch, float)[])[(Stretch.Day, 43), (Stretch.Week, 51), (Stretch.Month, 58), (Stretch.All, 38)]
        )
        {
            var box = new Box(x, 24, width, 26);
            Items.Add(
                new Item(
                    box,
                    () => Show(new Period(stretch, View.Period.Stretch == Stretch.All ? LastDay() : View.Period.Day)),
                    (canvas, item) =>
                    {
                        var isChosen = View.Period.Stretch == stretch;
                        if (isChosen || item == Hovered)
                        {
                            canvas.Box(box, 13, Palette.Text.WithAlpha(isChosen ? 0.1 : 0.05));
                        }

                        WriteCentred(
                            canvas,
                            stretch.ToString(),
                            box,
                            Palette.Text.WithAlpha(isChosen ? 1 : Palette.Strength(0.66f)),
                            13,
                            isChosen ? Weight.Semibold : Weight.Regular
                        );
                    }
                )
            );
            x += width;
        }

        DateOnly LastDay() =>
            Sessions
                .Where(new Period(Stretch.Month, View.Month).Contains)
                .Select(static session => session.Day)
                .DefaultIfEmpty(View.Month)
                .Max();
    }

    private void AddSubjectChoice(float y)
    {
        var name = NameOf(View.Subject);
        Items.Add(
            new Item(new Box(RightX, y, RightWidth, 24), ChooseSubject, (canvas, item) => WriteWithArrow(canvas, name, item, 16))
            {
                Tip = "Choose another subject",
                Subject = _recap,
            }
        );
    }

    private static string NameOf(string? subject) =>
        subject switch
        {
            null => "studying",
            "" => "anything else",
            _ => subject,
        };

    private void ChooseSubject()
    {
        var away = Book.Subjects.Where(static subject => subject.IsAway).Select(Entry).ToList();
        ShowMenu([
            new("Everything", () => Choose(null), View.Subject is null),
            .. Book.OnDesk.Select(Entry),
            .. Book.SessionsOf(string.Empty).Any()
                ? [new MenuEntry("Anything else", () => Choose(string.Empty), View.Subject?.Length == 0)]
                : Array.Empty<MenuEntry>(),
            .. away.Count > 0 ? [new MenuEntry("Put away", Children: away)] : Array.Empty<MenuEntry>(),
        ]);

        MenuEntry Entry(Subject subject) =>
            new(
                PopupMenu.Plain(subject.Name),
                () => Choose(subject.Name),
                subject.Name.Equals(View.Subject, StringComparison.OrdinalIgnoreCase)
            );

        // The same time in another book, if there is anything in it then.
        void Choose(string? subject)
        {
            var view = View with { Subject = subject };
            Show(Recap.Of(Book, view.Period, subject).Sessions.Count > 0 ? view : ViewOf(Book, subject));
        }
    }

    /// <summary>The hours of each subject. Pressing one opens its book at the same place.</summary>
    private void AddSubjects()
    {
        var subjects = _recap.BySubject;
        var y = ListY;
        foreach (var (subject, total) in subjects.Take(subjects.Count > MostRows ? MostRows - 1 : MostRows))
        {
            AddRow(
                y,
                Cloth.Mark(Cloth.HueOf(Book, subject), Palette.IsLight),
                NameOf(subject),
                StudyFace.Total(total),
                () => Show(View with { Subject = subject }),
                null,
                null
            );
            y += RowHeight;
        }

        if (subjects.Count > MostRows)
        {
            Items.Add(
                new Item(new Box(RightX - 6, y, RightWidth + 12, RowHeight), ChooseSubject, (canvas, item) =>
                    Write(
                        canvas,
                        $"and {subjects.Count - MostRows + 1} more",
                        new Box(RightX, y, RightWidth, RowHeight),
                        item == Hovered ? Palette.Text : Quiet,
                        13
                    )
                )
            );
        }
    }

    /// <summary>The sessions of one day, each with its own time.</summary>
    private void AddSessions()
    {
        var sessions = _recap.Sessions;
        var y = ListY;
        foreach (var session in sessions.Take(sessions.Count > MostRows ? MostRows - 1 : MostRows))
        {
            var name = View.Subject is null ? $"{session.Started:H:mm}  {NameOf(session.Subject)}" : $"{session.Started:H:mm}";
            AddRow(
                y,
                Cloth.Mark(Cloth.HueOf(Book, session.Subject), Palette.IsLight),
                name,
                StudyFace.Total(session.Length),
                () => _host.OpenSession(session),
                "Open this session",
                session
            );
            y += RowHeight;
        }

        if (sessions.Count > MostRows)
        {
            Items.Add(
                new Item(new Box(RightX - 6, y, RightWidth + 12, RowHeight), OpenRest, (canvas, item) =>
                    Write(
                        canvas,
                        $"and {sessions.Count - MostRows + 1} more",
                        new Box(RightX, y, RightWidth, RowHeight),
                        item == Hovered ? Palette.Text : Quiet,
                        13
                    )
                )
            );
        }

        void OpenRest() =>
            ShowMenu([
                .. sessions
                    .Skip(MostRows - 1)
                    .Select(session => new MenuEntry($"{session.Started:H:mm}, {StudyFace.Total(session.Length)}", () =>
                        _host.OpenSession(session)
                    )),
            ]);
    }

    private void AddRow(float y, Shade shade, string name, string value, Action press, string? tip, object? subject) =>
        Items.Add(new Item(new Box(RightX - 6, y, RightWidth + 12, RowHeight - 1), press, (canvas, item) =>
            {
                if (item == Hovered)
                {
                    canvas.Box(item.Box, 7, Palette.Text.WithAlpha(0.07));
                }

                canvas.Tab(new Box(RightX, y + 6, 6, RowHeight - 13), 2, shade);
                using var time = Text.Create(value, Text.Interface, 13, Weight.Regular, 90, 1);
                canvas.Text(time, new Vector2(RightX + RightWidth - time.Width, y + ((RowHeight - 1 - time.Height) / 2)), Quiet);
                Write(canvas, name, new Box(RightX + 14, y, RightWidth - 14 - time.Width - 8, RowHeight - 1), Palette.Text, 13.5f);
            }) { Tip = tip, Subject = subject });

    /// <summary>The soundtrack: a tab for every song, as wide as those on the page of a session.</summary>
    private void AddSongs()
    {
        var tabs = _recap.Tabs;
        var shades = TabColours.For(tabs);
        var places = TabEdge.Share([.. tabs.Select(static tab => tab.Seconds)], PanelHeight - 32, LeastTab);
        var showsArtists = tabs.Count * (LeastTab + TabEdge.Gap) <= PanelHeight - 32 + TabEdge.Gap;
        for (var i = 0; i < tabs.Count; i++)
        {
            var (song, shade) = (tabs[i], shades[i]);
            var box = new Box(CoverWidth - 5, 16 + places[i].Start, PageLayout.Uneven(i, TabReach - 22, 7), places[i].Length);
            var known = _recap.Soundtrack.Songs.FirstOrDefault(other => other.Key == SongNames.KeyOf(song.Title, song.Artist));
            var length = StudyFace.Total(TimeSpan.FromSeconds(song.Seconds));
            Items.Add(
                new Item(
                    box,
                    static () => { },
                    (canvas, item) =>
                        SessionPage.DrawTab(
                            canvas,
                            Text,
                            song,
                            item == Hovered ? box with { Width = box.Width + 5 } : box,
                            new Box(box.X + 15, box.Y, box.Width - 25, box.Height),
                            shade,
                            showsArtists
                        )
                )
                {
                    IsButton = false,
                    TakesFocus = false,
                    Subject = song,
                    Tip =
                        $"{song.Title}{(song.Artist.Length > 0 ? ", " + song.Artist : string.Empty)}, {length}{(known is { Sessions: > 1 } ? $" in {known.Sessions} sessions" : string.Empty)}",
                }
            );
        }
    }
}
