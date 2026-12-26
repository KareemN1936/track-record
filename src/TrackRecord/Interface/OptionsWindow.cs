using System.Numerics;
using TrackRecord.Learning;
using TrackRecord.Lyrics;
using TrackRecord.Platform;
using TrackRecord.Rendering;
using TrackRecord.Settings;

namespace TrackRecord.Interface;

/// <summary>The pages of the options, in the order of their tabs.</summary>
internal enum OptionsPage
{
    Look,
    General,
    Lyrics,
    Shortcuts,
    Backup,
}

/// <summary>
/// The options, on five pages with a tab each. Every change applies to the overlay at once, so the overlay itself is
/// the preview.
/// </summary>
internal sealed class OptionsWindow : PanelWindow
{
    private const float PageWidth = 452;
    private const float PageHeight = 396;
    private const float TabReach = 104;
    private const float TabHeight = 44;
    private const float Edge = 28;
    private const float Inside = PageWidth - (2 * Edge);
    private const float TileHeight = 58;
    private const float Row = 36;

    /// <summary>Where the controls for a song start, right of what they are for.</summary>
    private const float ControlsX = Edge + 108;

    /// <summary>Room for the words behind a slider with stops.</summary>
    private const float MeaningWidth = 90;

    /// <summary>Where the first shortcut stands, below the switch for all of them.</summary>
    private const float FirstKey = Edge + 48;

    private const float KeyStep = 42;

    /// <summary>The buttons that save a copy and bring one back.</summary>
    private const float CopiesY = Edge + 96;

    /// <summary>Room for a key and the space after it.</summary>
    private const float KeyWidth = 38;

    /// <summary>The colours of the tabs that lead to the pages.</summary>
    private static readonly Shade[] TabShades =
    [
        new(0xFE / 255f, 0x9A / 255f, 0x6C / 255f),
        new(0x6F / 255f, 0xCB / 255f, 0xAE / 255f),
        new(0x7F / 255f, 0xA9 / 255f, 0xF2 / 255f),
        new(0xF2 / 255f, 0xC9 / 255f, 0x66 / 255f),
        new(0xC0 / 255f, 0xA6 / 255f, 0xF0 / 255f),
    ];

    private readonly IOptionsHost _host;
    private readonly Action? _back;
    private OptionsPage _page;
    private bool _hasCleared;
    private string? _saved;
    private string? _broughtBack;
    private bool _cannotCopy;

    public OptionsWindow(
        GraphicsDevice device,
        TextEngine text,
        Motion motion,
        IOptionsHost host,
        PanelPlace place,
        OptionsPage page,
        Action? back
    )
        : base(device, text, motion, "Track Record options", new Vector2(PageWidth + TabReach + 12, PageHeight))
    {
        _host = host;
        _page = page;
        _back = back;
        AddItems();
        Open(place);
    }

    protected override Palette Palette => _host.Palette;

    protected override void DrawSurface(Canvas canvas)
    {
        var page = new Box(0, 0, PageWidth, PageHeight);
        Stationery.Page(canvas, page, 16, Palette.Surface);
    }

    private void AddItems()
    {
        Items.Clear();
        AddTabs();
        switch (_page)
        {
            case OptionsPage.Look:
                AddLook();
                break;
            case OptionsPage.General:
                AddGeneral();
                break;
            case OptionsPage.Lyrics:
                AddLyrics();
                break;
            case OptionsPage.Backup:
                AddBackup();
                break;
            default:
                AddShortcuts();
                break;
        }

        AddWayBack();
    }

    /// <summary>A plain tab at the foot of the page, so that nobody has to know that Escape or a click elsewhere does it.</summary>
    private void AddWayBack()
    {
        var box = new Box(PageWidth, PageHeight - 24 - 38, TabReach - 10, 38);
        Items.Add(new Item(box, GoBack, (canvas, item) =>
            {
                var (lightness, chroma, hue) = Palette.Surface.ToOklch();
                var paper = Shade.FromOklch(Palette.IsLight ? lightness - 0.07 : lightness + 0.13, chroma, hue);
                var tab = item == Hovered ? box with { Width = box.Width + 5 } : box;
                Stationery.Tab(canvas, tab, 6, paper, 13);
                using var arrow = Text.Create(_back is null ? "\uE711" : "\uE72B", Text.Icons, 12, Weight.Regular, 20, 1);
                canvas.Text(
                    arrow,
                    new Vector2(tab.X + 16, tab.Y + ((tab.Height - arrow.Height) / 2) + IconDrop(12)),
                    Palette.Text.WithAlpha(0.85)
                );
                Write(canvas, _back is null ? "Close" : "Back", new Box(tab.X + 36, tab.Y, 60, tab.Height), Palette.Text, 13.5f);
            }) { Tip = _back is null ? null : "To the desk" });
    }

    private void GoBack()
    {
        Close();
        _back?.Invoke();
    }

    /// <summary>The page that is open has the tab that comes out furthest, like everywhere in this app.</summary>
    private void AddTabs()
    {
        foreach (var page in Enum.GetValues<OptionsPage>())
        {
            var shade = TabShades[(int)page];
            var isOpen = page == _page;
            var box = new Box(PageWidth, 24 + ((int)page * (TabHeight + 6)), isOpen ? TabReach + 8 : TabReach - 10, TabHeight);
            Items.Add(
                new Item(
                    box,
                    () =>
                    {
                        _page = page;
                        AddItems();
                    },
                    (canvas, item) =>
                    {
                        var tab = item == Hovered && !isOpen ? box with { Width = box.Width + 5 } : box;
                        Stationery.Tab(canvas, tab, 6, shade, 13);
                        Write(
                            canvas,
                            page.ToString(),
                            new Box(tab.X + 16, tab.Y, tab.Width - 20, tab.Height),
                            Stationery.InkOn(shade),
                            14.5f,
                            weight: isOpen ? Weight.Semibold : Weight.Regular
                        );
                    }
                )
            );
        }
    }

    private void Change(AppSettings settings) => _host.Change(settings.Checked());

    private void AddLook()
    {
        AppSettings Settings() => _host.Settings;
        var y = Edge + 24;
        AddTiles(
            y,
            Enum.GetValues<Shape>(),
            shape => _host.Shape == shape,
            _host.Resize,
            DrawShape,
            0,
            Inside,
            static shape => shape.ToString()
        );
        y += TileHeight + 48;

        const float half = (Inside - 20) / 2;
        AddTiles(
            y,
            Enum.GetValues<Theme>(),
            theme => Settings().Theme == theme,
            theme => Change(Settings() with { Theme = theme }),
            DrawTheme,
            0,
            half,
            static theme =>
                theme == Theme.Cover ? "The colour of the cover"
                : theme == Theme.Ink ? "Black"
                : "Light"
        );
        AddTiles(
            y,
            Enum.GetValues<Typeface>(),
            face => Settings().Typeface == face,
            face => Change(Settings() with { Typeface = face }),
            DrawTypeface,
            half + 20,
            half,
            static face => face.ToString()
        );
        y += TileHeight + 28;

        const double range = AppSettings.LargestText - AppSettings.SmallestText;
        AddSlider(
            y,
            "Text size",
            () => (float)((Settings().TextScale - AppSettings.SmallestText) / range),
            value => Change(Settings() with { TextScale = Math.Round(AppSettings.SmallestText + (value * range), 2) }),
            () => $"{Settings().TextScale * 100:0}%"
        );
        AddSlider(
            y + 40,
            "Background",
            () => (float)Settings().Backing,
            value => Change(Settings() with { Backing = Math.Round(value, 2) }),
            () => Settings().Backing < 0.01 ? "Off" : $"{Settings().Backing * 100:0}%",
            "Only what is behind the words"
        );

        const double faintest = AppSettings.LeastOpacity;
        AddSlider(
            y + 80,
            "Opacity",
            () => (float)((Settings().Opacity - faintest) / (1 - faintest)),
            value => Change(Settings() with { Opacity = Math.Round((faintest + (value * (1 - faintest))) * 20) / 20 }),
            () => $"{Settings().Opacity * 100:0}%",
            "The whole window. It turns solid when you point at it",
            0.05f / (1 - (float)faintest)
        );
    }

    private void AddGeneral()
    {
        const float step = 60;
        AppSettings Settings() => _host.Settings;
        var y = Edge - 8f;
        Add("Sound", "Two soft notes when a session or a break ends", () => _host.Sound, on => _host.Sound = on);
        Add(
            "Start with Windows",
            "Waits by the clock until you need it",
            () => _host.StartsWithWindows,
            on => _host.StartsWithWindows = on
        );
        Add(
            "Hide over fullscreen apps",
            "For films and games",
            () => Settings().HideInFullscreen,
            on => Change(Settings() with { HideInFullscreen = on })
        );
        Add(
            "Move out of the way by itself",
            "Goes to an empty edge when it covers something",
            () => Settings().MoveAside,
            on => Change(Settings() with { MoveAside = on })
        );

        void Add(string label, string meaning, Func<bool> isOn, Action<bool> set)
        {
            AddMeaningful(label, () => meaning, y, isOn, set);
            y += step;
        }
    }

    /// <summary>A switch with a second line that says what it is good for.</summary>
    private void AddMeaningful(string label, Func<string> meaning, float y, Func<bool> isOn, Action<bool> set) =>
        Items.Add(
            new Item(
                new Box(Edge - 8, y, Inside + 16, 54),
                () => set(!isOn()),
                (canvas, item) =>
                {
                    DrawToggle(canvas, item, string.Empty, isOn());
                    Write(canvas, label, new Box(Edge, item.Box.Y + 7, Inside - 60, 20), Palette.Text.WithAlpha(0.92), 14);
                    Write(
                        canvas,
                        meaning(),
                        new Box(Edge, item.Box.Y + 27, Inside - 60, 18),
                        Palette.Text.WithAlpha(Palette.Strength(0.62f)),
                        12.5f
                    );
                }
            )
        );

    /// <summary>
    /// Everything a shortcut does, with its key in front. What can be on or off is a switch; what happens once is a
    /// button. They work here even if the shortcuts themselves are switched off.
    /// </summary>
    private void AddShortcuts()
    {
        AppSettings Settings() => _host.Settings;
        AddToggle("Shortcuts with Ctrl + Alt", Edge - 6, () => Settings().Shortcuts, on => Change(Settings() with { Shortcuts = on }));

        var y = FirstKey;
        AddSwitch(
            () =>
                !_host.IsStudying ? "Study session"
                : _host.IsPaused ? "Study session, paused"
                : "Study session, running",
            () => _host.IsStudying && !_host.IsPaused,
            _host.ToggleStudying
        );
        AddSwitch(static () => "Show the small window", () => _host.ShowsOverlay, () => _host.ShowsOverlay = !_host.ShowsOverlay);
        AddSwitch(
            static () => "Let clicks pass through it",
            () => Settings().ClickThrough,
            () => Change(Settings() with { ClickThrough = !Settings().ClickThrough })
        );
        AddSwitch(
            static () => "Learn this song by heart",
            () => _host.LearningStep > 0,
            _host.ToggleLearning,
            () => _host.LearningStep is not null
        );

        AddButton(new Box(Edge + Inside - 84, y + 1, 84, 32), static () => "Move it", _host.FindClearSpot, () => _host.ShowsOverlay);
        AddTiming(Edge + KeyWidth + 92, y + KeyStep + 1);

        void AddSwitch(Func<string> label, Func<bool> isOn, Action press, Func<bool>? isEnabled = null)
        {
            var at = y;
            Items.Add(
                new Item(new Box(Edge - 8, at, Inside + 16, 34), press, (canvas, item) =>
                    DrawToggle(canvas, item, label(), isOn(), KeyWidth)
                )
                {
                    IsEnabled = isEnabled ?? (static () => true),
                }
            );
            y += KeyStep;
        }
    }

    /// <summary>What the app keeps, and the ways to keep it safe.</summary>
    private void AddBackup()
    {
        const float half = (Inside - 10) / 2;
        AppSettings Settings() => _host.Settings;
        AddButton(new Box(Edge, CopiesY, half, 36), () => _saved ?? "Save a copy\u2026", Save, static () => true);
        AddButton(
            new Box(Edge + half + 10, CopiesY, half, 36),
            () => _broughtBack ?? "Bring back a copy\u2026",
            BringBack,
            static () => true
        );
        AddMeaningful(
            "Also keep one in Documents",
            () => _cannotCopy ? "Not possible right now. Try again later" : "Fresh after every session",
            CopiesY + 92,
            () => Settings().CopyToDocuments,
            on =>
            {
                Change(Settings() with { CopyToDocuments = on });
                _cannotCopy = on && !Settings().CopyToDocuments;
            }
        );
        AddButton(new Box(Edge, PageHeight - Edge - 36, half, 36), static () => "Show the files", _host.OpenDataFolder, static () => true);
        if (_host.SongsLeftOut > 0)
        {
            AddButton(
                new Box(Edge + half + 10, PageHeight - Edge - 36, half, 36),
                () =>
                    _host.SongsLeftOut switch
                    {
                        0 => "Songs are back",
                        1 => "Bring back 1 hidden song",
                        var many => $"Bring back {many} hidden songs",
                    },
                _host.BringBackSongs,
                () => _host.SongsLeftOut > 0
            );
        }

        void Save() =>
            KeepOpen(() =>
            {
                if (FileDialog.Save(Handle, "Save a copy of your pages", $"Track Record {DateTime.Now:yyyy-MM-dd}") is { } path)
                {
                    _saved = _host.SaveCopy(path) ? "Saved" : "Could not save it";
                }
            });

        void BringBack() =>
            KeepOpen(() =>
            {
                if (FileDialog.Open(Handle, "Bring back a copy") is { } path)
                {
                    _broughtBack = _host.BringBack(path) switch
                    {
                        null => "That is not a copy",
                        0 => "You have all of it",
                        1 => "1 session came back",
                        var many => $"{many} sessions came back",
                    };
                }
            });
    }

    private void AddLyrics()
    {
        AppSettings Settings() => _host.Settings;
        var y = Edge + 24f;
        AddTiming(ControlsX, y);
        AddButton(
            new Box(ControlsX, y + 42, PageWidth - Edge - ControlsX, 32),
            () => _host.AlternativeLabel ?? "Try another",
            _host.TryAnother,
            () => _host.AlternativeLabel is not null
        );
        AddStops(ControlsX, y + 84, HiddenWords.LastStep + 1, 0, () => _host.LearningStep, _host.Learn, DescribeLearning);

        y += 164;
        AddToggle(
            "Show the cover when nobody sings",
            y,
            () => Settings().CoverMoments,
            on => Change(Settings() with { CoverMoments = on })
        );
        AddToggle("Lyrics for any music app", y + Row, () => Settings().AnyPlayer, on => Change(Settings() with { AnyPlayer = on }));
        AddButton(
            new Box(Edge, y + (2 * Row) + 10, 170, 32),
            () => _hasCleared ? "Saved lyrics cleared" : "Clear saved lyrics",
            ClearLyrics,
            static () => true
        );

        void ClearLyrics()
        {
            _host.ClearSavedLyrics();
            _hasCleared = true;
        }
    }

    private void AddTiming(float x, float y) =>
        AddStops(
            x,
            y,
            TimingStops.Count,
            TimingStops.InTime,
            () => _host.SongNudge is { } nudge ? TimingStops.PositionOf(nudge) : null,
            stop => _host.Nudge(TimingStops.At(stop) - (_host.SongNudge ?? 0)),
            DescribeNudge
        );

    /// <summary>A slider that only stops at its dots, with words behind it that say what the stop means.</summary>
    /// <param name="x">Where the slider starts.</param>
    /// <param name="y">The top of its row.</param>
    /// <param name="count">How many stops there are.</param>
    /// <param name="origin">The stop that changes nothing. The line is coloured from there.</param>
    /// <param name="position">Where the handle is, counted in stops, or null if there is nothing to set.</param>
    /// <param name="choose">Called when the handle reaches another stop.</param>
    /// <param name="meaning">The words behind the slider.</param>
    private void AddStops(float x, float y, int count, int origin, Func<float?> position, Action<int> choose, Func<string> meaning)
    {
        var box = new Box(x, y, PageWidth - Edge - MeaningWidth - x, 32);
        Items.Add(
            new Item(
                box,
                static () => { },
                (canvas, item) =>
                {
                    var palette = _host.Palette;
                    var strength = item.IsEnabled() ? 1 : 0.4;
                    var at = position() ?? origin;
                    var middle = box.Center.Y;
                    var faint = palette.Text.WithAlpha(0.24 * strength);
                    canvas.Box(new Box(X(0), middle - 1, X(count - 1) - X(0), 2), 1, faint);
                    if (item.IsEnabled())
                    {
                        canvas.Box(
                            new Box(X(MathF.Min(at, origin)), middle - 1.5f, X(MathF.Max(at, origin)) - X(MathF.Min(at, origin)), 3),
                            1.5f,
                            palette.Accent
                        );
                    }

                    for (var stop = 0; stop < count; stop++)
                    {
                        var isPassed = item.IsEnabled() && stop >= MathF.Min(at, origin) && stop <= MathF.Max(at, origin);
                        Dot(
                            X(stop),
                            stop == origin ? 4 : 2.5f,
                            isPassed ? palette.Accent : Mix(palette.Surface, palette.Text, 0.3 * strength)
                        );
                    }

                    Dot(X(at), item == Hovered ? 8 : 7, item.IsEnabled() ? palette.Text : Mix(palette.Surface, palette.Text, 0.3));
                    Write(
                        canvas,
                        meaning(),
                        new Box(PageWidth - Edge - MeaningWidth, y, MeaningWidth, 32),
                        palette.Text.WithAlpha(0.85 * strength),
                        alignRight: true
                    );

                    void Dot(float centre, float radius, Shade shade) =>
                        canvas.Box(new Box(centre - radius, middle - radius, radius * 2, radius * 2), radius, shade);
                }
            )
            {
                IsEnabled = () => position() is not null,
                Step = 1f / (count - 1),
                Value = () => (position() ?? origin) / (count - 1),
                Slide = value =>
                {
                    var stop = (int)MathF.Round(value * (count - 1), MidpointRounding.AwayFromZero);
                    if (position() != stop)
                    {
                        choose(stop);
                    }
                },
            }
        );

        float X(float stop) => box.X + 8 + ((box.Width - 16) * stop / (count - 1));

        static Shade Mix(Shade under, Shade over, double share) =>
            new(
                (float)(under.R + ((over.R - under.R) * share)),
                (float)(under.G + ((over.G - under.G) * share)),
                (float)(under.B + ((over.B - under.B) * share))
            );
    }

    private void AddToggle(string label, float y, Func<bool> isOn, Action<bool> set) =>
        Items.Add(
            new Item(
                new Box(Edge - 8, y, Inside + 16, Row - 2),
                () => set(!isOn()),
                (canvas, item) => DrawToggle(canvas, item, label, isOn())
            )
        );

    private void AddTiles<T>(
        float y,
        T[] values,
        Func<T, bool> isChosen,
        Action<T> choose,
        Action<Canvas, Box, T, Shade> draw,
        float x,
        float width,
        Func<T, string> tip
    )
    {
        var gap = values.Length > 3 ? 10 : 7;
        var tile = (width - (gap * (values.Length - 1))) / values.Length;
        for (var i = 0; i < values.Length; i++)
        {
            var value = values[i];
            var box = new Box(MathF.Round(Edge + x + (i * (tile + gap))), y, MathF.Floor(tile), TileHeight);
            Items.Add(
                new Item(
                    box,
                    () => choose(value),
                    (canvas, item) =>
                    {
                        var palette = _host.Palette;
                        var chosen = isChosen(value);
                        canvas.Box(box, 9, palette.Text.WithAlpha(item == Hovered ? 0.13 : 0.07));
                        draw(canvas, box, value, palette.Text.WithAlpha(chosen ? 1 : 0.7));
                        if (chosen)
                        {
                            canvas.Outline(box, 9, 2, palette.Accent);
                        }
                    }
                )
                {
                    Tip = tip(value),
                }
            );
        }
    }

    private void AddSlider(
        float y,
        string label,
        Func<float> value,
        Action<float> slide,
        Func<string> display,
        string? tip = null,
        float step = 0.05f
    )
    {
        var box = new Box(Edge + 96, y, Inside - 96 - 48, 30);
        Items.Add(
            new Item(
                box,
                static () => { },
                (canvas, item) =>
                {
                    var palette = _host.Palette;
                    Write(canvas, label, new Box(Edge, y, 92, 30), palette.Text.WithAlpha(0.88), 13.5f);
                    Write(canvas, display(), new Box(Edge + Inside - 44, y, 44, 30), palette.Text.WithAlpha(0.7), alignRight: true);
                    var middle = y + 15;
                    var left = box.X + 8;
                    var length = box.Width - 16;
                    var at = left + (length * value());
                    canvas.Box(new Box(left, middle - 2, length, 4), 2, palette.Text.WithAlpha(0.18));
                    canvas.Box(new Box(left, middle - 2, at - left, 4), 2, palette.Accent);
                    var radius = item == Hovered ? 8 : 7;
                    canvas.Box(new Box(at - radius, middle - radius, radius * 2, radius * 2), radius, palette.Text);
                }
            )
            {
                Slide = slide,
                Value = value,
                Step = step,
                Tip = tip,
            }
        );
    }

    private void AddButton(Box box, Func<string> label, Action press, Func<bool> isEnabled) =>
        Items.Add(new Item(box, press, (canvas, item) =>
            {
                var palette = _host.Palette;
                canvas.Box(box, 8, palette.Text.WithAlpha(item == Hovered ? 0.16 : 0.09));
                using var text = Text.Create(label(), Text.Interface, 13, Weight.Medium, box.Width, 1);
                canvas.Text(
                    text,
                    new Vector2(box.X + ((box.Width - text.Width) / 2), box.Y + ((box.Height - text.Height) / 2)),
                    palette.Text.WithAlpha(isEnabled() ? 0.95 : 0.35)
                );
            }) { IsEnabled = isEnabled });

    protected override void Draw(Canvas canvas)
    {
        var palette = _host.Palette;
        var plain = palette.Text.WithAlpha(0.88);
        switch (_page)
        {
            case OptionsPage.Look:
                const float second = Edge + 24 + TileHeight + 24;
                Label("Shape", Edge, Edge);
                Label("Colour", Edge, second);
                Label("Lettering", Edge + ((Inside - 20) / 2) + 20, second);
                break;
            case OptionsPage.General:
                break;
            case OptionsPage.Backup:
                var quiet = palette.Text.WithAlpha(palette.Strength(0.62f));
                Write(canvas, _host.Collected, new Box(Edge, Edge - 4, Inside, 28), palette.Text, 19, weight: Weight.Semibold);
                using (
                    var where = Text.Create(
                        (
                            _host.Settings.CopyToDocuments
                                ? "Kept on this PC, with a copy in your Documents"
                                : "Kept on this PC and nowhere else"
                        ) + ": when you studied, what for, and the names of the songs.",
                        Text.Interface,
                        13,
                        Weight.Regular,
                        Inside
                    )
                )
                {
                    canvas.Text(where, new Vector2(Edge, Edge + 30), quiet);
                }

                Write(
                    canvas,
                    "For a new PC, or just to be safe. Bringing one back only adds to this.",
                    new Box(Edge, CopiesY + 46, Inside, 20),
                    quiet,
                    12.5f
                );
                break;
            case OptionsPage.Shortcuts:
                canvas.Line(
                    new Vector2(Edge, FirstKey - 12.5f),
                    new Vector2(PageWidth - Edge, FirstKey - 12.5f),
                    1,
                    palette.Text.WithAlpha(0.12)
                );
                string[] keys = ["F", "L", "K", "H", "M", "\u2191\u2193"];
                for (var i = 0; i < keys.Length; i++)
                {
                    // The keys fade when they do nothing. What stands beside them still works.
                    var strength = _host.Settings.Shortcuts ? 1 : 0.4f;
                    var cap = new Box(Edge, FirstKey + (i * KeyStep) + 6, 27, 22);
                    canvas.Box(cap, 5, palette.Text.WithAlpha(0.1 * strength));
                    WriteCentred(canvas, keys[i], cap, palette.Text.WithAlpha(strength), 12, Weight.Semibold);
                }

                Write(canvas, "Find a clear spot", new Box(Edge + KeyWidth, FirstKey + (4 * KeyStep), 200, 34), plain, 13.5f);
                Write(canvas, "Lyrics timing", new Box(Edge + KeyWidth, FirstKey + (5 * KeyStep), 200, 34), plain, 13.5f);
                break;

            default:
                const float top = Edge + 24;
                Label("This song", Edge, Edge);
                Write(canvas, "Timing", new Box(Edge, top, 160, 32), plain, 13.5f);
                Write(canvas, "Wrong lyrics?", new Box(Edge, top + 42, 160, 32), plain, 13.5f);
                Write(canvas, "Learn by heart", new Box(Edge, top + 84, 160, 32), plain, 13.5f);
                Label("Every song", Edge, top + 142);
                Write(
                    canvas,
                    "Lyrics from LRCLIB. Unofficial and not affiliated with Spotify.",
                    new Box(Edge, PageHeight - 38, Inside, 20),
                    palette.Text.WithAlpha(palette.Strength(0.6f)),
                    12
                );
                break;
        }

        void Label(string text, float x, float y) =>
            Write(canvas, text, new Box(x, y, 200, 16), palette.Text.WithAlpha(palette.Strength(0.62f)), 12.5f);
    }

    private string DescribeLearning() =>
        _host.LearningStep switch
        {
            null => "\u2013",
            0 => "Off",
            HiddenWords.LastStep => "All hidden",
            { } step => $"{HiddenWords.ShareAt(step) * 100:0}% hidden",
        };

    private string DescribeNudge() =>
        _host.SongNudge switch
        {
            null => "\u2013",
            0 => "In time",
            > 0 and var late => $"{late / 1000.0:0.##} s later",
            var early => $"{-early / 1000.0:0.##} s sooner",
        };

    /// <summary>A tiny picture of each arrangement: a cover and its lines.</summary>
    private static void DrawShape(Canvas canvas, Box box, Shape shape, Shade shade)
    {
        var faint = shade.WithAlpha(shade.A * 0.45);
        var c = box.Center;
        switch (shape)
        {
            case Shape.Line:
                canvas.Box(new Box(c.X - 21, c.Y - 5, 10, 10), 2, shade);
                canvas.Box(new Box(c.X - 7, c.Y - 2, 28, 4), 2, shade);
                break;
            case Shape.Card:
                canvas.Box(new Box(c.X - 21, c.Y - 9, 18, 18), 3, shade);
                canvas.Box(new Box(c.X + 2, c.Y - 6, 19, 4), 2, shade);
                canvas.Box(new Box(c.X + 2, c.Y + 2, 13, 4), 2, faint);
                break;
            case Shape.Column:
                canvas.Box(new Box(c.X - 11, c.Y - 18, 10, 10), 2, shade);
                canvas.Box(new Box(c.X - 11, c.Y - 3, 22, 4), 2, shade);
                canvas.Box(new Box(c.X - 11, c.Y + 5, 17, 4), 2, faint);
                canvas.Box(new Box(c.X - 11, c.Y + 13, 20, 4), 2, faint);
                break;
            default:
                canvas.Box(new Box(c.X - 24, c.Y - 13, 22, 22), 3, shade);
                canvas.Box(new Box(c.X - 24, c.Y + 12, 14, 3), 1.5f, faint);
                canvas.Box(new Box(c.X + 4, c.Y - 11, 20, 4), 2, shade);
                canvas.Box(new Box(c.X + 4, c.Y - 3, 15, 4), 2, faint);
                canvas.Box(new Box(c.X + 4, c.Y + 5, 18, 4), 2, faint);
                break;
        }
    }

    private void DrawTheme(Canvas canvas, Box box, Theme theme, Shade shade)
    {
        var preview = _host.PreviewPalette(theme);
        var inside = box.Shrink(5);
        canvas.Box(inside, 6, preview.Surface);
        canvas.Box(new Box(inside.Center.X - 10, inside.Center.Y - 7, 20, 4), 2, preview.Text);
        canvas.Box(new Box(inside.Center.X - 10, inside.Center.Y + 2, 13, 4), 2, preview.Accent);
    }

    private void DrawTypeface(Canvas canvas, Box box, Typeface face, Shade shade)
    {
        using var text = Text.Create("Aa", Text.FamilyFor(face), 19, face == Typeface.Editorial ? Weight.Regular : Weight.Semibold, 60, 1);
        canvas.Text(text, new Vector2(box.Center.X - (text.Width / 2), box.Center.Y - (text.Height / 2)), shade);
    }
}
