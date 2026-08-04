using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SpotifyLyricsOverlay.App.Services;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint VkK = 0x4B;
    private const uint VkL = 0x4C;
    private const uint VkUp = 0x26;
    private const uint VkDown = 0x28;

    private readonly Window _window;
    private HwndSource? _source;
    private nint _handle;
    private bool _isDisposed;

    public GlobalHotkeyService(Window window)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
    }

    public event EventHandler? ToggleOverlayRequested;

    public event EventHandler? ToggleClickThroughRequested;

    public event EventHandler? IncreaseOffsetRequested;

    public event EventHandler? DecreaseOffsetRequested;

    public string RegistrationStatus { get; private set; } = "Global shortcuts not registered.";

    public void Register()
    {
        if (_source is not null)
        {
            return;
        }

        _handle = new WindowInteropHelper(_window).Handle;
        if (_handle == IntPtr.Zero)
        {
            RegistrationStatus = "Global shortcuts unavailable until the main window handle exists.";
            return;
        }

        _source = HwndSource.FromHwnd(_handle);
        _source?.AddHook(OnWindowMessage);

        var registeredCount = 0;
        registeredCount += RegisterHotkey(HotkeyId.ToggleOverlay, ModControl | ModAlt, VkL) ? 1 : 0;
        registeredCount += RegisterHotkey(HotkeyId.ToggleClickThrough, ModControl | ModAlt, VkK) ? 1 : 0;
        registeredCount += RegisterHotkey(HotkeyId.IncreaseOffset, ModControl | ModAlt, VkUp) ? 1 : 0;
        registeredCount += RegisterHotkey(HotkeyId.DecreaseOffset, ModControl | ModAlt, VkDown) ? 1 : 0;

        RegistrationStatus = registeredCount == 4
            ? "Global shortcuts registered."
            : $"Global shortcuts partially registered ({registeredCount}/4).";
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        if (_handle != IntPtr.Zero)
        {
            foreach (var id in Enum.GetValues<HotkeyId>())
            {
                UnregisterHotKey(_handle, (int)id);
            }
        }

        _source?.RemoveHook(OnWindowMessage);
        _source = null;
    }

    private bool RegisterHotkey(HotkeyId id, uint modifiers, uint virtualKey)
    {
        if (RegisterHotKey(_handle, (int)id, modifiers, virtualKey))
        {
            return true;
        }

        Debug.WriteLine($"Could not register global hotkey {id}. Win32 error: {Marshal.GetLastWin32Error()}");
        return false;
    }

    private nint OnWindowMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != WmHotkey)
        {
            return IntPtr.Zero;
        }

        handled = true;
        switch ((HotkeyId)wParam.ToInt32())
        {
            case HotkeyId.ToggleOverlay:
                ToggleOverlayRequested?.Invoke(this, EventArgs.Empty);
                break;
            case HotkeyId.ToggleClickThrough:
                ToggleClickThroughRequested?.Invoke(this, EventArgs.Empty);
                break;
            case HotkeyId.IncreaseOffset:
                IncreaseOffsetRequested?.Invoke(this, EventArgs.Empty);
                break;
            case HotkeyId.DecreaseOffset:
                DecreaseOffsetRequested?.Invoke(this, EventArgs.Empty);
                break;
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(nint hWnd, int id);

    private enum HotkeyId
    {
        ToggleOverlay = 1,
        ToggleClickThrough = 2,
        IncreaseOffset = 3,
        DecreaseOffset = 4
    }
}
