using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls.Dialogs;

namespace TrackRecord.Platform;

/// <summary>The windows Windows itself uses to open and to save a file.</summary>
internal static unsafe class FileDialog
{
    private const int LongestPath = 1024;

    /// <summary>The kind of file a copy is. Pairs of a name and a pattern, each closed by a zero.</summary>
    private const string Filter = "Track Record copy\0*.json\0\0";

    /// <returns>Where to save, or null if the user changed their mind.</returns>
    public static string? Save(HWND owner, string title, string name) => Show(owner, title, name, isSaving: true);

    /// <returns>The file to open, or null if the user changed their mind.</returns>
    public static string? Open(HWND owner, string title) => Show(owner, title, string.Empty, isSaving: false);

    private static string? Show(HWND owner, string title, string name, bool isSaving)
    {
        var path = stackalloc char[LongestPath];
        name.AsSpan().CopyTo(new Span<char>(path, LongestPath - 1));
        fixed (
            char* filter = Filter,
                caption = title,
                extension = "json",
                folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        )
        {
            var dialog = new OPENFILENAMEW
            {
                lStructSize = (uint)sizeof(OPENFILENAMEW),
                hwndOwner = owner,
                lpstrFilter = filter,
                lpstrFile = new PWSTR(path),
                nMaxFile = LongestPath,
                lpstrTitle = caption,
                lpstrInitialDir = folder,
                lpstrDefExt = extension,
                Flags =
                    OPEN_FILENAME_FLAGS.OFN_EXPLORER
                    | OPEN_FILENAME_FLAGS.OFN_NOCHANGEDIR
                    | OPEN_FILENAME_FLAGS.OFN_HIDEREADONLY
                    | OPEN_FILENAME_FLAGS.OFN_PATHMUSTEXIST
                    | (isSaving ? OPEN_FILENAME_FLAGS.OFN_OVERWRITEPROMPT : OPEN_FILENAME_FLAGS.OFN_FILEMUSTEXIST),
            };
            return (isSaving ? PInvoke.GetSaveFileName(&dialog) : PInvoke.GetOpenFileName(&dialog)) ? new string(path) : null;
        }
    }
}
