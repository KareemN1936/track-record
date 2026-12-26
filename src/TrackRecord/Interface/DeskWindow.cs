using System.Globalization;
using System.Numerics;
using TrackRecord.Platform;
using TrackRecord.Rendering;
using TrackRecord.Study;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace TrackRecord.Interface;

/// <summary>What the desk can read and change.</summary>
internal interface IDeskHost
{
    StudyBook Book { get; }

    Palette Palette { get; }

    /// <summary>Whether Ctrl+Alt shortcuts are on, so the desk only mentions them then.</summary>
    bool HasShortcuts { get; }

    void Change(StudyBook book);

    void Rename(string subject, string name);

    void Start();

    void OpenSession(StudySession session);

    /// <summary>Opens the book of a subject, or of all subjects, to look back.</summary>
    void OpenBook(string? subject, Period? period = null);

    /// <summary>Keeps time that was studied without the timer, up to this moment.</summary>
    /// <returns>The session, or null if one is running.</returns>
    StudySession? AddPast(int minutes);

    /// <summary>Takes back time that was just added.</summary>
    void TakeBack(StudySession added);

    void PutAway(string subject);

    /// <summary>What to say if the sessions could not be read, or null.</summary>
    string? Trouble { get; }

    void OpenOptions();
}

/// <summary>
/// Where a session starts: one book for each subject, with a tab for every session so far. Choosing a book is choosing
/// the subject.
/// </summary>
internal sealed class DeskWindow : PanelWindow
{
    private const float PanelWidth = 720;
    private const float PanelHeight = 440;
    private const float Edge = 28;

    /// <summary>What the books stand on.</summary>
    private const float Shelf = 322;
    private const float BookGap = 11;
    private const int MostBooks = 4;
    private const float SlotWidth = 40;
    private const int MostInMenu = 20;

    /// <summary>How thick the pages of a book can get. A hundred hours fill it.</summary>
    private const float MostPages = 11;

    /// <summary>The line the large number stands on.</summary>
    private const float Baseline = 411;
    private const float LargeNumber = 78;
    private const float SmallNumber = 25;

    /// <summary>Where the break starts, unless a long focus time needs the room.</summary>
    private const float BreakX = 300;

    private const float DayWidth = 14;
    private const float DayStep = 19;
    private const float DayHeight = 40;
    private const float DayBase = 68;
    private const float WeekX = PanelWidth - Edge - 28 - 18 - (7 * DayStep) + (DayStep - DayWidth);

    private static readonly Vector2 Chosen = new(142, 206);
    private static readonly Vector2 Other = new(104, 168);

    /// <summary>The one loud thing on the desk, in the colour of the logo.</summary>
    private static readonly Shade Brand = new(0xFE / 255f, 0x77 / 255f, 0x3D / 255f);
    private static readonly Shade BrandInk = new(0.13f, 0.07f, 0.04f);

    private readonly IDeskHost _host;
    private readonly List<(Box Box, bool IsChosen)> _standing = [];

    /// <summary>The first book in view.</summary>
    private int _first;

    /// <summary>Where the break starts now.</summary>
    private float _breakX = BreakX;

    /// <summary>The name being typed, or null.</summary>
    private string? _typed;

    /// <summary>The subject that gets the typed name, or null for a new one.</summary>
    private string? _renamed;

    /// <summary>Time that was just added by hand, to take it back.</summary>
    private StudySession? _added;

    private readonly DeskNote? _note;

    public DeskWindow(GraphicsDevice device, TextEngine text, Motion motion, IDeskHost host, PanelPlace place)
        : base(device, text, motion, "Track Record desk", new Vector2(PanelWidth, PanelHeight))
    {
        _host = host;
        _note = host.Trouble is { } trouble ? new DeskNote(trouble) : DeskNote.Of(host.Book, DateTimeOffset.Now);
        Show(Book.Chosen);
        AddItems();
        Open(place);
    }

    protected override Palette Palette => _host.Palette;

    private StudyBook Book => _host.Book;

    /// <summary>Every subject, then studying without one. The place for a new subject comes after them.</summary>
    private IReadOnlyList<Subject> Books => [.. Book.OnDesk, new Subject()];

    private bool IsAdding => _typed is not null && _renamed is null;

    /// <summary>The place for a new subject is always there. It is only as wide as a book while its name is typed.</summary>
    private int BooksInView => IsAdding ? MostBooks - 1 : MostBooks;

    private Shade Quiet => Palette.Text.WithAlpha(Palette.Strength(0.66f));

    protected override void Draw(Canvas canvas)
    {
        Write(
            canvas,
            "What are you studying?",
            new Box(Edge + 32, _note is null ? 26 : 20, 340, 32),
            Palette.Text,
            22,
            weight: Weight.Semibold
        );
        DrawWeek(canvas);
        foreach (var (box, isChosen) in _standing)
        {
            Stationery.BookShadow(canvas, box, isChosen);
        }

        // Whatever falls below the books falls on the front of the shelf.
        var board = new Box(Edge - 8, Shelf, PanelWidth - (2 * Edge) + 16, 7);
        canvas.Box(new Box(1, Shelf, PanelWidth - 2, 34), 0, Palette.Surface);
        canvas.Texture(new Box(1, Shelf, PanelWidth - 2, 34), 0, Texture.Paper, Palette.IsLight ? 0.03f : 0.06f);
        canvas.Fade(
            new Box(board.X + 3, board.Bottom, board.Width - 6, 9),
            Shade.Black.WithAlpha(Palette.IsLight ? 0.1 : 0.4),
            Shade.Black.WithAlpha(0),
            isDown: true
        );
        canvas.Box(board, 1.5f, Wood(0.07));
        canvas.Line(
            new Vector2(board.X, board.Y + 0.5f),
            new Vector2(board.Right, board.Y + 0.5f),
            1,
            Wood(Palette.IsLight ? -0.03 : 0.16)
        );

        if (Book.Sessions.Count == 0 && Books.Count == 1 && !IsAdding)
        {
            using var hint = Text.Create(
                "Every song you study to becomes a coloured tab on the page of that session, "
                    + "and every session a tab on its book. Yours starts with the first.",
                Text.Interface,
                14.5f,
                Weight.Regular,
                290
            );
            var x = _standing[0].Box.Right + BookGap + Other.X + 62;
            Logo.Draw(canvas, new Box(x, Shelf - 190, 68, 68), !Palette.IsLight);
            canvas.Text(hint, new Vector2(x, Shelf - 104), Quiet);
        }

        // Darker than the panel on a light one, lighter on a dark one.
        Shade Wood(double by)
        {
            var (lightness, chroma, hue) = Palette.Surface.ToOklch();
            return Shade.FromOklch(lightness + (Palette.IsLight ? -by : by), chroma * 1.4, hue);
        }
    }

    /// <summary>The week at a glance: a small stack for each day, with a piece for each session.</summary>
    private void DrawWeek(Canvas canvas)
    {
        var now = DateTimeOffset.Now;
        var week = Book.ThisWeek(now);
        if (week < StudyTimer.ShortestSession)
        {
            return;
        }

        var right = WeekX - 16;
        Write(canvas, "This week", new Box(right - 140, 27, 140, 18), Quiet, 13, alignRight: true);
        Write(
            canvas,
            StudyFace.Total(week),
            new Box(right - 140, 45, 140, 22),
            Palette.Text,
            15.5f,
            alignRight: true,
            weight: Weight.Semibold
        );
        var days = Book.DaysOfWeek(now);
        var hours = Math.Max(2, days.Max(static day => day.Sum(static session => session.Length.TotalHours)));

        // One line for the whole week: a mark below every single day would point at the empty ones.
        canvas.Box(new Box(WeekX, DayBase, (7 * DayStep) - DayStep + DayWidth, 1.5f), 0.75f, Palette.Text.WithAlpha(0.2));
        for (var i = 0; i < days.Count; i++)
        {
            var x = WeekX + (i * DayStep);
            // The colours of the books that stand below.
            var shades = days[i].Select(session => Cloth.Mark(Cloth.HueOf(Book, session.Subject), Palette.IsLight)).ToList();
            var y = DayBase - 2;
            for (var part = 0; part < shades.Count; part++)
            {
                var height = MathF.Max(3, (float)(days[i][part].Length.TotalHours / hours * DayHeight) - 1.5f);
                y -= height;
                canvas.Box(new Box(x, y, DayWidth, height), MathF.Min(2, height / 2), shades[part]);
                y -= 1.5f;
            }
        }
    }

    protected override bool OnKey(VIRTUAL_KEY key)
    {
        if (_typed is null)
        {
            if (key == VIRTUAL_KEY.VK_RETURN && !ShowsFocus)
            {
                _host.Start();
                return true;
            }

            return false;
        }

        switch (key)
        {
            case VIRTUAL_KEY.VK_RETURN:
                FinishTyping();
                break;
            case VIRTUAL_KEY.VK_ESCAPE:
                StopTyping();
                break;
        }

        return true;
    }

    protected override void OnCharacter(char character)
    {
        if (_typed is null)
        {
            return;
        }

        if (character == '\b')
        {
            // An emoji is two characters that only make sense together.
            var isPair = _typed.Length > 1 && char.IsLowSurrogate(_typed[^1]);
            _typed = _typed.Length == 0 ? _typed : _typed[..^(isPair ? 2 : 1)];
        }
        else if (!char.IsControl(character) && _typed.Length < StudyBook.LongestName)
        {
            _typed += character;
        }

        Refresh();
    }

    /// <summary>Over the books the wheel looks for another one, below them it changes the time it is over.</summary>
    protected override void OnWheel(Vector2 at, float notches, bool control)
    {
        if (at.Y < Shelf)
        {
            Scroll(notches > 0 ? -1 : 1);
        }
        else if (at.X >= _breakX - 8)
        {
            Change(Book with { BreakMinutes = StudyLengths.NextBreak(Book.BreakMinutes, isLonger: notches > 0) });
        }
        else
        {
            Change(Book with { FocusMinutes = StudyLengths.Next(Book.FocusMinutes, isLonger: notches > 0) });
        }
    }

    protected override void OnItemMenu(Item item)
    {
        switch (item.Subject)
        {
            case Subject { Name.Length: > 0 } subject:
                var sessions = Book.SessionsOf(subject.Name).Count();
                ShowMenu([
                    .. OpenMenu(subject.Name),
                    new("Rename", () => StartTyping(subject.Name)),
                    new("Put away", () => PutAway(subject.Name)),
                    .. BringBackMenu(),
                    MenuEntry.Separator,
                    new(
                        "Delete",
                        Children:
                        [
                            new(
                                sessions == 0
                                    ? $"Delete {PopupMenu.Plain(subject.Name)}"
                                    : $"Delete {PopupMenu.Plain(subject.Name)} and its {Count(sessions)}",
                                () => Change(Book.Without(subject.Name))
                            ),
                        ]
                    ),
                ]);
                break;
            case Subject when Book.SessionsOf(string.Empty).Any():
                ShowMenu(OpenMenu(string.Empty));
                break;
            case StudySession session:
                ShowMenu([
                    new("Open", () => _host.OpenSession(session)),
                    new("Delete", Children: [new($"Delete this session of {session.Minutes} min", () => Change(Book.Without(session)))]),
                ]);
                break;
            case string when BringBackMenu().Count > 0:
                ShowMenu(BringBackMenu());
                break;
        }

        IReadOnlyList<MenuEntry> OpenMenu(string name)
        {
            var newest = Book.SessionsOf(name)
                .OrderByDescending(static session => session.Started)
                .Take(MostInMenu)
                .Select(session => new MenuEntry($"{SessionPage.DateOf(session, withTime: true)}, {StudyFace.Total(session.Length)}", () =>
                    _host.OpenSession(session)
                ))
                .ToList();
            return newest.Count == 0 ? [] : [new("Open the book", () => _host.OpenBook(name)), new("Last sessions", Children: newest)];
        }

        IReadOnlyList<MenuEntry> BringBackMenu()
        {
            var away = Book.Subjects.Where(static subject => subject.IsAway).ToList();
            return away.Count == 0
                ? []
                :
                [
                    new(
                        "Bring back",
                        Children: [.. away.Select(subject => new MenuEntry(PopupMenu.Plain(subject.Name), () => BringBack(subject.Name)))]
                    ),
                ];
        }

        static string Count(int sessions) => sessions == 1 ? "session" : $"{sessions} sessions";
    }

    private void PutAway(string subject)
    {
        _host.PutAway(subject);
        Show(Book.Chosen);
        Rebuild();
    }

    private void BringBack(string subject)
    {
        var book = Book.WithSubject(subject);
        Show(book.Chosen, book);
        Change(book);
    }

    private void AddItems()
    {
        Items.Clear();
        _standing.Clear();
        var books = Books;
        _first = Math.Clamp(_first, 0, Math.Max(0, books.Count - BooksInView));
        var x = Edge;
        for (var i = _first; i < Math.Min(books.Count, _first + BooksInView); i++)
        {
            x = AddBook(books[i], x) + BookGap;
        }

        AddNewBook(x);
        if (_first > 0)
        {
            AddArrow("\uE76B", new Box(1, Shelf - 104, 26, 44), -1);
        }

        if (_first + BooksInView < books.Count)
        {
            AddArrow("\uE76C", new Box(PanelWidth - 27, Shelf - 104, 26, 44), 1);
        }

        AddTimes();

        var start = new Box(PanelWidth - Edge - 160, Baseline - 62, 160, 56);
        Items.Add(new Item(start, Start, (canvas, item) =>
            {
                canvas.Shadow(start with { Y = start.Y + 3 }, 28, 10, item == Hovered ? 0.24f : 0.15f);
                canvas.Box(start, 28, Brand);
                canvas.Box(start, 28, Shade.White.WithAlpha(item == Hovered ? 0.14 : 0));
                WriteCentred(canvas, "Start", start, BrandInk, 17, Weight.Semibold);
            }) { Tip = _host.HasShortcuts ? "Ctrl + Alt + F also starts, pauses and continues" : null });

        AddDays();
        AddNote();
        AddPast();
        AddIcon("\uE72B", 17, new Box(Edge - 9, 26, 34, 34), Close, "Back");
        AddIcon("\uE713", 18, new Box(PanelWidth - Edge - 28, 26, 34, 34), _host.OpenOptions, "Options");
    }

    /// <summary>Enter and Escape do the same, but not everyone would guess that.</summary>
    private void AddTypingButtons(Box book, float margin, Shade ink)
    {
        var box = new Box(book.X + margin - 8, book.Bottom - 40, 30, 30);
        AddIcon("\uE73E", 14, box, FinishTyping, "Enter", ink, () => !string.IsNullOrWhiteSpace(_typed));
        AddIcon("\uE711", 13, box with { X = box.X + 34 }, StopTyping, "Escape", ink);
    }

    private void StopTyping()
    {
        // The place for a new subject is at the end of the shelf, which may be far from where the user was.
        if (IsAdding)
        {
            Show(Book.Chosen);
        }

        _typed = null;
        Rebuild();
    }

    /// <returns>Where the book and its tabs end.</returns>
    private float AddBook(Subject subject, float x)
    {
        const float reach = 20;
        var isChosen = Book.Chosen.Equals(subject.Name, StringComparison.OrdinalIgnoreCase);
        var size = isChosen ? Chosen : Other;
        var box = new Box(x, Shelf - size.Y, size.X, size.Y);
        _standing.Add((box, isChosen));
        var sessions = Book.SessionsOf(subject.Name).OrderBy(static session => session.Started).ToList();
        var total = TimeSpan.FromSeconds(sessions.Sum(static session => session.Length.TotalSeconds));
        var hue = Cloth.HueOf(subject);

        // The chosen book stands out by its strength, on a light desk as well as on a dark one.
        var isPale = !isChosen && Palette.IsLight;
        var cloth =
            isPale ? Shade.FromOklch(0.85, 0.05, hue)
            : Palette.IsLight ? Shade.FromOklch(0.42, 0.088, hue)
            : isChosen ? Shade.FromOklch(0.5, 0.11, hue)
            : Shade.FromOklch(0.33, 0.045, hue);
        var held = isPale ? Shade.FromOklch(0.8, 0.066, hue) : Shade.FromOklch(0.4, 0.06, hue);
        var ink = isPale ? Shade.FromOklch(0.27, 0.05, hue) : Shade.FromOklch(0.985, 0.012, hue);
        var margin = isChosen ? 24f : 20f;

        var isTyping = _typed is not null && _renamed == subject.Name && subject.Name.Length > 0;

        // Every hour adds paper. At first one can watch it grow, and a book of a whole semester is thick for good.
        var pages = total < StudyTimer.ShortestSession ? 0 : MathF.Min(MostPages, 1.5f + (0.95f * MathF.Sqrt((float)total.TotalHours)));
        var paper = Palette.IsLight ? Shade.FromOklch(0.97, 0.008, 1.4) : Shade.FromOklch(0.8, 0.012, 1.4);
        var edge = box.Right + pages;

        // The tabs come first, because they lie under the cover.
        var (first, places) = BookEdge.Place([.. sessions.Select(static session => session.Length)], size.Y - 20);
        var shades = TabColours.For(sessions);
        for (var i = 0; i < places.Count; i++)
        {
            var session = sessions[first + i];
            var shade = shades[first + i];
            var tab = new Box(
                edge,
                box.Y + 9 + places[i].Start,
                PageLayout.Uneven(first + i, reach - 8, 3.5f) + (isChosen ? 5 : 0),
                places[i].Length
            );
            Items.Add(
                new Item(
                    tab,
                    () => _host.OpenSession(session),
                    (canvas, item) => Stationery.Tab(canvas, item == Hovered ? tab with { Width = tab.Width + 4 } : tab, 3, shade, 8)
                )
                {
                    Subject = session,
                    TakesFocus = false,
                    Tip = $"{StudyFace.Total(session.Length)}, {SessionPage.DateOf(session, withTime: true)}",
                }
            );
        }

        Items.Add(
            new Item(
                box,
                () =>
                {
                    FinishTyping();
                    if (isChosen && sessions.Count > 0)
                    {
                        _host.OpenBook(subject.Name);
                        return;
                    }

                    Change(Book with { Chosen = subject.Name });
                },
                (canvas, item) =>
                {
                    Stationery.Pages(canvas, new Box(box.Right, box.Y + 4, pages, box.Height - 7), paper);
                    Stationery.Book(canvas, box, 6, item == Hovered && !isChosen ? held : cloth);
                    var title =
                        isTyping ? _typed!
                        : subject.Name.Length == 0 ? "Anything"
                        : subject.Name;
                    DrawTitle(
                        canvas,
                        title,
                        new Box(box.X + margin, box.Y + 16, box.Width - margin - 10, box.Height - 62),
                        ink,
                        isChosen ? 18.5f : 14.5f,
                        isTyping
                    );
                    if (!isTyping)
                    {
                        var foot = new Box(box.X + margin, box.Bottom - 34, box.Width - margin - 6, 20);
                        Write(
                            canvas,
                            total < StudyTimer.ShortestSession ? "New"
                                : total.TotalHours < 10 ? StudyFace.Total(total)
                                : $"{Math.Round(total.TotalHours)} h",
                            foot,
                            ink.WithAlpha(0.82),
                            isChosen ? 14 : 12.5f
                        );
                        if (isChosen && HourMarks.Reached(total) is var mark and > 0)
                        {
                            const float radius = 26;
                            Stationery.Seal(
                                canvas,
                                Text,
                                new Vector2(foot.X + radius, foot.Y - radius - 7),
                                radius,
                                mark,
                                new Palette(cloth, ink, ink.WithAlpha(isPale ? 0.75 : 0.85), isPale)
                            );
                        }

                        if (isChosen && sessions.Count > 0)
                        {
                            Write(
                                canvas,
                                "Open",
                                foot with
                                {
                                    Width = box.Right - 11 - foot.X,
                                },
                                ink.WithAlpha(item == Hovered ? 1 : 0.82),
                                13,
                                alignRight: true,
                                weight: Weight.Semibold
                            );
                        }
                    }
                }
            )
            {
                Subject = subject,
                Tip = isTyping || sessions.Count == 0 ? null : TipOf(subject.Name, isChosen),
            }
        );
        if (isTyping)
        {
            AddTypingButtons(box, margin, ink);
        }

        return edge + reach + (isChosen ? 4 : 0);
    }

    private string TipOf(string subject, bool isChosen)
    {
        var week = Book.ThisWeek(DateTimeOffset.Now, subject);
        var words = week < StudyTimer.ShortestSession ? "Not opened this week" : $"{StudyFace.Total(week)} this week";
        return isChosen
            ? (week < StudyTimer.ShortestSession ? "Click to open the book" : words + ". Click to open the book")
            : (week < StudyTimer.ShortestSession ? "Click to choose it" : words);
    }

    /// <summary>One line below the title. Most lead somewhere.</summary>
    private void AddNote()
    {
        if (_note is not { } note)
        {
            return;
        }

        var leads = note.Session is not null || note.Period is not null;
        var isTrouble = _host.Trouble is not null;
        // It ends where the week begins, and goes on in a second row if it must.
        const float most = WeekX - 16 - 128 - Edge - 32 - 24;
        float width;
        float height;
        using (var words = Text.Create(note.Text, Text.Interface, 13, Weight.Regular, most, 2))
        {
            width = MathF.Min(most, words.Width);
            height = words.Height + 4;
        }

        Items.Add(new Item(new Box(Edge + 32, 51, width + (leads ? 18 : 2), height), Open, (canvas, item) =>
            {
                var shade = isTrouble || (leads && item == Hovered) ? Palette.Text : Quiet;
                using (var words = Text.Create(note.Text, Text.Interface, 13, Weight.Regular, most, 2))
                {
                    canvas.Text(words, item.Box.Position + new Vector2(0, 2), shade);
                }

                if (leads)
                {
                    using var arrow = Text.Create("\uE76C", Text.Icons, 8.5f, Weight.Regular, 20, 1);
                    canvas.Text(
                        arrow,
                        new Vector2(item.Box.X + width + 6, item.Box.Y + ((item.Box.Height - arrow.Height) / 2) + 1.5f),
                        shade
                    );
                }
            }) { IsButton = leads, TakesFocus = leads });

        void Open()
        {
            if (note.Session is { } session)
            {
                _host.OpenSession(session);
            }
            else if (note.Period is { } period)
            {
                _host.OpenBook(null, period);
            }
        }
    }

    /// <summary>For the hour that was studied before anyone thought of the timer.</summary>
    private void AddPast()
    {
        var minutes = Book.FocusMinutes > 0 ? Book.FocusMinutes : 50;
        var (words, press) = _added is { } added
            ? (
                $"Added {added.Minutes} min. Undo",
                (Action)(
                    () =>
                    {
                        _added = null;
                        _host.TakeBack(added);
                        Rebuild();
                    }
                )
            )
            : ($"Forgot the timer? Add {minutes} min", () =>
            {
                FinishTyping();
                _added = _host.AddPast(minutes);
                Rebuild();
            });
        var box = new Box(PanelWidth - Edge - 170, Baseline + 3, 180, 22);
        Items.Add(
            new Item(box, press, (canvas, item) =>
                WriteCentred(canvas, words, box, item == Hovered ? Palette.Text : Quiet, 12.5f, Weight.Regular)
            )
            {
                Tip = _added is null ? "Counts the time until now, with the songs you just heard" : null,
            }
        );
    }

    private void AddNewBook(float x)
    {
        // Few books leave room to say in words what this is for.
        var isTyping = IsAdding;
        var isWide = isTyping || Books.Count < MostBooks;
        var box = new Box(x, Shelf - Other.Y, isWide ? Other.X : SlotWidth, Other.Y);
        Items.Add(
            new Item(
                box,
                () =>
                {
                    if (!isTyping)
                    {
                        AddSubject();
                    }
                },
                (canvas, item) =>
                {
                    canvas.Outline(
                        box,
                        6,
                        1.5f,
                        Palette.Text.WithAlpha(
                            isTyping ? 0.9
                            : item == Hovered ? 0.55
                            : 0.26
                        )
                    );
                    if (isTyping)
                    {
                        DrawTitle(
                            canvas,
                            _typed!,
                            new Box(box.X + 14, box.Y + 16, box.Width - 22, box.Height - 62),
                            Palette.Text,
                            14.5f,
                            isTyping: true
                        );
                        if (_typed!.Length == 0)
                        {
                            Write(
                                canvas,
                                "Name",
                                new Box(box.X + 19, box.Y + 16, 60, 20),
                                Palette.Text.WithAlpha(Palette.Strength(0.4f)),
                                14.5f
                            );
                        }
                    }
                    else
                    {
                        var shade = Palette.Text.WithAlpha(item == Hovered ? 1 : 0.7);
                        WriteCentred(canvas, "+", box with { Y = box.Y - (isWide ? 16 : 2) }, shade, 25, Weight.Regular);
                        if (isWide)
                        {
                            WriteCentred(canvas, "New subject", box with { Y = box.Y + 14 }, shade, 13);
                        }
                    }
                }
            )
            {
                Subject = "new",
                Tip = isWide ? null : "New subject",
            }
        );
        if (isTyping)
        {
            AddTypingButtons(box, 14, Palette.Text);
        }
    }

    /// <summary>How long to work and how long to rest, both in the same way.</summary>
    private void AddTimes()
    {
        var focus = Book.FocusMinutes;
        var end = AddTime(
            Edge,
            focus,
            StudyLengths.Around(focus),
            focus switch
            {
                0 => "no time limit",
                1 => "minute of focus",
                _ => "minutes of focus",
            },
            Palette.Text,
            minutes => Change(Book with { FocusMinutes = minutes }),
            static minutes => minutes == 0 ? "No limit: counts up until you finish" : $"{minutes} minutes, then your song may finish"
        );

        _breakX = MathF.Max(BreakX, end + 34);
        AddTime(
            _breakX,
            Book.BreakMinutes,
            StudyLengths.Breaks,
            Book.BreakMinutes == 1 ? "minute break" : "minutes break",
            Palette.Text.WithAlpha(Palette.Strength(0.64f)),
            minutes => Change(Book with { BreakMinutes = minutes }),
            static minutes => $"{minutes} minutes with your lyrics back"
        );
    }

    /// <summary>The chosen time is the large number. What it means stands beside it, above the other choices.</summary>
    /// <returns>Where all of it ends.</returns>
    private float AddTime(
        float x,
        int chosen,
        IReadOnlyList<int> choices,
        string meaning,
        Shade ink,
        Action<int> choose,
        Func<int, string> tip
    )
    {
        var width = AddNumber(x, chosen, LargeNumber, ink, static () => { }, chosen > 0 ? "Turn the wheel to change it" : tip(0));
        var beside = x + width + 16;
        float end;
        using (var words = Text.Create(meaning, Text.Interface, 14, Weight.Semibold, 200, 1))
        {
            end = beside + words.Width;
        }

        Items.Add(
            new Item(
                new Box(beside, Baseline - 58, end - beside + 4, 22),
                static () => { },
                (canvas, item) => Write(canvas, meaning, item.Box, Palette.Text, 14, weight: Weight.Semibold)
            )
            {
                IsButton = false,
                TakesFocus = false,
            }
        );
        var at = beside;
        foreach (var minutes in choices.Where(minutes => minutes != chosen))
        {
            at +=
                AddNumber(at, minutes, SmallNumber, Palette.Text.WithAlpha(Palette.Strength(0.45f)), () => choose(minutes), tip(minutes))
                + 18;
        }

        return MathF.Max(end, at - 18);
    }

    /// <returns>How wide the number is.</returns>
    private float AddNumber(float x, int minutes, float size, Shade ink, Action press, string tip)
    {
        var isLarge = size > SmallNumber;
        var label = minutes == 0 ? "\u221E" : $"{minutes}";
        float width,
            lean;
        using (var block = Text.CreateNumber(label, Text.Interface, size))
        {
            (width, lean) = (block.Width - (2 * block.Lean), block.Lean);
        }

        var box = isLarge ? new Box(x - 6, Baseline - 62, width + 12, 68) : new Box(x - 9, Baseline - 28, width + 18, 36);
        Items.Add(
            new Item(box, press, (canvas, item) =>
            {
                using var number = Text.CreateNumber(label, Text.Interface, size);
                canvas.Text(number, new Vector2(x - lean, Baseline - size), !isLarge && item == Hovered ? Palette.Text : ink);
            })
            {
                IsButton = !isLarge,
                TakesFocus = !isLarge,
                Tip = tip,
            }
        );
        return width;
    }

    /// <summary>The stacks of the week say how long each day was.</summary>
    private void AddDays()
    {
        var now = DateTimeOffset.Now;
        if (Book.ThisWeek(now) < StudyTimer.ShortestSession)
        {
            return;
        }

        var days = Book.DaysOfWeek(now);
        var monday = StudyDay.MondayOf(StudyDay.Of(now));
        for (var i = 0; i < days.Count; i++)
        {
            var name = CultureInfo.InvariantCulture.DateTimeFormat.GetDayName((DayOfWeek)((i + 1) % 7));
            var day = monday.AddDays(i);
            Items.Add(
                new Item(
                    new Box(WeekX + (i * DayStep) - 2, DayBase - DayHeight - 6, DayStep, DayHeight + 12),
                    () => _host.OpenBook(null, new Period(Stretch.Day, day)),
                    (canvas, item) =>
                    {
                        if (item == Hovered)
                        {
                            canvas.Box(item.Box, 4, Palette.Text.WithAlpha(0.08));
                        }
                    }
                )
                {
                    IsEnabled = () => days[day.DayNumber - monday.DayNumber].Count > 0,
                    TakesFocus = false,
                    Tip = $"{name}, {StudyFace.Total(StudyBook.Total(days[i]))}",
                }
            );
        }

        Items.Add(
            new Item(
                new Box(WeekX - 16 - 128, 22, 134, 50),
                () => _host.OpenBook(null, new Period(Stretch.Week, monday)),
                (canvas, item) =>
                {
                    if (item == Hovered)
                    {
                        canvas.Box(item.Box, 8, Palette.Text.WithAlpha(0.06));
                    }
                }
            )
            {
                Tip = "Look back",
            }
        );
    }

    /// <summary>A long name first gets smaller letters and only then an ellipsis.</summary>
    private void DrawTitle(Canvas canvas, string title, Box room, Shade shade, float size, bool isTyping)
    {
        var block = Text.Create(title, Text.Interface, size, Weight.Semibold, room.Width);
        while ((block.Height > room.Height || block.LongestWord > room.Width) && size > 11)
        {
            size -= 0.5f;
            block.Dispose();
            block = Text.Create(title, Text.Interface, size, Weight.Semibold, room.Width);
        }

        canvas.Text(block, room.Position, shade);
        if (isTyping)
        {
            var caret = room.Position + block.End;
            canvas.Line(
                new Vector2(caret.X + 1.5f, caret.Y + (size * 0.2f)),
                new Vector2(caret.X + 1.5f, caret.Y + (size * 1.2f)),
                1.5f,
                shade
            );
        }

        block.Dispose();
    }

    private void AddArrow(string icon, Box box, int step) =>
        Items.Add(
            new Item(
                box,
                () => Scroll(step),
                (canvas, item) =>
                {
                    using var glyph = Text.Create(icon, Text.Icons, 14, Weight.Regular, box.Width, 1);
                    canvas.Text(
                        glyph,
                        new Vector2(box.X + ((box.Width - glyph.Width) / 2), box.Y + ((box.Height - 14) / 2)),
                        Palette.Text.WithAlpha(item == Hovered ? 1 : 0.62)
                    );
                }
            )
            {
                Tip = step < 0 ? "Earlier subjects" : "More subjects",
            }
        );

    private void AddSubject()
    {
        _first = int.MaxValue;
        _renamed = null;
        _typed = string.Empty;
        Rebuild();
    }

    private void StartTyping(string? renamed)
    {
        _renamed = renamed;
        _typed = renamed ?? string.Empty;
        Rebuild();
    }

    private void Start()
    {
        FinishTyping();
        _host.Start();
    }

    private void FinishTyping()
    {
        if (_typed is not { } name)
        {
            return;
        }

        _typed = null;
        if (_renamed is not null)
        {
            _host.Rename(_renamed, name);
            Rebuild();
            return;
        }

        var book = Book.WithSubject(name);
        Show(book.Chosen, book);
        Change(book);
    }

    private void Change(StudyBook book)
    {
        _host.Change(book);
        Rebuild();
    }

    private void Rebuild()
    {
        AddItems();
        Refresh();
    }

    private void Scroll(int step)
    {
        var last = Math.Max(0, Books.Count - BooksInView);
        var first = Math.Clamp(_first + step, 0, last);
        if (first != _first)
        {
            _first = first;
            Rebuild();
        }
    }

    /// <summary>Makes sure this book is in view.</summary>
    private void Show(string subject, StudyBook? book = null)
    {
        var subjects = (book ?? Book).OnDesk.ToList();
        var index = subjects.Count;
        for (var i = 0; i < subjects.Count; i++)
        {
            if (subjects[i].Name.Equals(subject, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
            }
        }

        _first = Math.Clamp(_first, Math.Max(0, index - MostBooks + 1), index);
    }
}
