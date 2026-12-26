using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord.Placement;

/// <summary>
/// Looks at the screen once to find where it is empty. The picture stays in memory for a few milliseconds, is
/// reduced to a coarse map of "detail here, nothing there" and is wiped. It is never saved or sent.
/// </summary>
internal static class ScreenDetail
{
    private const int Tile = 8;
    private const int LargestWidth = 1400;

    /// <summary>Brightness difference inside a tile that counts as content rather than a soft gradient.</summary>
    private const int VisibleDifference = 26;

    /// <summary>Gives Windows time to redraw the screen without the overlay.</summary>
    private static readonly TimeSpan RedrawTime = TimeSpan.FromMilliseconds(60);

    /// <param name="overlay">Left out of the picture, so what is underneath can be judged.</param>
    /// <param name="area">Part of the screen to look at, in real pixels.</param>
    /// <returns>Null if Windows does not allow it, for example while the PC is locked.</returns>
    public static async Task<DetailMap?> ReadAsync(HWND overlay, PixelBox area)
    {
        if (!PInvoke.SetWindowDisplayAffinity(overlay, WINDOW_DISPLAY_AFFINITY.WDA_EXCLUDEFROMCAPTURE))
        {
            return null;
        }

        try
        {
            await Task.Delay(RedrawTime);
            return Read(area);
        }
        finally
        {
            PInvoke.SetWindowDisplayAffinity(overlay, WINDOW_DISPLAY_AFFINITY.WDA_NONE);
        }
    }

    /// <summary>Looks at the screen as it is, overlay included, which is enough to notice that something changed.</summary>
    public static DetailMap? ReadVisible(PixelBox area) => Read(area);

    private static unsafe DetailMap? Read(PixelBox area)
    {
        var shrink = Math.Max(1, (area.Width + LargestWidth - 1) / LargestWidth);
        var width = area.Width / shrink;
        var height = area.Height / shrink;
        var screen = PInvoke.GetDC(HWND.Null);
        if (screen.IsNull)
        {
            return null;
        }

        var memory = PInvoke.CreateCompatibleDC(screen);
        var info = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
            },
        };
        void* bits = null;
        var bitmap = PInvoke.CreateDIBSection(screen, &info, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        try
        {
            if (bitmap.IsNull || bits is null)
            {
                return null;
            }

            var before = PInvoke.SelectObject(memory, (HGDIOBJ)bitmap.Value);
            PInvoke.SetStretchBltMode(memory, STRETCH_BLT_MODE.COLORONCOLOR);
            var copied = PInvoke.StretchBlt(
                memory,
                0,
                0,
                width,
                height,
                screen,
                area.X,
                area.Y,
                width * shrink,
                height * shrink,
                ROP_CODE.SRCCOPY
            );
            PInvoke.SelectObject(memory, before);
            var pixels = new Span<byte>(bits, width * height * 4);
            var map = copied ? Reduce(pixels, width, height, shrink) : null;
            pixels.Clear();
            return map;
        }
        finally
        {
            PInvoke.DeleteObject((HGDIOBJ)bitmap.Value);
            PInvoke.DeleteDC(memory);
            PInvoke.ReleaseDC(HWND.Null, screen);
        }
    }

    private static DetailMap Reduce(ReadOnlySpan<byte> pixels, int width, int height, int shrink)
    {
        var columns = width / Tile;
        var rows = height / Tile;
        var detail = new float[columns * rows];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                int low = 255,
                    high = 0;
                for (var y = 0; y < Tile; y++)
                {
                    var index = ((((row * Tile) + y) * width) + (column * Tile)) * 4;
                    for (var x = 0; x < Tile; x++, index += 4)
                    {
                        var brightness = (pixels[index] + (pixels[index + 1] * 2) + pixels[index + 2]) >> 2;
                        low = Math.Min(low, brightness);
                        high = Math.Max(high, brightness);
                    }
                }

                detail[(row * columns) + column] = high - low > VisibleDifference ? 1 : 0;
            }
        }

        return new DetailMap(columns, rows, Tile * shrink, detail);
    }
}
