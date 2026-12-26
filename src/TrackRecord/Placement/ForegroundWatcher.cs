using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;

namespace TrackRecord.Placement;

/// <summary>Reports when the user switches to another window or finishes moving one. Only runs while needed.</summary>
internal sealed unsafe class ForegroundWatcher : IDisposable
{
    private static ForegroundWatcher? s_current;

    private readonly Action _changed;
    private readonly HWINEVENTHOOK _foreground;
    private readonly HWINEVENTHOOK _moved;

    public ForegroundWatcher(Action changed)
    {
        _changed = changed;
        s_current = this;
        _foreground = Hook(PInvoke.EVENT_SYSTEM_FOREGROUND);
        _moved = Hook(PInvoke.EVENT_SYSTEM_MOVESIZEEND);
    }

    /// <summary>True if the active window fills the given monitor completely, taskbar included.</summary>
    public static bool IsFullscreen(MonitorArea monitor)
    {
        var window = PInvoke.GetForegroundWindow();
        if (window.IsNull)
        {
            return false;
        }

        Span<char> name = stackalloc char[64];
        int length;
        fixed (char* start = name)
        {
            length = PInvoke.GetClassName(window, start, name.Length);
        }

        // The desktop itself also covers the whole monitor.
        if (name[..length] is "Progman" or "WorkerW")
        {
            return false;
        }

        RECT bounds;
        PInvoke.GetWindowRect(window, &bounds);
        var full = monitor.Full;
        return bounds.left <= full.X && bounds.top <= full.Y && bounds.right >= full.Right && bounds.bottom >= full.Bottom;
    }

    public void Dispose()
    {
        PInvoke.UnhookWinEvent(_foreground);
        PInvoke.UnhookWinEvent(_moved);
        s_current = null;
    }

    private static HWINEVENTHOOK Hook(uint @event) =>
        PInvoke.SetWinEventHook(
            @event,
            @event,
            HMODULE.Null,
            &OnEvent,
            0,
            0,
            PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS
        );

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnEvent(HWINEVENTHOOK hook, uint @event, HWND window, int item, int child, uint thread, uint time) =>
        s_current?._changed();
}
