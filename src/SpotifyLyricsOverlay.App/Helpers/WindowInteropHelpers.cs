using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SpotifyLyricsOverlay.App.Helpers;

public static class WindowInteropHelpers
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExLayered = 0x00080000;

    public static void SetClickThrough(Window window, bool isEnabled)
    {
        ArgumentNullException.ThrowIfNull(window);

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var extendedStyle = GetWindowLong(handle, GwlExStyle);
        var updatedStyle = isEnabled
            ? extendedStyle | WsExTransparent | WsExLayered
            : extendedStyle & ~WsExTransparent;
        SetWindowLong(handle, GwlExStyle, updatedStyle);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
    private static extern nint GetWindowLongPtr64(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)]
    private static extern int GetWindowLong32(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr", SetLastError = true)]
    private static extern nint SetWindowLongPtr64(nint hWnd, int nIndex, nint dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)]
    private static extern int SetWindowLong32(nint hWnd, int nIndex, int dwNewLong);

    private static int GetWindowLong(nint handle, int index)
    {
        return IntPtr.Size == 8
            ? unchecked((int)GetWindowLongPtr64(handle, index).ToInt64())
            : GetWindowLong32(handle, index);
    }

    private static void SetWindowLong(nint handle, int index, int value)
    {
        if (IntPtr.Size == 8)
        {
            SetWindowLongPtr64(handle, index, value);
            return;
        }

        SetWindowLong32(handle, index, value);
    }
}
