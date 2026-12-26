using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord.Platform;

/// <summary>A bare window whose whole content comes from the compositor. Input arrives in 96 DPI units.</summary>
internal abstract unsafe class NativeWindow : IDisposable
{
    private const string ClassName = "TrackRecord";

    private static readonly Dictionary<nint, NativeWindow> Windows = [];
    private static NativeWindow? s_creating;
    private static bool s_registered;

    private bool _tracksPointer;

    protected NativeWindow(string title, WINDOW_STYLE style, WINDOW_EX_STYLE extendedStyle)
    {
        Register();
        s_creating = this;
        try
        {
            fixed (
                char* className = ClassName,
                    titleText = title
            )
            {
                Handle = PInvoke.CreateWindowEx(
                    extendedStyle | WINDOW_EX_STYLE.WS_EX_NOREDIRECTIONBITMAP,
                    className,
                    titleText,
                    style,
                    0,
                    0,
                    1,
                    1,
                    HWND.Null,
                    HMENU.Null,
                    Instance,
                    null
                );
            }
        }
        finally
        {
            s_creating = null;
        }

        if (Handle.IsNull)
        {
            throw new InvalidOperationException($"Windows could not create a window ({Marshal.GetLastPInvokeError()}).");
        }

        Windows[Handle] = this;
        Scale = PInvoke.GetDpiForWindow(Handle) / 96f;
    }

    public HWND Handle { get; }

    public float Scale { get; private set; }

    protected static HINSTANCE Instance => (HINSTANCE)PInvoke.GetModuleHandle((PCWSTR)null).Value;

    /// <summary>Window position in real pixels, the only unit that is the same on every monitor.</summary>
    public RECT Bounds
    {
        get
        {
            RECT bounds;
            PInvoke.GetWindowRect(Handle, &bounds);
            return bounds;
        }
    }

    public void Move(int x, int y, int width, int height) =>
        PInvoke.SetWindowPos(
            Handle,
            HWND.Null,
            x,
            y,
            width,
            height,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER
        );

    public void SetTimer(int id, TimeSpan after)
    {
        var milliseconds = (uint)Math.Clamp(Math.Ceiling(after.TotalMilliseconds), 10, int.MaxValue);
        PInvoke.SetTimer(Handle, (nuint)id, milliseconds, null);
    }

    public void StopTimer(int id) => PInvoke.KillTimer(Handle, (nuint)id);

    public virtual void Dispose()
    {
        if (Windows.Remove(Handle))
        {
            PInvoke.DestroyWindow(Handle);
        }
    }

    protected virtual void OnPointerMove(Vector2 at) { }

    protected virtual void OnPointerLeave() { }

    protected virtual void OnPointerDown(Vector2 at) { }

    protected virtual void OnPointerUp(Vector2 at) { }

    protected virtual void OnContextMenu() { }

    /// <param name="at">Pointer position.</param>
    /// <param name="notches">Wheel movement; positive is away from the user.</param>
    /// <param name="control">Whether Ctrl is held.</param>
    protected virtual void OnWheel(Vector2 at, float notches, bool control) { }

    protected virtual void OnTimer(int id) { }

    protected virtual void OnScaleChanged() { }

    /// <summary>Handles a message the other methods do not cover. Returns null to let Windows handle it.</summary>
    protected virtual nint? OnMessage(uint message, nuint wide, nint @long) => null;

    protected Vector2 PointerPosition()
    {
        System.Drawing.Point point;
        PInvoke.GetCursorPos(&point);
        PInvoke.ScreenToClient(Handle, &point);
        return new Vector2(point.X, point.Y) / Scale;
    }

    protected static System.Drawing.Point PointerOnScreen()
    {
        System.Drawing.Point point;
        PInvoke.GetCursorPos(&point);
        return point;
    }

    private static void Register()
    {
        if (s_registered)
        {
            return;
        }

        fixed (char* className = ClassName)
        {
            var description = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WindowProcedure,
                hInstance = Instance,
                lpszClassName = className,
            };
            PInvoke.RegisterClassEx(&description);
        }

        s_registered = true;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WindowProcedure(HWND handle, uint message, WPARAM wide, LPARAM @long)
    {
        var window = Windows.GetValueOrDefault(handle) ?? s_creating;
        try
        {
            if (window?.Dispatch(message, wide, @long) is { } result)
            {
                return (LRESULT)result;
            }
        }
        catch (Exception exception)
        {
            // An exception must not cross into Windows; report it and end cleanly instead.
            CrashReport.Write(exception);
            Environment.Exit(1);
        }

        return PInvoke.DefWindowProc(handle, message, wide, @long);
    }

    private nint? Dispatch(uint message, nuint wide, nint @long)
    {
        switch (message)
        {
            case PInvoke.WM_MOUSEMOVE:
                TrackLeaving();
                OnPointerMove(ReadPoint(@long));
                return 0;
            case PInvoke.WM_MOUSELEAVE:
                _tracksPointer = false;
                OnPointerLeave();
                return 0;
            case PInvoke.WM_LBUTTONDOWN:
                OnPointerDown(ReadPoint(@long));
                return 0;
            case PInvoke.WM_LBUTTONUP:
                OnPointerUp(ReadPoint(@long));
                return 0;
            case PInvoke.WM_RBUTTONUP:
                OnContextMenu();
                return 0;
            case PInvoke.WM_MOUSEWHEEL:
                OnWheel(PointerPosition(), (short)(wide >> 16) / 120f, ((uint)wide & 0x0008) != 0);
                return 0;
            case PInvoke.WM_TIMER:
                OnTimer((int)wide);
                return 0;
            case PInvoke.WM_DPICHANGED:
                Scale = (ushort)wide / 96f;
                OnScaleChanged();
                return 0;
            default:
                return OnMessage(message, wide, @long);
        }
    }

    private void TrackLeaving()
    {
        if (_tracksPointer)
        {
            return;
        }

        var request = new TRACKMOUSEEVENT
        {
            cbSize = (uint)sizeof(TRACKMOUSEEVENT),
            dwFlags = TRACKMOUSEEVENT_FLAGS.TME_LEAVE,
            hwndTrack = Handle,
        };
        _tracksPointer = PInvoke.TrackMouseEvent(&request);
    }

    private Vector2 ReadPoint(nint packed) => new Vector2((short)packed, (short)(packed >> 16)) / Scale;
}
