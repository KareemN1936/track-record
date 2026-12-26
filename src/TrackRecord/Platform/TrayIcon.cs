using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord.Platform;

/// <summary>The notification-area icon.</summary>
internal sealed unsafe class TrayIcon : IDisposable
{
    private const uint CallbackMessage = PInvoke.WM_APP + 1;
    private const uint IconId = 1;

    /// <summary>The number the compiler gives the application icon.</summary>
    private const int ApplicationIcon = 32512;

    private readonly HWND _window;
    private readonly Func<IReadOnlyList<MenuEntry>> _menu;
    private readonly Action _clicked;
    private readonly uint _taskbarCreated;
    private readonly HICON _icon;
    private Action? _notificationClicked;
    private string _tip = "Track Record";

    public TrayIcon(HWND window, Action clicked, Func<IReadOnlyList<MenuEntry>> menu)
    {
        _window = window;
        _clicked = clicked;
        _menu = menu;
        _taskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");

        // Asked for at the size of the notification area, so that Windows shows the small drawing and does not shrink a larger one.
        _icon = (HICON)
            PInvoke
                .LoadImage(
                    (HINSTANCE)PInvoke.GetModuleHandle((PCWSTR)null).Value,
                    (PCWSTR)(char*)ApplicationIcon,
                    GDI_IMAGE_TYPE.IMAGE_ICON,
                    PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSMICON),
                    PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYSMICON),
                    IMAGE_FLAGS.LR_DEFAULTCOLOR
                )
                .Value;
        Add();
    }

    /// <summary>Shows a short Windows notification.</summary>
    public void Notify(string title, string text, Action clicked)
    {
        _notificationClicked = clicked;
        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_INFO;
        data.szInfoTitle = title;
        data.szInfo = text;
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, &data);
    }

    /// <summary>What the icon says when the pointer rests on it.</summary>
    public void Describe(string text)
    {
        if (text == _tip)
        {
            return;
        }

        _tip = text;
        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_TIP;
        data.szTip = text;
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, &data);
    }

    public nint? Handle(uint message, nint @long)
    {
        if (message == _taskbarCreated)
        {
            // Explorer restarted and forgot every icon.
            Add();
            return 0;
        }

        if (message != CallbackMessage)
        {
            return null;
        }

        switch ((uint)@long & 0xFFFF)
        {
            case PInvoke.WM_LBUTTONUP:
                _clicked();
                break;
            case PInvoke.NIN_BALLOONUSERCLICK:
                _notificationClicked?.Invoke();
                break;
            case PInvoke.WM_RBUTTONUP:
            case PInvoke.WM_CONTEXTMENU:
                PopupMenu.Show(_window, _menu());
                break;
        }

        return 0;
    }

    public void Dispose()
    {
        var data = Describe();
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, &data);
        PInvoke.DestroyIcon(_icon);
    }

    private void Add()
    {
        var data = Describe();
        data.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_TIP;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _icon;
        data.szTip = _tip;
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, &data);
    }

    private NOTIFYICONDATAW Describe() =>
        new()
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _window,
            uID = IconId,
        };
}
