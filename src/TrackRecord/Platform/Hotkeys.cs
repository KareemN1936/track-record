using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace TrackRecord.Platform;

/// <summary>Shortcuts that work in every app. One that another program already owns is simply left to it.</summary>
internal sealed class Hotkeys(HWND window) : IDisposable
{
    private const HOT_KEY_MODIFIERS ControlAlt = HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_ALT;

    private readonly Dictionary<int, Action> _actions = [];

    /// <summary>Registers Ctrl+Alt and a key.</summary>
    /// <returns>False if another program uses the combination.</returns>
    public bool Add(VIRTUAL_KEY key, Action action, bool repeats = false)
    {
        var id = _actions.Count + 1;
        var modifiers = repeats ? ControlAlt : ControlAlt | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        if (!PInvoke.RegisterHotKey(window, id, modifiers, (uint)key))
        {
            return false;
        }

        _actions[id] = action;
        return true;
    }

    public nint? Handle(uint message, nuint wide)
    {
        if (message != PInvoke.WM_HOTKEY || !_actions.TryGetValue((int)wide, out var action))
        {
            return null;
        }

        action();
        return 0;
    }

    public void Dispose() => Clear();

    public void Clear()
    {
        foreach (var id in _actions.Keys)
        {
            PInvoke.UnregisterHotKey(window, id);
        }

        _actions.Clear();
    }
}
