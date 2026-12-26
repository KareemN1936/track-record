using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord.Platform;

/// <summary>One entry of a menu. Entries without an action are separators or open a list.</summary>
internal sealed record MenuEntry(string Text, Action? Action = null, bool IsChecked = false, IReadOnlyList<MenuEntry>? Children = null)
{
    public static MenuEntry Separator { get; } = new(string.Empty);
}

/// <summary>A normal Windows menu at the pointer, so it works by keyboard and with a screen reader.</summary>
internal static unsafe class PopupMenu
{
    /// <summary>For names that come from the user: Windows underlines the letter after a single ampersand.</summary>
    public static string Plain(string name) => name.Replace("&", "&&", StringComparison.Ordinal);

    public static void Show(HWND window, IReadOnlyList<MenuEntry> entries)
    {
        var actions = new List<Action>();
        var menu = Build(entries, actions);
        System.Drawing.Point at;
        PInvoke.GetCursorPos(&at);

        // Without this Windows leaves the menu open when the user clicks elsewhere.
        PInvoke.SetForegroundWindow(window);
        var chosen = PInvoke.TrackPopupMenuEx(
            menu,
            (uint)(TRACK_POPUP_MENU_FLAGS.TPM_RETURNCMD | TRACK_POPUP_MENU_FLAGS.TPM_NONOTIFY | TRACK_POPUP_MENU_FLAGS.TPM_RIGHTBUTTON),
            at.X,
            at.Y,
            window,
            null
        );
        PInvoke.DestroyMenu(menu);
        if (chosen.Value > 0)
        {
            actions[chosen.Value - 1]();
        }
    }

    private static HMENU Build(IReadOnlyList<MenuEntry> entries, List<Action> actions)
    {
        var menu = PInvoke.CreatePopupMenu();
        foreach (var entry in entries)
        {
            fixed (char* text = entry.Text)
            {
                if (entry.Children is { } children)
                {
                    PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_POPUP, (nuint)Build(children, actions).Value, text);
                }
                else if (entry.Action is null)
                {
                    PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, null);
                }
                else
                {
                    actions.Add(entry.Action);
                    PInvoke.AppendMenu(
                        menu,
                        entry.IsChecked ? MENU_ITEM_FLAGS.MF_CHECKED : MENU_ITEM_FLAGS.MF_STRING,
                        (nuint)actions.Count,
                        text
                    );
                }
            }
        }

        return menu;
    }
}
