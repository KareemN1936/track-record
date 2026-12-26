using System.Numerics;
using TrackRecord.Placement;
using TrackRecord.Platform;
using TrackRecord.Rendering;
using TrackRecord.Settings;
using TrackRecord.Study;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord.Interface;

/// <summary>Something the user can do on the page of a session.</summary>
/// <param name="Label">Its name.</param>
/// <param name="Run">What it does.</param>
/// <param name="IsMain">Whether it is the one most people want.</param>
internal sealed record PageAction(string Label, Action Run, bool IsMain = false);

/// <summary>
/// The page of a session that is over. It opens out of the overlay, in the same corner of the screen, and lets the tabs
/// riffle once. It never takes the keyboard, because it may open while the user is typing.
/// </summary>
internal sealed unsafe class PageWindow : NativeWindow
{
    private const float Corner = 18;
    private const float WindowWidth = PageLayout.Width + PageLayout.FarthestTab + 2;
    private const float RowHeight = 30;
    private const float MainHeight = 44;
    private const float LabelSize = 13.5f;

    /// <summary>The part of a tab that stays under the page, enough for the furthest it is ever pulled out.</summary>
    private const float Tuck = PageLayout.Pull + 6;

    private readonly GraphicsDevice _device;
    private readonly TextEngine _text;
    private readonly Motion _motion;
    private readonly StudySession _session;
    private readonly PageLayout _layout;
    private readonly Palette _palette;
    private readonly string _family;
    private readonly string _note;
    private readonly int _mark;
    private readonly Action<StudyTab?> _openMenu;
    private readonly DesktopWindowTarget _target;
    private readonly ContainerVisual _root;
    private readonly CompositionRoundedRectangleGeometry _outline;
    private readonly Picture[] _tabs;
    private readonly IReadOnlyList<Shade> _shades;
    private readonly ContainerVisual _edge;
    private readonly Picture _paper;
    private readonly Picture _number;
    private readonly Picture _buttons;
    private readonly Tooltip _tooltip;
    private readonly (PageAction Action, Box Box)[] _actions;
    private readonly PixelBox _corner;

    /// <summary>Makes the page smaller on a screen that is too low for it.</summary>
    private float _fit = 1;
    private int _hovered = -1;
    private int _pressed = -1;
    private int _pulled = -1;

    public PageWindow(
        GraphicsDevice device,
        TextEngine text,
        Motion motion,
        StudySession session,
        Theme theme,
        string family,
        PixelBox corner,
        string note,
        int mark,
        bool isNew,
        IReadOnlyList<PageAction> actions,
        Action<StudyTab?> openMenu
    )
        : base(
            "Track Record session",
            WINDOW_STYLE.WS_POPUP,
            WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE
        )
    {
        _device = device;
        _text = text;
        _motion = motion;
        _session = session;
        _family = family;
        _corner = corner;
        _note = note;
        _mark = mark;
        _openMenu = openMenu;
        _palette = SessionPage.PaletteFor(session, theme);
        _layout = PageLayout.Create(session.Tabs);
        _actions = Arrange(actions, text);
        _tooltip = new Tooltip(Handle);

        var compositor = device.Compositor;
        _target = CompositionInterop.CreateTarget(compositor, Handle);
        _root = compositor.CreateContainerVisual();
        _root.Size = new Vector2(WindowWidth, PageLayout.Height);
        _target.Root = _root;
        _shades = TabColours.For(session.Tabs);
        _tabs = [.. session.Tabs.Select(_ => new Picture(device))];
        _edge = compositor.CreateContainerVisual();
        _edge.Size = _root.Size;
        foreach (var tab in _tabs)
        {
            _edge.Children.InsertAtTop(tab.Visual);
        }

        _root.Children.InsertAtTop(_edge);

        // See OverlayWindow.ShapePage: round on the left, cut straight on the right.
        var page = compositor.CreateContainerVisual();
        page.Size = _root.Size;
        page.Clip = compositor.CreateInsetClip(0, 0, WindowWidth - PageLayout.Width, 0);
        var content = compositor.CreateContainerVisual();
        content.Size = _root.Size;
        _outline = compositor.CreateRoundedRectangleGeometry();
        _outline.CornerRadius = new Vector2(Corner);
        content.Clip = compositor.CreateGeometricClip(_outline);
        page.Children.InsertAtTop(content);
        _root.Children.InsertAtTop(page);

        _paper = new Picture(device);
        _number = new Picture(device);
        _buttons = new Picture(device);
        foreach (var visual in (Visual[])[_paper.Visual, _number.Visual, _buttons.Visual])
        {
            content.Children.InsertAtTop(visual);
        }

        _device.Restored += Paint;
        PlaceInCorner();
        Paint();
        Open(isNew);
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

    public PixelBox PixelBounds
    {
        get
        {
            var bounds = Bounds;
            return new PixelBox(bounds.left, bounds.top, bounds.right - bounds.left, bounds.bottom - bounds.top);
        }
    }

    /// <summary>Hides the page together with the overlay, or brings it back.</summary>
    public void SetVisible(bool isVisible) =>
        PInvoke.ShowWindow(Handle, isVisible ? SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE : SHOW_WINDOW_CMD.SW_HIDE);

    public override void Dispose()
    {
        _device.Restored -= Paint;
        foreach (var tab in _tabs)
        {
            tab.Dispose();
        }

        _edge.Dispose();
        _paper.Dispose();
        _number.Dispose();
        _buttons.Dispose();
        _tooltip.Dispose();
        _target.Dispose();
        base.Dispose();
    }

    protected override void OnPointerMove(Vector2 at)
    {
        at /= _fit;
        var hovered = Array.FindIndex(_actions, entry => entry.Box.Contains(at));
        PInvoke.SetCursor(PInvoke.LoadCursor(HINSTANCE.Null, hovered < 0 ? PInvoke.IDC_ARROW : PInvoke.IDC_HAND));
        if (hovered != _hovered)
        {
            _hovered = hovered;
            PaintButtons();
        }

        var tab = -1;
        for (var i = 0; i < _layout.Tabs.Count; i++)
        {
            tab = _layout.Tabs[i].Contains(at) ? i : tab;
        }

        Pull(tab);
    }

    /// <summary>Takes one tab a little further out, as one would to read it, and says more about its song.</summary>
    private void Pull(int tab)
    {
        if (tab == _pulled)
        {
            return;
        }

        foreach (var (index, by) in ((int, float)[])[(_pulled, 0), (tab, PageLayout.Pull)])
        {
            if (index >= 0)
            {
                _motion.Slide(_tabs[index].Visual, PlaceOf(index) + new Vector2(by, 0), Motion.Quick);
            }
        }

        _pulled = tab;
        if (tab < 0)
        {
            _tooltip.Set(null, default, Scale);
            return;
        }

        var song = _session.Tabs[tab];
        var time = StudyFace.Total(TimeSpan.FromSeconds(song.Seconds));
        _tooltip.Set(
            song.IsQuiet ? $"Quiet, {time}"
                : song.Artist.Length == 0 ? $"{song.Title}, {time}"
                : $"{song.Title}, {song.Artist}, {time}",
            _layout.Tabs[tab],
            Scale * _fit
        );
    }

    private Vector2 PlaceOf(int tab) => new(_layout.Tabs[tab].X - Tuck, _layout.Tabs[tab].Y);

    protected override void OnPointerLeave()
    {
        _hovered = -1;
        PaintButtons();
        Pull(-1);
    }

    protected override void OnPointerDown(Vector2 at) => _pressed = Array.FindIndex(_actions, entry => entry.Box.Contains(at / _fit));

    protected override void OnPointerUp(Vector2 at)
    {
        var pressed = _pressed;
        _pressed = -1;
        if (pressed < 0 || !_actions[pressed].Box.Contains(at / _fit))
        {
            return;
        }

        Later(() => _actions[pressed].Action.Run());
    }

    protected override void OnContextMenu()
    {
        var at = PointerPosition() / _fit;
        var tab = -1;
        for (var i = 0; i < _layout.Tabs.Count; i++)
        {
            tab = _layout.Tabs[i].Contains(at) ? i : tab;
        }

        Later(() => _openMenu(tab < 0 ? null : _session.Tabs[tab]));
    }

    /// <summary>What it does may close this window, which has to wait until Windows is done with the click.</summary>
    private static void Later(Action action) =>
        Windows.System.DispatcherQueue.GetForCurrentThread().TryEnqueue(() => CrashReport.Guard(action));

    protected override void OnScaleChanged()
    {
        PlaceInCorner();
        Paint();
    }

    protected override nint? OnMessage(uint message, nuint wide, nint @long) =>
        message switch
        {
            PInvoke.WM_MOUSEACTIVATE => (nint)PInvoke.MA_NOACTIVATE,
            PInvoke.WM_SETCURSOR => 1,
            _ => null,
        };

    /// <summary>The button most people want on its own, and everything else as plain words in one row below it.</summary>
    private static (PageAction Action, Box Box)[] Arrange(IReadOnlyList<PageAction> actions, TextEngine text)
    {
        var boxes = new (PageAction, Box)[actions.Count];
        var row = new Box(
            PageLayout.Pad - 10,
            PageLayout.Height - PageLayout.Pad - RowHeight + 8,
            PageLayout.Width - (2 * PageLayout.Pad) + 20,
            RowHeight
        );
        var x = row.X;
        for (var i = 0; i < actions.Count; i++)
        {
            if (actions[i].IsMain)
            {
                boxes[i] = (
                    actions[i],
                    new Box(PageLayout.Pad, row.Y - 12 - MainHeight, PageLayout.Width - (2 * PageLayout.Pad), MainHeight)
                );
                continue;
            }

            using var label = text.Create(actions[i].Label, text.Interface, LabelSize, Weight.Semibold, 200, 1);
            var width = label.Width + 20;

            // The last one, which closes the page, stands apart at the end of the row.
            boxes[i] = (actions[i], new Box(i == actions.Count - 1 ? row.Right - width : x, row.Y, width, RowHeight));
            x += width;
        }

        return boxes;
    }

    /// <summary>Covers the overlay it comes from and stays in the same corner, so it never ends up in the middle.</summary>
    private void PlaceInCorner()
    {
        var work = Monitors.Containing(_corner).Work;
        _fit = MathF.Min(1, (work.Height - 16) / (PageLayout.Height * Scale));
        var width = (int)MathF.Ceiling(WindowWidth * Scale * _fit);
        var height = (int)MathF.Ceiling(PageLayout.Height * Scale * _fit);
        var isRight = _corner.X + (_corner.Width / 2) > work.X + (work.Width / 2);
        var isLow = _corner.Y + (_corner.Height / 2) > work.Y + (work.Height / 2);
        var x = isRight ? _corner.Right - width : _corner.X;
        var y = isLow ? _corner.Bottom - height : _corner.Y;
        Move(
            Math.Clamp(x, work.X, Math.Max(work.X, work.Right - width)),
            Math.Clamp(y, work.Y + 8, Math.Max(work.Y + 8, work.Bottom - height - 8)),
            width,
            height
        );
        _root.Scale = new Vector3(Scale * _fit, Scale * _fit, 1);
    }

    private void Open(bool isNew)
    {
        var full = new Vector2(PageLayout.Width + Corner, PageLayout.Height);
        if (!_motion.Enabled)
        {
            _motion.Stretch(_outline, default, full, animate: false);
            return;
        }

        var start = TimeSpan.FromMilliseconds(isNew ? 300 : 120);
        if (isNew)
        {
            var bounds = Bounds;
            var from = new Vector2(_corner.X - bounds.left, _corner.Y - bounds.top) / (Scale * _fit);
            var size = new Vector2(_corner.Width, _corner.Height) / (Scale * _fit);
            _motion.Stretch(_outline, Vector2.Max(default, from), Vector2.Min(full, size), animate: false);
            _motion.Stretch(_outline, default, full);
        }
        else
        {
            _motion.Stretch(_outline, default, full, animate: false);
            _root.Opacity = 0;
            _motion.Fade(_root, 1, Motion.Quick);
        }

        var delay = isNew ? Motion.Turn : TimeSpan.Zero;
        foreach (var visual in (Visual[])[_number.Visual, _buttons.Visual])
        {
            visual.Opacity = 0;
        }

        var at = _number.Visual.Offset;
        _number.Visual.Offset = at with { Y = at.Y + 14 };
        _motion.Fade(_number.Visual, 1, Motion.Fading, delay: delay);
        _motion.Slide(_number.Visual, new Vector2(at.X, at.Y), Motion.Opening, delay: delay);
        _motion.Fade(_buttons.Visual, 1, Motion.Fading, delay: start);

        // The tabs shoot out one after another, like a thumb along the pages of a book. Until then they are not there,
        // because the page that hides them is still opening.
        _edge.Opacity = 0;
        _motion.Fade(_edge, 1, TimeSpan.FromMilliseconds(1), delay: start);
        var step = TimeSpan.FromMilliseconds(Math.Min(38, 760.0 / Math.Max(1, _tabs.Length)));
        for (var i = 0; i < _tabs.Length; i++)
        {
            var place = PlaceOf(i);
            _motion.Spring(
                _tabs[i].Visual,
                place - new Vector2(_layout.Tabs[i].Width, 0),
                place + new Vector2(PageLayout.Pull, 0),
                place,
                start + (i * step)
            );
        }
    }

    private void Paint()
    {
        var scale = Scale * _fit;
        var page = new Vector2(PageLayout.Width, PageLayout.Height);
        _paper.Paint(page, scale, canvas =>
        {
            var sheet = new Box(0, 0, page.X, page.Y);
            canvas.Box(sheet, 0, _palette.Surface);
            Stationery.Paper(canvas, sheet, _palette.Surface);
        });
        _number.Paint(page, scale, canvas =>
        {
            var y = SessionPage.DrawNumber(canvas, _text, _session, _palette, _family);
            using var note = _text.Create(_note, _text.Interface, 13, Weight.Regular, PageLayout.Left.Width);
            canvas.Text(note, new Vector2(PageLayout.Pad, y + 6), _palette.Text.WithAlpha(_palette.Strength(0.72f)));
            if (_mark > 0)
            {
                const float radius = 36;
                Stationery.Seal(
                    canvas,
                    _text,
                    new Vector2(PageLayout.Pad + radius, y + 6 + note.Height + 16 + radius),
                    radius,
                    _mark,
                    _palette
                );
            }
        });
        var showsArtists = SessionPage.ShowArtists(_layout.Tabs);
        for (var i = 0; i < _tabs.Length; i++)
        {
            var (tab, name, shade, song) = (_layout.Tabs[i], _layout.Names[i], _shades[i], _session.Tabs[i]);
            _tabs[i]
                .Paint(new Vector2(Tuck + tab.Width, tab.Height), scale, canvas =>
                {
                    SessionPage.DrawTab(
                        canvas,
                        _text,
                        song,
                        tab with
                        {
                            X = Tuck,
                            Y = 0,
                        },
                        name.Width > 0 ? name with { X = name.X - tab.X + Tuck, Y = name.Y - tab.Y } : name,
                        shade,
                        showsArtists,
                        tuck: Tuck
                    );
                    SessionPage.DrawTime(canvas, song, tab with { X = Tuck, Y = 0 }, shade);
                });
            _tabs[i].Place(PlaceOf(i), scale);
        }

        PaintButtons();
    }

    private void PaintButtons() => _buttons.Paint(new Vector2(PageLayout.Width, PageLayout.Height), Scale * _fit, canvas =>
        {
            for (var i = 0; i < _actions.Length; i++)
            {
                var (action, box) = _actions[i];
                var isHovered = i == _hovered;
                using var label = _text.Create(
                    action.Label,
                    _text.Interface,
                    action.IsMain ? 14.5f : LabelSize,
                    Weight.Semibold,
                    box.Width - 18,
                    1
                );
                var y = box.Y + ((box.Height - label.Height) / 2);
                if (action.IsMain)
                {
                    canvas.Box(box, box.Height / 2, _palette.Text.WithAlpha(isHovered ? 1 : 0.92));
                    canvas.Text(label, new Vector2(box.X + ((box.Width - label.Width) / 2), y), _palette.Surface);
                }
                else
                {
                    if (isHovered)
                    {
                        canvas.Box(box with { Width = label.Width + 20 }, box.Height / 2, _palette.Text.WithAlpha(0.1));
                    }

                    canvas.Text(label, new Vector2(box.X + 10, y), _palette.Text.WithAlpha(isHovered ? 1 : 0.9));
                }
            }
        });
}
