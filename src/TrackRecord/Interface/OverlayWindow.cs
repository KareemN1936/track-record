using System.Numerics;
using TrackRecord.Lyrics;
using TrackRecord.Media;
using TrackRecord.Placement;
using TrackRecord.Platform;
using TrackRecord.Rendering;
using TrackRecord.Settings;
using TrackRecord.Study;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord.Interface;

/// <summary>
/// The floating page. It has two faces that cross-fade: the lyrics, and the cover with the song's name. During a study
/// session the second one stays, with the minutes below it and a tab on the edge for every song. It never takes keyboard
/// focus, so typing is never interrupted.
/// </summary>
internal sealed unsafe class OverlayWindow : NativeWindow
{
    private const int EdgeWidth = 8;
    private const int DragThreshold = 4;
    private const float GhostOpacity = 0.12f;
    private const double LeastBackingForControls = 0.88;
    private const double LeastBackingForPlainText = 0.6;

    /// <summary>Room around headings for the edge and for letters that lean out of their box.</summary>
    private const float HeadingMargin = 4;

    private const int ProgressTimer = 1;
    private const int BrowseTimer = 2;
    private const int HideTimer = 3;
    private const int GhostTimer = 4;
    private const int HeadingTimer = 5;

    private readonly GraphicsDevice _device;
    private readonly TextEngine _text;
    private readonly Motion _motion;
    private readonly DesktopWindowTarget _target;
    private readonly ContainerVisual _root;
    private readonly ContainerVisual _page;
    private readonly InsetClip _pageClip;
    private readonly ContainerVisual _content;
    private readonly ContainerVisual _faces;
    private readonly CompositionRoundedRectangleGeometry _outline;
    private readonly ShapeVisual _border;
    private readonly SpriteVisual _sideBorder;
    private readonly CompositionColorBrush _borderBrush;
    private readonly CompositionColorBrush _surfaceBrush;
    private readonly Picture _grain;
    private readonly ContainerVisual _lyricsFace;
    private readonly Picture _cover;
    private readonly Picture _heading;
    private readonly Picture _bigCover;
    private readonly Picture _bigHeading;
    private readonly LyricsView _lyrics;
    private readonly ControlBar _controls;
    private readonly SessionView _session;
    private readonly TabStrip _tabs;
    private readonly Tooltip _tooltip;
    private readonly PlaybackClock _clock;

    private AppSettings _settings;
    private OverlayLayout _layout;
    private ControlLayout _buttons;
    private Palette _palette;
    private Track? _track;
    private StudyFace? _study;
    private IReadOnlyList<Box> _tabBoxes = [];
    private CoverImage? _image;
    private string _note = string.Empty;
    private bool _showsCover = true;
    private bool _isHovered;
    private bool _controlsBesideBigCover;
    private bool _hadControls;
    private bool _isGhost;
    private bool _isShown;
    private bool _isPlacing;
    private float _bigHeadingHeight;
    private Drag? _drag;

    public OverlayWindow(GraphicsDevice device, TextEngine text, Motion motion, PlaybackClock clock, AppSettings settings)
        : base(
            "Track Record",
            WINDOW_STYLE.WS_POPUP,
            WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE
        )
    {
        _device = device;
        _text = text;
        _motion = motion;
        _clock = clock;
        _settings = settings;
        _palette = Palette.Create(settings.Theme, null);

        var compositor = device.Compositor;
        _target = CompositionInterop.CreateTarget(compositor, Handle);
        _root = compositor.CreateContainerVisual();
        _tabs = new TabStrip(compositor, motion);
        _root.Children.InsertAtTop(_tabs.Visual);
        _page = compositor.CreateContainerVisual();
        _pageClip = compositor.CreateInsetClip();
        _page.Clip = _pageClip;
        _root.Children.InsertAtTop(_page);
        _content = compositor.CreateContainerVisual();
        _page.Children.InsertAtTop(_content);
        _root.Opacity = 0;
        _target.Root = _root;

        _outline = compositor.CreateRoundedRectangleGeometry();
        _content.Clip = compositor.CreateGeometricClip(_outline);
        _surfaceBrush = compositor.CreateColorBrush(_palette.Surface.WithAlpha(settings.Backing).ToColor());
        var surface = compositor.CreateSpriteVisual();
        surface.RelativeSizeAdjustment = Vector2.One;
        surface.Brush = _surfaceBrush;

        _grain = new Picture(device);
        _lyrics = new LyricsView(device, text, motion);
        _controls = new ControlBar(device, text, motion);
        _session = new SessionView(device, text);
        _tooltip = new Tooltip(Handle);
        _cover = new Picture(device);
        _heading = new Picture(device);
        _bigCover = new Picture(device);
        _bigHeading = new Picture(device);
        _lyricsFace = compositor.CreateContainerVisual();
        _lyricsFace.Opacity = 0;
        _lyricsFace.Children.InsertAtTop(_heading.Visual);
        _lyricsFace.Children.InsertAtTop(_lyrics.Root);

        _borderBrush = compositor.CreateColorBrush();
        var line = compositor.CreateSpriteShape(_outline);
        line.StrokeBrush = _borderBrush;
        line.StrokeThickness = 2;
        _border = compositor.CreateShapeVisual();
        _border.Shapes.Add(line);

        _sideBorder = compositor.CreateSpriteVisual();
        _sideBorder.Brush = _borderBrush;
        _faces = compositor.CreateContainerVisual();
        foreach (
            var visual in (Visual[])
                [
                    _lyricsFace,
                    _cover.Visual,
                    _bigCover.Visual,
                    _bigHeading.Visual,
                    _session.Number.Visual,
                    _session.Labels.Visual,
                    _session.Answers.Visual,
                    _controls.Root,
                ]
        )
        {
            _faces.Children.InsertAtTop(visual);
        }

        foreach (var visual in (Visual[])[surface, _grain.Visual, _faces, _border, _sideBorder])
        {
            _content.Children.InsertAtTop(visual);
        }

        _layout = OverlayLayout.Create(440, 148, settings.TextScale);
        _buttons = ControlLayout.Create(_layout, besideBigCover: false);
        _device.Restored += Rebuild;
        PInvoke.DragAcceptFiles(Handle, true);
        RestorePlace();
        ApplyClickThrough();
    }

    public event Action<Command>? CommandInvoked;

    public event Action<TimeSpan>? SeekRequested;

    /// <summary>The user moved or resized the overlay.</summary>
    public event Action<WindowPlace>? PlaceChanged;

    /// <summary>The user changed the text size with Ctrl and the wheel.</summary>
    public event Action<double>? TextScaleChanged;

    /// <summary>Monitors were connected, removed or changed.</summary>
    public event Action? DisplayChanged;

    /// <summary>The user dropped a file on the overlay.</summary>
    public event Action<string>? FileDropped;

    public event Action? ThemeOfWindowsChanged;

    /// <summary>A file was dropped or another message arrived that the app handles.</summary>
    public event Func<uint, nuint, nint, nint?>? MessageReceived;

    public bool IsShown => _isShown;

    public bool IsDragging => _drag is not null;

    public bool IsUnderPointer => _isHovered;

    public bool IsBusy => _drag is not null || _isHovered;

    public Shape Shape => _layout.Shape;

    public Palette Palette => _palette;

    /// <summary>
    /// The colours of the desk and the options. They are light, because this is where the user is not working yet; only
    /// someone who wants everything dark gets them dark.
    /// </summary>
    public Palette PanelPalette => Palette.Create(_settings.Theme == Theme.Ink ? Theme.Ink : Theme.Paper, _image);

    public Palette PreviewPalette(Theme theme) => Palette.Create(theme, _image);

    public PixelBox PixelBounds
    {
        get
        {
            var bounds = Bounds;
            return new PixelBox(bounds.left, bounds.top, bounds.right - bounds.left, bounds.bottom - bounds.top);
        }
    }

    public void Show()
    {
        StopTimer(HideTimer);
        if (!_isShown)
        {
            _isShown = true;
            PInvoke.SetWindowPos(
                Handle,
                HWND.HWND_TOPMOST,
                0,
                0,
                0,
                0,
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE
                    | SET_WINDOW_POS_FLAGS.SWP_NOSIZE
                    | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE
                    | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW
            );
        }

        _isGhost = false;
        _motion.Fade(_root, Strength, Motion.Fading);
        WatchPointer();
    }

    public void Hide()
    {
        if (!_isShown)
        {
            return;
        }

        _isShown = false;
        StopTimer(GhostTimer);
        StopTimer(ProgressTimer);
        _motion.Fade(_root, 0, Motion.Quick);
        SetTimer(HideTimer, Motion.Quick + TimeSpan.FromMilliseconds(40));
    }

    public void SetTrack(Track? track, string note)
    {
        var hadMusic = _track is not null;
        _track = track;
        _note = note;
        if (hadMusic != track is not null)
        {
            ArrangeControls();
        }

        PaintHeadings();
        UpdateFaces();
    }

    public void SetNote(string note)
    {
        if (_note != note)
        {
            _note = note;
            PaintHeadings();
        }
    }

    public void SetCover(CoverImage? image)
    {
        _image = image;
        ApplyPalette(animate: true);
        PaintCovers();
    }

    public void SetLyrics(SongLyrics lyrics, IReadOnlyList<LyricLine> lines)
    {
        _lyrics.SetLines(lines, lyrics.Kind == LyricsKind.Synced);
        UpdateFaces();
    }

    /// <summary>How long until <see cref="Show(LyricMoment, TimeSpan, bool)"/> has another hidden word to reveal.</summary>
    public TimeSpan NextReveal => _lyrics.NextReveal;

    /// <summary>Hides words to be remembered.</summary>
    /// <param name="step">How much is hidden; 0 is nothing.</param>
    public void SetStep(int step) => _lyrics.SetStep(step);

    /// <summary>Shows a session or a break, or the lyrics as usual if there is none.</summary>
    /// <param name="face">What to show.</param>
    public void SetStudy(StudyFace? face)
    {
        var old = _study;
        _study = face;
        _controls.SetSession(IsStudying, face?.Phase == StudyPhase.Paused, IsBreak && _layout.HasSongRow);
        if (Kind(old) != Kind(face))
        {
            ChoosePalette(animate: true);
            Rebuild(turnsPage: true);
            _faces.Opacity = 0;
            _motion.Fade(_faces, 1, Motion.Opening);
        }
        else if (old?.Number.Length != face?.Number.Length)
        {
            // A number with fewer digits leaves more room for the words beside it.
            Rebuild();
        }
        else if (face is not null)
        {
            PaintSession(animate: true);
        }

        static int Kind(StudyFace? face) =>
            face switch
            {
                { IsSession: true } => 1,
                { Phase: StudyPhase.Break } => 2,
                { Phase: StudyPhase.BreakOver } => 3,
                _ => 0,
            };
    }

    private bool IsStudying => _study is { IsSession: true };

    private bool IsBreak => _study is { Phase: StudyPhase.Break };

    /// <summary>After a break the page asks a question and has its own buttons.</summary>
    private bool AsksToStart => _study is { Phase: StudyPhase.BreakOver };

    /// <summary>A break has a light page, so it can be told from work across a room.</summary>
    private Theme Theme =>
        !IsBreak ? _settings.Theme
        : _settings.Theme == Theme.Paper ? Theme.Cover
        : Theme.Paper;

    public void Show(LyricMoment moment, TimeSpan position, bool showCover)
    {
        _lyrics.Show(moment.Line, position);
        if (_showsCover != showCover)
        {
            _showsCover = showCover;
            UpdateFaces();
        }
    }

    public void PlaybackChanged()
    {
        _controls.SetPlaying(_clock.IsPlaying);
        if (_isHovered)
        {
            FollowProgress();
        }
    }

    /// <summary>Keeps the time moving while the controls are visible and the song is too.</summary>
    private void FollowProgress()
    {
        ShowTime();
        if (_clock.IsPlaying && !_layout.IsForStudying)
        {
            SetTimer(ProgressTimer, TimeSpan.FromSeconds(1));
        }
        else
        {
            StopTimer(ProgressTimer);
        }
    }

    private void ShowTime() => _controls.SetPosition(_clock.Position, _clock.Duration);

    public void Apply(AppSettings settings)
    {
        var old = _settings;
        _settings = settings;
        if (old.ClickThrough != settings.ClickThrough)
        {
            ApplyClickThrough();
        }

        if (old.Opacity != settings.Opacity && _isShown)
        {
            // Follows the slider at once instead of starting a new fade for every step.
            _motion.Fade(_root, Strength, Motion.Quick, animate: false);
        }

        if (
            old.Theme != settings.Theme
            || old.Backing != settings.Backing
            || old.Typeface != settings.Typeface
            || old.TextScale != settings.TextScale
        )
        {
            ApplyPalette(animate: old.Theme != settings.Theme);
            Rebuild();
        }

        if (settings.Place is { } place && old.Place != place && _drag is null)
        {
            RestorePlace();
        }
    }

    /// <summary>Puts the overlay back where it was saved, on whichever monitor is still there.</summary>
    public void RestorePlace()
    {
        var monitors = Monitors.All();
        var monitor =
            _settings.Place is { } saved && monitors.FirstOrDefault(area => area.Name == saved.Monitor) is { Name: not null } match
                ? match
                : Monitors.Primary();
        var (width, height) = OverlayLayout.PresetSize(Shape.Card);
        var place = _settings.Place ?? new WindowPlace(monitor.Name, 0.985, 0.97, width, height);

        // Moving first lets Windows report the scaling of the target monitor, which decides the size in pixels.
        _isPlacing = true;
        Move(monitor.Work.X + (monitor.Work.Width / 2), monitor.Work.Y + (monitor.Work.Height / 2), 10, 10);
        SetPixels(Placing.ToPixels(place, monitor.Work, Scale));
        _isPlacing = false;
    }

    public void SetPixels(PixelBox box)
    {
        Move(box.X, box.Y, box.Width, box.Height);
        Arrange();
    }

    public override void Dispose()
    {
        _device.Restored -= Rebuild;
        _lyrics.Dispose();
        _controls.Dispose();
        _session.Dispose();
        _tabs.Dispose();
        _tooltip.Dispose();
        _grain.Dispose();
        _cover.Dispose();
        _heading.Dispose();
        _bigCover.Dispose();
        _bigHeading.Dispose();
        _target.Dispose();
        base.Dispose();
    }

    protected override void OnPointerMove(Vector2 at)
    {
        if (_drag is not null)
        {
            ContinueDrag();
            return;
        }

        if (!_isHovered)
        {
            _isHovered = true;
            _motion.Fade(_root, Strength, Motion.Quick);
            UpdateFaces();
            FollowProgress();
        }

        var command =
            ControlsVisible ? _controls.CommandAt(at)
            : AsksToStart ? SessionView.ButtonAt(_layout, at)
            : null;
        var onRail = ControlsVisible && _controls.ProgressAt(at) is not null;
        _controls.Hover(command);
        if (_session.Hover(command) && AsksToStart)
        {
            PaintSession(animate: false);
        }

        Explain(at, command);
        var line = command is null && !onRail && LyricsVisible ? _lyrics.Hover(at) : _lyrics.Hover(null);
        var edges = EdgesAt(at);
        PInvoke.SetCursor(
            PInvoke.LoadCursor(
                HINSTANCE.Null,
                edges switch
                {
                    Edges.Left or Edges.Right => PInvoke.IDC_SIZEWE,
                    Edges.Top or Edges.Bottom => PInvoke.IDC_SIZENS,
                    Edges.Left | Edges.Top or Edges.Right | Edges.Bottom => PInvoke.IDC_SIZENWSE,
                    Edges.Right | Edges.Top or Edges.Left | Edges.Bottom => PInvoke.IDC_SIZENESW,
                    _ => command is not null || onRail || line is not null ? PInvoke.IDC_HAND : PInvoke.IDC_ARROW,
                }
            )
        );
    }

    protected override void OnPointerLeave()
    {
        if (!_isHovered || _drag is not null)
        {
            return;
        }

        _isHovered = false;
        if (_isShown)
        {
            _motion.Fade(_root, Strength, Motion.Fading);
        }

        StopTimer(ProgressTimer);
        _controls.Hover(null);
        _lyrics.Hover(null);
        _tooltip.Set(null, default, Scale);
        if (_session.Hover(null) && AsksToStart)
        {
            PaintSession(animate: false);
        }

        UpdateFaces();
    }

    /// <summary>Names the button or the song whose tab is under the pointer.</summary>
    private void Explain(Vector2 at, Command? command)
    {
        if (command is { } known && ControlsVisible)
        {
            _tooltip.Set(_controls.Describe(known), _controls.BoxOf(known), Scale);
            return;
        }

        for (var i = 0; i < _tabBoxes.Count && i < (_study?.Tabs.Count ?? 0); i++)
        {
            if (_tabBoxes[i].Contains(at))
            {
                var song = _study!.Tabs[i];
                _tooltip.Set(
                    song.IsQuiet ? "Quiet"
                        : song.Artist.Length == 0 ? song.Title
                        : $"{song.Title}, {song.Artist}",
                    _tabBoxes[i],
                    Scale
                );
                return;
            }
        }

        _tooltip.Set(null, default, Scale);
    }

    protected override void OnPointerDown(Vector2 at)
    {
        _drag = new Drag(PointerOnScreen(), PixelBounds, EdgesAt(at));
        PInvoke.SetCapture(Handle);
    }

    protected override void OnPointerUp(Vector2 at)
    {
        if (_drag is not { } drag)
        {
            return;
        }

        FinishDrag();
        PInvoke.ReleaseCapture();
        if (!drag.HasMoved)
        {
            Click(at);
        }
    }

    private void FinishDrag()
    {
        if (_drag is not { } drag)
        {
            return;
        }

        _drag = null;
        if (drag.HasMoved)
        {
            PlaceChanged?.Invoke(Placing.FromPixels(PixelBounds, Monitors.Containing(PixelBounds), Scale));
        }

        // Windows reported the pointer leaving during the drag, when it did not count.
        if (!new Box(0, 0, Width, Height).Contains(PointerPosition()))
        {
            OnPointerLeave();
        }
    }

    protected override void OnContextMenu() => CommandInvoked?.Invoke(Command.Options);

    protected override void OnWheel(Vector2 at, float notches, bool control)
    {
        if (control)
        {
            TextScaleChanged?.Invoke(_settings.TextScale + (notches * 0.05));
        }
        else if (LyricsVisible)
        {
            _lyrics.Browse(notches * 64);
            SetTimer(BrowseTimer, TimeSpan.FromSeconds(4));
        }
    }

    protected override void OnTimer(int id)
    {
        switch (id)
        {
            case ProgressTimer:
                ShowTime();
                break;
            case BrowseTimer:
                StopTimer(BrowseTimer);
                _lyrics.StopBrowsing();
                break;
            case HideTimer:
                StopTimer(HideTimer);
                PInvoke.ShowWindow(Handle, SHOW_WINDOW_CMD.SW_HIDE);

                // Windows does not say that the pointer left a window that is gone.
                OnPointerLeave();
                break;
            case HeadingTimer:
                StopTimer(HeadingTimer);
                PaintBigHeading();
                PlaceBigHeading(animate: true);
                break;
            case GhostTimer:
                FadeUnderPointer();
                break;
        }
    }

    protected override void OnScaleChanged()
    {
        // Resizing here can put most of the window back on the other monitor, which reports another change at once.
        if (_isPlacing)
        {
            return;
        }

        if (_drag is null)
        {
            RestorePlace();
            return;
        }

        if (_drag is not { IsResizing: false } drag)
        {
            return;
        }

        _isPlacing = true;
        try
        {
            // Dragged to a monitor with other scaling: keep the apparent size, and the same spot under the pointer.
            var pointer = PointerOnScreen();
            var bounds = PixelBounds;
            var spotX = Math.Clamp((pointer.X - bounds.X) / (double)bounds.Width, 0, 1);
            var spotY = Math.Clamp((pointer.Y - bounds.Y) / (double)bounds.Height, 0, 1);
            var width = (int)MathF.Round(Width * Scale);
            var height = (int)MathF.Round(Height * Scale);
            var box = new PixelBox(pointer.X - (int)(spotX * width), pointer.Y - (int)(spotY * height), width, height);
            _drag = drag with { Pointer = pointer, Start = box, HasMoved = true };
            SetPixels(box);
        }
        finally
        {
            _isPlacing = false;
        }
    }

    protected override nint? OnMessage(uint message, nuint wide, nint @long)
    {
        switch (message)
        {
            case PInvoke.WM_MOUSEACTIVATE:
                return (nint)PInvoke.MA_NOACTIVATE;
            case PInvoke.WM_SETCURSOR:
                return 1;
            case PInvoke.WM_DISPLAYCHANGE:
                DisplayChanged?.Invoke();
                return 0;
            case PInvoke.WM_SETTINGCHANGE:
                ThemeOfWindowsChanged?.Invoke();
                return 0;
            case PInvoke.WM_DROPFILES:
                ReadDrop((HDROP)(nint)wide);
                return 0;
            case PInvoke.WM_POWERBROADCAST when wide == PInvoke.PBT_APMRESUMEAUTOMATIC:
                // Sleep can lose the graphics device; arranging paints everything again and so notices.
                DisplayChanged?.Invoke();
                return 1;
            case PInvoke.WM_CAPTURECHANGED:
                // Something like a password prompt took the mouse in the middle of a drag.
                FinishDrag();
                return 0;
            case PInvoke.WM_CLOSE:
                // An open tray menu runs a message loop of its own, which would swallow the request to quit.
                PInvoke.EndMenu();
                PInvoke.PostQuitMessage(0);
                return 0;
            default:
                return MessageReceived?.Invoke(message, wide, @long);
        }
    }

    private void ReadDrop(HDROP drop)
    {
        Span<char> path = stackalloc char[1024];
        uint length;
        fixed (char* start = path)
        {
            length = PInvoke.DragQueryFile(drop, 0, start, (uint)path.Length);
        }

        PInvoke.DragFinish(drop);
        if (length > 0)
        {
            FileDropped?.Invoke(path[..(int)length].ToString());
        }
    }

    private float Width => _layoutSize.X;

    private float Height => _layoutSize.Y;

    private Vector2 _layoutSize = new(440, 148);

    private bool HasHeadingBesideLyrics => _layout.Heading.Width > 0;

    /// <summary>Small shapes have no room for the title, so pointing at them shows it together with the controls.</summary>
    /// <summary>As faint as the user likes it, solid while they use it, and almost gone when clicks should pass through.</summary>
    private float Strength =>
        _isGhost ? Math.Min(GhostOpacity, (float)_settings.Opacity)
        : _isHovered ? 1
        : (float)_settings.Opacity;

    private bool LyricsVisible => _lyrics.HasLines && !_showsCover && !_layout.IsForStudying && (!_isHovered || HasHeadingBesideLyrics);

    private bool ControlsVisible => _isHovered && !AsksToStart;

    private bool SharesCover => _layout.Cover == _layout.BigCover;

    private void Arrange()
    {
        var bounds = PixelBounds;
        _layoutSize = new Vector2(bounds.Width, bounds.Height) / Scale;
        _root.Scale = new Vector3(Scale, Scale, 1);
        _root.Size = _layoutSize;
        _page.Size = _layoutSize;
        _content.Size = _layoutSize;
        _border.Size = _layoutSize;
        Rebuild();
    }

    private void Rebuild() => Rebuild(turnsPage: false);

    /// <param name="turnsPage">Lets the page glide to its new size instead of simply having it.</param>
    private void Rebuild(bool turnsPage)
    {
        _layout = _study switch
        {
            { IsSession: true } face => StudyLayout.ForWork(Width, Height, face.Digits),
            { Phase: StudyPhase.BreakOver } => StudyLayout.ForQuestion(Width, Height),
            { Phase: StudyPhase.Break } face => StudyLayout.ForBreak(Width, Height, _settings.TextScale, face.Digits),
            _ => OverlayLayout.Create(Width, Height, _settings.TextScale),
        };
        _controls.SetSession(IsStudying, _study is { Phase: StudyPhase.Paused }, IsBreak && _layout.HasSongRow);
        ShapePage(turnsPage);
        PaintGrain();
        _lyrics.Arrange(_layout.Lyrics, _layout.Anchor, _layout.LyricSize, Style, Scale);
        ArrangeControls();
        PaintCovers();
        PaintHeadings();
        PaintSession(animate: turnsPage);
        UpdateFaces(animate: false);
    }

    /// <summary>
    /// The page is round at its spine and straight where the tabs are, like a book. The rounded shape is wider than the
    /// page, and the clip around it cuts the edge straight.
    /// </summary>
    private void ShapePage(bool animate)
    {
        var corner = MathF.Min(OverlayLayout.Corner, Height * 0.24f);
        var isBelow = _layout is { Shape: Shape.Line, Tabs.Width: > 0 };
        _outline.CornerRadius = new Vector2(corner);
        _outline.Size = isBelow ? new Vector2(Width, _layout.Page.Y + corner) : new Vector2(Width + corner, Height);
        _motion.Uncover(_pageClip, nameof(InsetClip.RightInset), null, Width - _layout.Page.X, Motion.Opening, animate: animate);
        _motion.Uncover(_pageClip, nameof(InsetClip.BottomInset), null, Height - _layout.Page.Y, Motion.Opening, animate: animate);
        _sideBorder.Size = new Vector2(1 / Scale, Height);
        _sideBorder.Offset = new Vector3(_layout.Page.X - (1 / Scale), 0, 0);
        _sideBorder.IsVisible = _layout.Tabs.Width <= 0;
    }

    /// <summary>What the page is made of. A session shows its spine and the sheets at the edge as well.</summary>
    private void PaintGrain()
    {
        var page = new Box(0, 0, _layout.Page.X, _layout.Page.Y);
        var surface = _palette.Surface;
        var hasTabsBeside = _layout is { Tabs.Width: > 0, Shape: not Shape.Line };
        _grain.Paint(page.Size, Scale, canvas =>
        {
            if (hasTabsBeside)
            {
                Stationery.Paper(canvas, page, surface);
            }
            else
            {
                Stationery.Grain(canvas, page, surface);
            }
        });
    }

    private void ArrangeControls()
    {
        _buttons = ControlLayout.Create(_layout, _controlsBesideBigCover, _track is not null);
        _controls.Arrange(_buttons, _palette, Scale);
        ShowTime();
    }

    private void PaintSession(bool animate)
    {
        if (_study is not null)
        {
            _session.Paint(_layout, _study, _palette, _text.FamilyFor(_settings.Typeface), Scale);
        }

        ArrangeTabs(animate);
    }

    /// <summary>The song that is playing sticks out further than those before it.</summary>
    private void ArrangeTabs(bool animate)
    {
        if (!IsStudying)
        {
            _tabBoxes = [];
            _tabs.Arrange([], [], isBelow: false, animate: false);
            return;
        }

        var edge = _layout.Tabs;
        var isBelow = _layout.Shape == Shape.Line;
        var songs = _study!.Tabs;
        var places = TabEdge.Place([.. songs.Select(static song => song.Seconds)], _study.Whole, isBelow ? edge.Width : edge.Height);
        _tabBoxes =
        [
            .. places.Select(
                (place, i) =>
                {
                    var reach = (isBelow ? edge.Height : edge.Width) * (i == places.Count - 1 ? 1 : Reaches[i % Reaches.Length]);
                    return isBelow
                        ? new Box(edge.X + place.Start, edge.Y, place.Length, reach)
                        : new Box(edge.X, edge.Y + place.Start, reach, place.Length);
                }
            ),
        ];
        _tabs.Arrange(_tabBoxes, TabColours.For(songs), isBelow, animate);
    }

    /// <summary>Nobody sticks tabs in a perfect row.</summary>
    private static readonly float[] Reaches = [0.6f, 0.7f, 0.64f, 0.76f];

    private LyricStyle Style =>
        new(
            _text.FamilyFor(_settings.Typeface),
            _settings.Typeface == Typeface.Editorial ? Weight.Regular : Weight.Semibold,
            _palette.Text,
            Edge,
            Edge is null ? _palette.Strength : strength => _palette.Strength(strength + ((1 - strength) * 0.5f))
        );

    /// <summary>Words need an edge of their own once the panel is too faint to set them apart from the screen.</summary>
    private Shade? Edge => _settings.Backing < LeastBackingForPlainText ? _palette.Surface.WithAlpha(1) : null;

    private void ChoosePalette(bool animate)
    {
        _palette = Palette.Create(Theme, _image);
        PaintSurface(animate);
    }

    private void ApplyPalette(bool animate)
    {
        ChoosePalette(animate);
        PaintGrain();
        _lyrics.Repaint(Style);
        ArrangeControls();
        PaintHeadings();
        PaintSession(animate);
    }

    /// <summary>Controls need something behind them, so pointing at a see-through overlay brings its panel back.</summary>
    private void PaintSurface(bool animate)
    {
        var strength = ControlsVisible ? Math.Max(_settings.Backing, LeastBackingForControls) : _settings.Backing;
        _motion.Tint(_surfaceBrush, _palette.Surface.WithAlpha(strength), animate);
        _grain.Visual.Opacity = (float)strength;
        _borderBrush.Color = _palette.Text.WithAlpha(0.1 * Math.Min(1, strength * 1.5)).ToColor();
    }

    private void PaintCovers()
    {
        Paint(_cover, _layout.Cover, _layout.Shape == Shape.Stage ? 10 : 7);
        if (!SharesCover)
        {
            Paint(_bigCover, _layout.BigCover, 10);
        }

        void Paint(Picture picture, Box box, float radius)
        {
            var image = _image;
            var empty = _palette.Text.WithAlpha(0.08);
            var mark = _palette.Text.WithAlpha(0.13);
            var area = new Box(0, 0, box.Width, box.Height);
            picture.Paint(box.Size, Scale, canvas =>
            {
                if (image is null)
                {
                    canvas.Box(area, radius, empty);
                    Logo.Draw(canvas, area, mark);
                }
                else
                {
                    canvas.Cover(image, area, radius);
                }
            });
            picture.Place(box.Position, Scale);
        }
    }

    private void PaintHeadings()
    {
        if (HasHeadingBesideLyrics)
        {
            PaintHeading(_heading, _layout.Heading, 15, 13, isBig: false);
            var isColumn = _layout.Shape == Shape.Column;
            var lift = isColumn ? (_layout.Heading.Height - _bigHeadingHeight) / 2 : 0;
            _heading.Place(_layout.Heading.Position + new Vector2(-HeadingMargin, MathF.Max(0, lift) - HeadingMargin), Scale);
        }

        PaintBigHeading();
        PlaceBigHeading(animate: false);
    }

    /// <summary>Where the big title may go right now: less room while the controls are visible, sometimes none.</summary>
    private Box BigHeadingBox => ControlsVisible ? _layout.BigHeadingBeside(_buttons) : _layout.BigHeading;

    private void PaintBigHeading()
    {
        if (BigHeadingBox is not { Width: > 0 } box)
        {
            return;
        }

        if (_layout.HasSongRow)
        {
            PaintHeading(_bigHeading, box, _layout.BigTitleSize, _layout.Shape == Shape.Stage ? 14.5f : 13, isBig: false);
        }
        else
        {
            PaintHeading(
                _bigHeading,
                box,
                _layout.BigTitleSize,
                _layout.Shape == Shape.Line ? 13 : MathF.Max(14, _layout.BigTitleSize * 0.62f),
                isBig: true
            );
        }
    }

    private void PaintHeading(Picture picture, Box box, float titleSize, float otherSize, bool isBig)
    {
        var isLine = _layout.Shape == Shape.Line;
        var width = box.Width;
        var (title, artist) = Words();
        var parts = new List<(TextBlock Text, Shade Shade, float Gap)>();
        try
        {
            var room = box.Height;
            parts.Add((CreateTitle(), _palette.Text, 0));
            Add(artist, _palette.Text.WithAlpha(0.74), otherSize, isBig && !isLine ? 5 : 2);
            if (isBig && !isLine && !_layout.IsForStudying)
            {
                if (_note.Length > 0)
                {
                    Add(_note, _palette.Accent, 13, 7);
                }
                else if (_track is { Album.Length: > 0 } track && track.Album != track.Title)
                {
                    Add(track.Album, _palette.Text.WithAlpha(0.52), otherSize, 1);
                }
            }

            _bigHeadingHeight = parts.Sum(static part => part.Text.Height + part.Gap);
            var edge = Edge;
            picture.Paint(new Vector2(width + (2 * HeadingMargin), _bigHeadingHeight + (2 * HeadingMargin)), Scale, canvas =>
            {
                var y = 0f;
                foreach (var (text, shade, gap) in parts)
                {
                    y += gap;

                    // Beside a small cover, names in every script start next to it.
                    canvas.Text(text, new Vector2(HeadingMargin - (isBig ? 0 : text.Left), y + HeadingMargin), shade, edge);
                    y += text.Height;
                }
            });

            // A long title first gets more lines and smaller letters, and only then an ellipsis.
            TextBlock CreateTitle()
            {
                var family = isBig ? _text.FamilyFor(_settings.Typeface) : _text.Interface;
                if (isBig && !isLine)
                {
                    for (var lines = 2; lines <= 3; lines++)
                    {
                        for (var size = titleSize; size >= titleSize * 0.7f; size *= 0.9f)
                        {
                            var block = _text.Create(title, family, size, Weight.Semibold, width);
                            if (block.Lines <= lines && block.Height + (otherSize * 1.28f) + 5 <= room)
                            {
                                return block;
                            }

                            block.Dispose();
                        }
                    }
                }

                // Never smaller than the artist below it.
                var largest = MathF.Min(titleSize, room / 1.3f);
                return _text.CreateFitting(
                    title,
                    family,
                    largest,
                    MathF.Min(largest, MathF.Max(titleSize * 0.75f, otherSize)),
                    Weight.Semibold,
                    width
                );
            }

            void Add(string text, Shade shade, float size, float gap)
            {
                if (text.Length == 0)
                {
                    return;
                }

                var block = _text.Create(text, _text.Interface, size, Weight.Regular, width, 1);
                if (parts.Sum(static part => part.Text.Height + part.Gap) + block.Height + gap > room)
                {
                    block.Dispose();
                    return;
                }

                parts.Add((block, shade, gap));
            }
        }
        finally
        {
            foreach (var part in parts)
            {
                part.Text.Dispose();
            }
        }
    }

    private (string Title, string Detail) Words()
    {
        return _track is not null ? (_track.Title, _track.Artist)
            : IsStudying ? ("No music", "Still counts.")
            : ("Play something", "The lyrics show up here.");
    }

    private void PlaceBigHeading(bool animate)
    {
        var box = BigHeadingBox;
        if (box.Width <= 0)
        {
            return;
        }

        var isAtTop = _layout is { Shape: Shape.Column, HasSongRow: false };
        var y = box.Y + (isAtTop ? 0 : MathF.Max(0, (box.Height - _bigHeadingHeight) / 2));
        _motion.Slide(
            _bigHeading.Visual,
            new Vector2(MathF.Round((box.X - HeadingMargin) * Scale) / Scale, MathF.Round((y - HeadingMargin) * Scale) / Scale),
            Motion.Fading,
            animate
        );
    }

    private void UpdateFaces(bool animate = true)
    {
        var showsLyrics = LyricsVisible;
        if (animate && !showsLyrics)
        {
            if (_hadControls && !ControlsVisible)
            {
                // The title grows into the place of the controls, so it waits until they are gone.
                SetTimer(HeadingTimer, Motion.Quick);
            }
            else
            {
                StopTimer(HeadingTimer);
                PaintBigHeading();
                PlaceBigHeading(animate);
            }
        }

        _hadControls = ControlsVisible;
        var besideBigCover = !showsLyrics && !SharesCover;
        if (besideBigCover != _controlsBesideBigCover)
        {
            _controlsBesideBigCover = besideBigCover;
            ArrangeControls();
        }

        Turn(_lyricsFace, showsLyrics);
        Turn(_bigHeading.Visual, !showsLyrics && BigHeadingBox.Width > 0);
        Turn(_cover.Visual, showsLyrics || SharesCover);
        Turn(_bigCover.Visual, !showsLyrics && !SharesCover);
        Turn(_controls.Root, ControlsVisible);
        Turn(_heading.Visual, !(ControlsVisible && _layout.HasSongRow));
        Turn(_session.Number.Visual, _layout.Clock.Width > 0 && IsFree(_layout.Clock));
        Turn(_session.Labels.Visual, IsFree(_layout.Labels.Width > 0 ? _layout.Labels : _layout.Caption));
        Turn(_session.Answers.Visual, AsksToStart);
        _lyrics.LimitHeight(ControlsVisible && !_layout.HasSongRow ? _layout.Controls.Y - _layout.Lyrics.Y - 6 : _layout.Lyrics.Height);
        if (_settings.Backing < LeastBackingForControls && animate)
        {
            PaintSurface(animate);
        }

        // Whatever a button needs the place of gives way to it.
        bool IsFree(Box box) =>
            box.Width > 0
            && !(
                ControlsVisible
                && (_buttons.Boxes.Any(button => button.Overlaps(box)) || (_layout.Caption.Width > 0 && !_layout.HasSongRow))
            );

        void Turn(Visual visual, bool shows) =>
            _motion.Fade(visual, shows ? 1 : 0, shows ? Motion.Fading : Motion.Quick, animate, shows ? Motion.Turn : TimeSpan.Zero);
    }

    private void Click(Vector2 at)
    {
        if (AsksToStart && SessionView.ButtonAt(_layout, at) is { } answer)
        {
            CommandInvoked?.Invoke(answer);
            return;
        }

        if (ControlsVisible)
        {
            if (_controls.CommandAt(at) is { } command)
            {
                CommandInvoked?.Invoke(command);
                return;
            }

            if (_controls.ProgressAt(at) is { } part && _clock.Duration > TimeSpan.Zero)
            {
                SeekRequested?.Invoke(_clock.Duration * part);
                return;
            }
        }

        if (LyricsVisible && _lyrics.Hover(at) is { } start)
        {
            _lyrics.StopBrowsing();
            SeekRequested?.Invoke(start);
        }
    }

    private void ContinueDrag()
    {
        if (_drag is not { } drag)
        {
            return;
        }

        var pointer = PointerOnScreen();
        var x = pointer.X - drag.Pointer.X;
        var y = pointer.Y - drag.Pointer.Y;
        if (!drag.HasMoved && Math.Abs(x) < DragThreshold * Scale && Math.Abs(y) < DragThreshold * Scale)
        {
            return;
        }

        _drag = drag with { HasMoved = true };
        if (!drag.IsResizing)
        {
            var moved = drag.Start with { X = drag.Start.X + x, Y = drag.Start.Y + y };
            var snapped = Placing.Snap(moved, Monitors.Containing(moved).Work, Scale);
            Move(snapped.X, snapped.Y, snapped.Width, snapped.Height);
            return;
        }

        var start = drag.Start;
        int left = start.X,
            top = start.Y,
            right = start.Right,
            bottom = start.Bottom;
        var least = new Vector2(OverlayLayout.SmallestWidth, OverlayLayout.SmallestHeight) * Scale;
        var most = new Vector2(OverlayLayout.LargestWidth, OverlayLayout.LargestHeight) * Scale;
        if (drag.Edges.HasFlag(Edges.Left))
        {
            left = right - (int)Math.Clamp(right - left - x, least.X, most.X);
        }

        if (drag.Edges.HasFlag(Edges.Right))
        {
            right = left + (int)Math.Clamp(right - left + x, least.X, most.X);
        }

        if (drag.Edges.HasFlag(Edges.Top))
        {
            top = bottom - (int)Math.Clamp(bottom - top - y, least.Y, most.Y);
        }

        if (drag.Edges.HasFlag(Edges.Bottom))
        {
            bottom = top + (int)Math.Clamp(bottom - top + y, least.Y, most.Y);
        }

        SetPixels(new PixelBox(left, top, right - left, bottom - top));
    }

    private Edges EdgesAt(Vector2 at)
    {
        var edges = Edges.None;
        edges |=
            at.X < EdgeWidth ? Edges.Left
            : at.X >= Width - EdgeWidth ? Edges.Right
            : Edges.None;
        edges |=
            at.Y < EdgeWidth ? Edges.Top
            : at.Y >= Height - EdgeWidth ? Edges.Bottom
            : Edges.None;
        return edges;
    }

    private void ApplyClickThrough()
    {
        const nint layered = (nint)(uint)WINDOW_EX_STYLE.WS_EX_LAYERED;
        const nint transparent = (nint)(uint)WINDOW_EX_STYLE.WS_EX_TRANSPARENT;
        var style = PInvoke.GetWindowLongPtr(Handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        style = _settings.ClickThrough ? style | layered | transparent : style & ~(layered | transparent);
        PInvoke.SetWindowLongPtr(Handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, style);
        OnPointerLeave();
        WatchPointer();
    }

    private void WatchPointer()
    {
        // A window that ignores the mouse is not told where the pointer is, so it has to look. Only in this mode.
        if (_settings.ClickThrough && _isShown)
        {
            SetTimer(GhostTimer, TimeSpan.FromMilliseconds(120));
        }
        else
        {
            StopTimer(GhostTimer);
            if (_isGhost)
            {
                _isGhost = false;
                _motion.Fade(_root, Strength, Motion.Quick);
            }
        }
    }

    private void FadeUnderPointer()
    {
        var pointer = PointerOnScreen();
        var isOver = PixelBounds is var box && pointer.X >= box.X && pointer.X < box.Right && pointer.Y >= box.Y && pointer.Y < box.Bottom;
        if (isOver != _isGhost)
        {
            _isGhost = isOver;
            _motion.Fade(_root, Strength, isOver ? Motion.Quick : Motion.Fading);
        }
    }

    [Flags]
    private enum Edges
    {
        None = 0,
        Left = 1,
        Right = 2,
        Top = 4,
        Bottom = 8,
    }

    private readonly record struct Drag(System.Drawing.Point Pointer, PixelBox Start, Edges Edges, bool HasMoved = false)
    {
        public bool IsResizing => Edges != Edges.None;
    }
}
