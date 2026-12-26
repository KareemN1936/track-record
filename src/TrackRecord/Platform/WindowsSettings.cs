using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord.Platform;

internal static unsafe class WindowsSettings
{
    /// <summary>The "Animation effects" switch under Accessibility.</summary>
    public static bool AnimationsEnabled
    {
        get
        {
            BOOL enabled = true;
            PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETCLIENTAREAANIMATION, 0, &enabled, 0);
            return enabled;
        }
    }

    /// <summary>How long the user has not touched the keyboard or the mouse.</summary>
    public static TimeSpan IdleTime
    {
        get
        {
            var info = new LASTINPUTINFO { cbSize = (uint)sizeof(LASTINPUTINFO) };
            return PInvoke.GetLastInputInfo(&info)
                ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.dwTime))
                : TimeSpan.Zero;
        }
    }
}
