using TrackRecord.Rendering;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord.Platform;

/// <summary>The ordinary Windows tooltip, which names a button when the pointer rests on it.</summary>
internal sealed unsafe class Tooltip : IDisposable
{
    private readonly HWND _owner;
    private readonly HWND _window;
    private string? _text;

    public Tooltip(HWND owner)
    {
        _owner = owner;
        fixed (char* className = PInvoke.TOOLTIPS_CLASS)
        {
            _window = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_NOACTIVATE,
                className,
                null,
                WINDOW_STYLE.WS_POPUP | (WINDOW_STYLE)(PInvoke.TTS_ALWAYSTIP | PInvoke.TTS_NOPREFIX),
                0,
                0,
                0,
                0,
                owner,
                HMENU.Null,
                HINSTANCE.Null,
                null
            );
        }
    }

    /// <summary>Names the thing in this box, or nothing if there is no text.</summary>
    public void Set(string? text, Box box, float scale)
    {
        if (text == _text)
        {
            return;
        }

        var tool = Describe();
        if (_text is not null)
        {
            PInvoke.SendMessage(_window, PInvoke.TTM_DELTOOLW, default, (LPARAM)(nint)(&tool));
        }

        _text = text;
        if (text is null)
        {
            return;
        }

        tool.rect = new RECT
        {
            left = (int)(box.X * scale),
            top = (int)(box.Y * scale),
            right = (int)MathF.Ceiling(box.Right * scale),
            bottom = (int)MathF.Ceiling(box.Bottom * scale),
        };
        fixed (char* characters = text)
        {
            tool.lpszText = characters;
            PInvoke.SendMessage(_window, PInvoke.TTM_ADDTOOLW, default, (LPARAM)(nint)(&tool));
        }
    }

    public void Dispose() => PInvoke.DestroyWindow(_window);

    private TTTOOLINFOW Describe() =>
        new()
        {
            cbSize = (uint)sizeof(TTTOOLINFOW),
            uFlags = TOOLTIP_FLAGS.TTF_SUBCLASS,
            hwnd = _owner,
            uId = 1,
        };
}
