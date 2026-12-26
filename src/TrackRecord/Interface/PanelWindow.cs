using System.Numerics;
using TrackRecord.Placement;
using TrackRecord.Platform;
using TrackRecord.Rendering;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord.Interface;

/// <summary>Where a panel should open.</summary>
/// <param name="Overlay">The overlay, which must stay visible.</param>
/// <param name="Later">Where the overlay would be in the shapes it can get while the panel is open.</param>
/// <param name="Last">Where the user left the panel the last time, or null if it was never moved.</param>
internal sealed record PanelPlace(PixelBox Overlay, IReadOnlyList<PixelBox> Later, PixelBox? Last);

/// <summary>
/// A panel that opens beside the overlay and can be dragged by any empty part of it. It closes when the user clicks
/// elsewhere or presses Escape, and works fully by keyboard. What is on it is a list of items; the panel finds the one
/// under the pointer or in focus.
/// </summary>
internal abstract unsafe class PanelWindow : NativeWindow
{
    protected const float Pad = 24;

    /// <summary>
    /// Windows may refuse to bring the panel to the front and take the focus straight back. Losing it that early says
    /// nothing about the user, so the panel stays.
    /// </summary>
    private const long OpeningTime = 1000;

    private readonly GraphicsDevice _device;
    private readonly Motion _motion;
    private readonly DesktopWindowTarget _target;
    private readonly ContainerVisual _root;
    private readonly Picture _picture;
    private readonly Tooltip _tooltip;
    private readonly long _opened = Environment.TickCount64;

    private Item? _dragged;

    /// <summary>Set while the panel itself is dragged: where the pointer and the panel were.</summary>
    private (System.Drawing.Point Pointer, PixelBox Panel)? _move;
    private bool _isPlacing;
    private int _focus = -1;
    private bool _isClosing;

    /// <summary>Set once a window of Windows is on its way that belongs to this panel, until the user comes back.</summary>
    private bool _staysOpen;

    protected PanelWindow(GraphicsDevice device, TextEngine text, Motion motion, string title, Vector2 size)
        : base(title, WINDOW_STYLE.WS_POPUP, WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW)
    {
        _device = device;
        _motion = motion;
        Text = text;
        Size = size;
        _picture = new Picture(device);
        _tooltip = new Tooltip(Handle);
        _root = device.Compositor.CreateContainerVisual();
        _root.Children.InsertAtTop(_picture.Visual);
        _root.Opacity = 0;
        _target = CompositionInterop.CreateTarget(device.Compositor, Handle);
        _target.Root = _root;
        _device.Restored += Refresh;
    }

    public event Action? Closed;

    /// <summary>Where the user left the panel, or null if it opened by itself where it is.</summary>
    public PixelBox? Left { get; private set; }

    protected TextEngine Text { get; }

    protected Vector2 Size { get; }

    protected List<Item> Items { get; } = [];

    protected Item? Hovered { get; private set; }

    protected abstract Palette Palette { get; }

    protected Item? Focused => _focus >= 0 && _focus < Items.Count ? Items[_focus] : null;

    /// <summary>Whether the user is working with the keyboard.</summary>
    protected bool ShowsFocus { get; private set; }

    /// <summary>True while a menu of this panel is open, which takes the focus without leaving the panel.</summary>
    protected bool IsInMenu { get; private set; }

    public void Refresh()
    {
        if (_isClosing)
        {
            return;
        }

        _root.Scale = new Vector3(Scale, Scale, 1);
        _picture.Paint(Size, Scale, canvas =>
        {
            DrawSurface(canvas);
            Draw(canvas);
            foreach (var item in Items)
            {
                item.Draw(canvas, item);
            }

            if (ShowsFocus && Focused is { } focused)
            {
                canvas.Outline(focused.Box.Shrink(-3), 11, 2, Palette.Text);
            }
        });
    }

    public void Close()
    {
        if (_isClosing)
        {
            return;
        }

        _isClosing = true;
        Closed?.Invoke();
        Dispose();
    }

    public override void Dispose()
    {
        _isClosing = true;
        _device.Restored -= Refresh;
        _picture.Dispose();
        _tooltip.Dispose();
        _target.Dispose();
        base.Dispose();
    }

    /// <summary>The overlay has changed. If it is under the panel now, the panel makes room.</summary>
    public void MakeRoom(PanelPlace place)
    {
        if (PixelBounds.OverlapWith(place.Overlay) > 0)
        {
            Left = null;
            Put(place with { Last = null });
        }
    }

    /// <summary>Shows the panel where the user left it, or else next to the overlay, where both can be seen.</summary>
    protected void Open(PanelPlace place)
    {
        Put(place);
        Refresh();
        PInvoke.ShowWindow(Handle, SHOW_WINDOW_CMD.SW_SHOW);
        PInvoke.SetForegroundWindow(Handle);
        _motion.Fade(_root, 1, Motion.Quick);
    }

    protected virtual void DrawSurface(Canvas canvas)
    {
        var panel = new Box(0, 0, Size.X, Size.Y);
        canvas.Box(panel, 16, Palette.Surface);
        canvas.Texture(panel, 16, Texture.Paper, Palette.IsLight ? 0.03f : 0.06f);
        canvas.Outline(panel, 16, 1, Palette.Text.WithAlpha(0.14));
    }

    /// <summary>Draws everything that is not an item. The surface is already there.</summary>
    protected abstract void Draw(Canvas canvas);

    /// <returns>Whether the key was used.</returns>
    protected virtual bool OnKey(VIRTUAL_KEY key) => false;

    protected virtual void OnCharacter(char character) { }

    protected virtual void OnItemMenu(Item item) { }

    protected void ShowMenu(IReadOnlyList<MenuEntry> entries) => KeepOpen(() => PopupMenu.Show(Handle, entries));

    /// <summary>For something that takes the focus until it is over, without leaving the panel.</summary>
    protected void KeepOpen(Action action)
    {
        IsInMenu = true;
        try
        {
            action();
        }
        finally
        {
            IsInMenu = false;
        }

        Refresh();
    }

    /// <summary>For something that takes the focus a little later.</summary>
    protected void StayOpen() => _staysOpen = true;

    protected void Focus(Item? item) => _focus = item is null ? -1 : Items.IndexOf(item);

    protected override void OnPointerMove(Vector2 at)
    {
        if (_move is { } move)
        {
            var pointer = PointerOnScreen();
            if (pointer != move.Pointer || Left is not null)
            {
                Left = move.Panel with { X = move.Panel.X + pointer.X - move.Pointer.X, Y = move.Panel.Y + pointer.Y - move.Pointer.Y };
                Move(Left.Value.X, Left.Value.Y, Left.Value.Width, Left.Value.Height);
            }

            return;
        }

        if (_dragged is not null)
        {
            _dragged.Slide!(SliderValue(_dragged, at));
            Refresh();
            return;
        }

        var item = ItemAt(at);
        PInvoke.SetCursor(PInvoke.LoadCursor(HINSTANCE.Null, item is { IsButton: true } ? PInvoke.IDC_HAND : PInvoke.IDC_ARROW));
        if (item != Hovered)
        {
            Hovered = item;
            _tooltip.Set(item?.Tip, item?.Box ?? default, Scale);
            Refresh();
        }
    }

    protected override void OnPointerLeave()
    {
        Hovered = null;
        _tooltip.Set(null, default, Scale);
        Refresh();
    }

    protected override void OnPointerDown(Vector2 at)
    {
        ShowsFocus = false;
        if (ItemAt(at) is not { } item)
        {
            _move = (PointerOnScreen(), PixelBounds);
            PInvoke.SetCapture(Handle);
            Refresh();
            return;
        }

        if (item.TakesFocus)
        {
            Focus(item);
        }

        if (item.Slide is not null)
        {
            _dragged = item;
            PInvoke.SetCapture(Handle);
            item.Slide(SliderValue(item, at));
        }
        else
        {
            item.Press();
        }

        Refresh();
    }

    protected override void OnPointerUp(Vector2 at)
    {
        if (_dragged is not null || _move is not null)
        {
            PInvoke.ReleaseCapture();
        }
    }

    protected override void OnContextMenu()
    {
        if (ItemAt(PointerPosition()) is { } item)
        {
            OnItemMenu(item);
        }
    }

    protected override void OnScaleChanged()
    {
        // Resizing here can put most of the panel back on the other monitor, which reports another change at once.
        if (_move is not null && !_isPlacing)
        {
            // Dragged to a monitor with other scaling: keep the apparent size, and the same spot under the pointer.
            _isPlacing = true;
            var pointer = PointerOnScreen();
            var bounds = PixelBounds;
            var (width, height) = PixelSize;
            var x = pointer.X - (int)((double)(pointer.X - bounds.X) / bounds.Width * width);
            var y = pointer.Y - (int)((double)(pointer.Y - bounds.Y) / bounds.Height * height);
            _move = (pointer, new PixelBox(x, y, width, height));
            Move(x, y, width, height);
            _isPlacing = false;
        }

        Refresh();
    }

    protected override nint? OnMessage(uint message, nuint wide, nint @long)
    {
        switch (message)
        {
            case PInvoke.WM_ACTIVATE when (wide & 0xFFFF) != 0:
                _staysOpen = false;
                return null;
            case PInvoke.WM_ACTIVATE when !_isClosing && !IsInMenu && !_staysOpen && Environment.TickCount64 - _opened > OpeningTime:
                // Closing destroys this window, which must wait until Windows has finished this message.
                Windows.System.DispatcherQueue.GetForCurrentThread().TryEnqueue(Close);
                return 0;
            case PInvoke.WM_CAPTURECHANGED:
                // The button was released, or Windows took the pointer away in the middle of a drag.
                _dragged = null;
                _move = null;
                return 0;
            case PInvoke.WM_KEYDOWN:
                HandleKey((VIRTUAL_KEY)wide);
                return 0;
            case PInvoke.WM_CHAR:
                OnCharacter((char)wide);
                return 0;
            case PInvoke.WM_CLOSE:
                Close();
                return 0;
            case PInvoke.WM_SETCURSOR:
                return 1;
            default:
                return null;
        }
    }

    protected void Write(
        Canvas canvas,
        string text,
        Box box,
        Shade shade,
        float size = 13,
        bool alignRight = false,
        Weight weight = Weight.Regular
    )
    {
        using var block = Text.Create(text, Text.Interface, size, weight, box.Width, 1);
        canvas.Text(
            block,
            new Vector2(alignRight ? box.Right - MathF.Min(block.Width, box.Width) : box.X, box.Y + ((box.Height - block.Height) / 2)),
            shade
        );
    }

    protected void WriteCentred(Canvas canvas, string text, Box box, Shade shade, float size = 13, Weight weight = Weight.Medium)
    {
        using var block = Text.Create(text, Text.Interface, size, weight, box.Width, 1);
        canvas.Text(
            block,
            new Vector2(box.X + MathF.Max(0, (box.Width - block.Width) / 2), box.Y + ((box.Height - block.Height) / 2)),
            shade
        );
    }

    /// <summary>A round button with an icon on it.</summary>
    protected void AddIcon(string icon, float size, Box box, Action press, string tip, Shade? ink = null, Func<bool>? isEnabled = null) =>
        Items.Add(new Item(box, press, (canvas, item) =>
            {
                var shade = ink ?? Palette.Text;
                if (item == Hovered)
                {
                    canvas.Box(box, box.Height / 2, shade.WithAlpha(0.1));
                }

                using var glyph = Text.Create(icon, Text.Icons, size, Weight.Regular, 40, 1);
                canvas.Text(
                    glyph,
                    new Vector2(box.X + ((box.Width - glyph.Width) / 2), box.Y + ((box.Height - glyph.Height) / 2) + IconDrop(size)),
                    shade.WithAlpha(
                        !item.IsEnabled() ? 0.3
                        : item == Hovered ? 1
                        : 0.7
                    )
                );
            }) { IsEnabled = isEnabled ?? (static () => true), Tip = tip });

    /// <summary>A row of words with a switch at its end.</summary>
    protected void DrawToggle(Canvas canvas, Item item, string label, bool isOn, float indent = 0)
    {
        var strength = item.IsEnabled() ? 1 : 0.4;
        var box = item.Box with { X = item.Box.X + 8, Width = item.Box.Width - 16 };
        if (item == Hovered)
        {
            canvas.Box(item.Box, 8, Palette.Text.WithAlpha(0.05));
        }

        Write(
            canvas,
            label,
            box with
            {
                X = box.X + indent,
                Width = box.Width - indent - 52,
            },
            Palette.Text.WithAlpha(0.92 * strength),
            13.5f
        );
        var track = new Box(box.Right - 38, box.Y + ((box.Height - 20) / 2), 38, 20);
        if (isOn)
        {
            canvas.Box(track, 10, Palette.Accent);
            canvas.Box(new Box(track.Right - 17, track.Y + 3, 14, 14), 7, Palette.Surface);
        }
        else
        {
            canvas.Outline(track, 10, 1.5f, Palette.Text.WithAlpha(0.5 * strength));
            canvas.Box(new Box(track.X + 5, track.Y + 5, 10, 10), 5, Palette.Text.WithAlpha(0.7 * strength));
        }
    }

    /// <summary>Icons sit a little high in their line. This much lower, they are level with words.</summary>
    protected static float IconDrop(float size) => size * 0.15f;

    private static float SliderValue(Item item, Vector2 at) => Math.Clamp((at.X - item.Box.X - 8) / (item.Box.Width - 16), 0, 1);

    private Item? ItemAt(Vector2 at) => Items.FindLast(item => item.Box.Contains(at) && item.IsEnabled());

    private void HandleKey(VIRTUAL_KEY key)
    {
        if (OnKey(key))
        {
            return;
        }

        switch (key)
        {
            case VIRTUAL_KEY.VK_ESCAPE:
                Close();
                return;
            case VIRTUAL_KEY.VK_TAB:
                MoveFocus((PInvoke.GetKeyState((int)VIRTUAL_KEY.VK_SHIFT) & 0x8000) != 0 ? -1 : 1);
                break;
            case VIRTUAL_KEY.VK_SPACE or VIRTUAL_KEY.VK_RETURN when Focused is { Slide: null } item:
                item.Press();
                break;
            case VIRTUAL_KEY.VK_LEFT or VIRTUAL_KEY.VK_DOWN when Focused is { Slide: { } slide } item:
                slide(Math.Clamp(item.Value() - item.Step, 0, 1));
                break;
            case VIRTUAL_KEY.VK_RIGHT or VIRTUAL_KEY.VK_UP when Focused is { Slide: { } slide } item:
                slide(Math.Clamp(item.Value() + item.Step, 0, 1));
                break;
            case VIRTUAL_KEY.VK_LEFT or VIRTUAL_KEY.VK_UP:
                MoveFocus(-1);
                break;
            case VIRTUAL_KEY.VK_RIGHT or VIRTUAL_KEY.VK_DOWN:
                MoveFocus(1);
                break;
            case VIRTUAL_KEY.VK_APPS when Focused is { } item:
                OnItemMenu(item);
                break;
            default:
                return;
        }

        ShowsFocus = true;
        Refresh();
    }

    private void MoveFocus(int step)
    {
        var next = _focus < Items.Count ? _focus : -1;
        for (var i = 0; i < Items.Count; i++)
        {
            next = next < 0 ? (step > 0 ? 0 : Items.Count - 1) : (next + step + Items.Count) % Items.Count;
            if (Items[next].IsEnabled() && Items[next].TakesFocus)
            {
                _focus = next;
                return;
            }
        }
    }

    private PixelBox PixelBounds
    {
        get
        {
            var bounds = Bounds;
            return new PixelBox(bounds.left, bounds.top, bounds.right - bounds.left, bounds.bottom - bounds.top);
        }
    }

    private (int Width, int Height) PixelSize => ((int)MathF.Ceiling(Size.X * Scale), (int)MathF.Ceiling(Size.Y * Scale));

    private void Put(PanelPlace place)
    {
        if (place.Last is { } last && On(Monitors.Containing(last).Work) is var (seen, width, height))
        {
            var box = Placing.Inside(new PixelBox(last.X, last.Y, width, height), seen, 0);
            if (box.OverlapWith(place.Overlay) <= 0)
            {
                Left = box;
                Move(box.X, box.Y, box.Width, box.Height);
                return;
            }
        }

        var (work, wide, high) = On(Monitors.Containing(place.Overlay).Work);
        var spot = Placing.Beside(place.Overlay, place.Later, work, wide, high, (int)(12 * Scale));
        Move(spot.X, spot.Y, spot.Width, spot.Height);

        // Only a window that is on a monitor knows the scaling there.
        (PixelBox Work, int Width, int Height) On(PixelBox area)
        {
            Move(area.X + (area.Width / 2), area.Y + (area.Height / 2), 10, 10);
            var (across, down) = PixelSize;
            return (area, across, down);
        }
    }

    protected sealed class Item(Box box, Action press, Action<Canvas, Item> draw)
    {
        public Box Box { get; } = box;

        public Action Press { get; } = press;

        public Action<Canvas, Item> Draw { get; } = draw;

        public Func<bool> IsEnabled { get; init; } = static () => true;

        /// <summary>Set for sliders: takes the new position from 0 to 1.</summary>
        public Action<float>? Slide { get; init; }

        public Func<float> Value { get; init; } = static () => 0;

        /// <summary>How far one press of an arrow key moves a slider.</summary>
        public float Step { get; init; } = 0.05f;

        /// <summary>False for small extras that would only be in the way of someone using the keyboard.</summary>
        public bool TakesFocus { get; init; } = true;

        /// <summary>False for something that only explains itself.</summary>
        public bool IsButton { get; init; } = true;

        /// <summary>Said when the pointer rests on the item.</summary>
        public string? Tip { get; init; }

        /// <summary>What the item stands for, for menus.</summary>
        public object? Subject { get; init; }
    }
}
