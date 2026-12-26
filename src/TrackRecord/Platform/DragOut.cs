using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.System.Ole;
using Windows.Win32.UI.Shell;

namespace TrackRecord.Platform;

/// <summary>Lets the user drag a file out of this app and drop it on a chat, a folder or a browser.</summary>
internal static unsafe class DragOut
{
    /// <summary>Whether the pointer that was just pressed is being dragged. Waits until that is clear.</summary>
    public static bool IsDragging(HWND window)
    {
        System.Drawing.Point at;
        PInvoke.GetCursorPos(&at);
        return PInvoke.DragDetect(window, at);
    }

    /// <summary>Returns once the file has been dropped or the user has let go of it.</summary>
    public static void Begin(HWND window, string path)
    {
        // Dragging between programs needs OLE, which the rest of the app does without.
        PInvoke.OleInitialize(null);
        IShellItem* item = null;
        IDataObject* data = null;
        try
        {
            var shellItem = IShellItem.IID_Guid;
            var dataObject = IDataObject.IID_Guid;
            var handler = PInvoke.BHID_DataObject;
            fixed (char* name = path)
            {
                if (PInvoke.SHCreateItemFromParsingName(name, null, &shellItem, (void**)&item).Failed)
                {
                    return;
                }
            }

            item->BindToHandler(null, &handler, &dataObject, (void**)&data);
            DROPEFFECT effect;
            PInvoke.SHDoDragDrop(window, data, null, DROPEFFECT.DROPEFFECT_COPY, &effect);
        }
        finally
        {
            if (data is not null)
            {
                data->Release();
            }

            if (item is not null)
            {
                item->Release();
            }

            PInvoke.OleUninitialize();
        }
    }
}
