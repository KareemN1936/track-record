using System.Buffers.Binary;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Memory;
using Windows.Win32.System.Ole;

namespace TrackRecord.Platform;

/// <summary>Puts a picture or a few words on the clipboard, ready to paste into a chat.</summary>
internal static unsafe class Clipboard
{
    /// <returns>Whether the picture can be pasted. Another program may hold the clipboard.</returns>
    public static bool SetPicture(HWND owner, byte[] png, byte[] pixels, int width, int height)
    {
        if (!PInvoke.OpenClipboard(owner))
        {
            return false;
        }

        PInvoke.EmptyClipboard();
        Put(PInvoke.RegisterClipboardFormat("PNG"), png);

        // Older programs only know bitmaps, whose first row is the lowest.
        const int header = 40;
        var stride = width * 4;
        var bitmap = new byte[header + pixels.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bitmap, header);
        BinaryPrimitives.WriteInt32LittleEndian(bitmap.AsSpan(4), width);
        BinaryPrimitives.WriteInt32LittleEndian(bitmap.AsSpan(8), height);
        BinaryPrimitives.WriteInt16LittleEndian(bitmap.AsSpan(12), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bitmap.AsSpan(14), 32);
        for (var y = 0; y < height; y++)
        {
            pixels.AsSpan(y * stride, stride).CopyTo(bitmap.AsSpan(header + ((height - 1 - y) * stride)));
        }

        var isSet = Put((uint)CLIPBOARD_FORMAT.CF_DIB, bitmap);
        PInvoke.CloseClipboard();
        return isSet;
    }

    public static bool SetText(HWND owner, string text)
    {
        if (!PInvoke.OpenClipboard(owner))
        {
            return false;
        }

        PInvoke.EmptyClipboard();
        var isSet = Put(
            (uint)CLIPBOARD_FORMAT.CF_UNICODETEXT,
            System.Text.Encoding.Unicode.GetBytes(text.ReplaceLineEndings("\r\n") + '\0')
        );
        PInvoke.CloseClipboard();
        return isSet;
    }

    private static bool Put(uint format, byte[] data)
    {
        var memory = PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, (nuint)data.Length);
        if (memory.IsNull)
        {
            return false;
        }

        data.CopyTo(new Span<byte>(PInvoke.GlobalLock(memory), data.Length));
        PInvoke.GlobalUnlock(memory);

        // Windows owns the memory once this succeeds.
        if (PInvoke.SetClipboardData(format, (HANDLE)(nint)memory.Value).IsNull)
        {
            PInvoke.GlobalFree(memory);
            return false;
        }

        return true;
    }
}
