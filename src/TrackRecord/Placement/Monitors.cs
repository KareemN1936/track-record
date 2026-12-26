using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TrackRecord.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace TrackRecord.Placement;

/// <summary>A monitor in real pixels. <see cref="Work"/> leaves out the taskbar.</summary>
public readonly record struct MonitorArea(string Name, PixelBox Full, PixelBox Work);

public readonly record struct PixelBox(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public double OverlapWith(PixelBox other)
    {
        var width = Math.Min(Right, other.Right) - Math.Max(X, other.X);
        var height = Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y);
        return width > 0 && height > 0 ? (double)width * height / ((double)Width * Height) : 0;
    }
}

/// <summary>Converts between a saved place and real pixels, whatever monitors are connected today.</summary>
internal static unsafe class Monitors
{
    public static IReadOnlyList<MonitorArea> All()
    {
        var found = new List<MonitorArea>();
        var handle = GCHandle.Alloc(found);
        try
        {
            PInvoke.EnumDisplayMonitors(HDC.Null, null, &Collect, (LPARAM)GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return found;
    }

    public static MonitorArea Containing(PixelBox box)
    {
        var bounds = new RECT
        {
            left = box.X,
            top = box.Y,
            right = box.Right,
            bottom = box.Bottom,
        };
        return Describe(PInvoke.MonitorFromRect(&bounds, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));
    }

    public static MonitorArea Primary() => Describe(PInvoke.MonitorFromPoint(default, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static BOOL Collect(HMONITOR monitor, HDC context, RECT* bounds, LPARAM data)
    {
        ((List<MonitorArea>)GCHandle.FromIntPtr(data).Target!).Add(Describe(monitor));
        return true;
    }

    private static MonitorArea Describe(HMONITOR monitor)
    {
        var info = default(MONITORINFOEXW);
        info.monitorInfo.cbSize = (uint)sizeof(MONITORINFOEXW);
        PInvoke.GetMonitorInfo(monitor, (MONITORINFO*)&info);
        return new MonitorArea(info.szDevice.ToString(), ToBox(info.monitorInfo.rcMonitor), ToBox(info.monitorInfo.rcWork));
    }

    private static PixelBox ToBox(RECT bounds) => new(bounds.left, bounds.top, bounds.right - bounds.left, bounds.bottom - bounds.top);
}

/// <summary>Pure position arithmetic, kept apart from Windows so it can be tested.</summary>
public static class Placing
{
    private const float SnapDistance = 14;
    private const float SnapMargin = 16;

    /// <summary>Pixels for a saved place on the given work area, always fully on screen.</summary>
    public static PixelBox ToPixels(WindowPlace place, PixelBox work, float scale)
    {
        var width = Math.Min((int)Math.Round(place.Width * scale), work.Width);
        var height = Math.Min((int)Math.Round(place.Height * scale), work.Height);
        return new PixelBox(
            work.X + (int)Math.Round((work.Width - width) * place.X),
            work.Y + (int)Math.Round((work.Height - height) * place.Y),
            width,
            height
        );
    }

    public static WindowPlace FromPixels(PixelBox box, MonitorArea monitor, float scale)
    {
        var freeWidth = monitor.Work.Width - box.Width;
        var freeHeight = monitor.Work.Height - box.Height;
        return new WindowPlace(
            monitor.Name,
            freeWidth > 0 ? Math.Clamp((double)(box.X - monitor.Work.X) / freeWidth, 0, 1) : 0.5,
            freeHeight > 0 ? Math.Clamp((double)(box.Y - monitor.Work.Y) / freeHeight, 0, 1) : 0.5,
            box.Width / scale,
            box.Height / scale
        );
    }

    /// <summary>Lines the window up with the edges and centre of the screen when it is dragged close to them.</summary>
    public static PixelBox Snap(PixelBox box, PixelBox work, float scale)
    {
        var margin = (int)(SnapMargin * scale);
        var distance = SnapDistance * scale;
        return box with
        {
            X = SnapAxis(box.X, box.Width, work.X, work.Width, margin, distance),
            Y = SnapAxis(box.Y, box.Height, work.Y, work.Height, margin, distance),
        };
    }

    /// <summary>
    /// A spot for a panel that covers neither the overlay nor, if there is room, what the overlay may turn into while
    /// the panel is open. The closest such spot wins.
    /// </summary>
    /// <param name="overlay">The overlay as it is now.</param>
    /// <param name="later">Where the overlay would be in its other shapes.</param>
    /// <param name="work">The part of the screen that can be used.</param>
    /// <param name="width">Width of the panel.</param>
    /// <param name="height">Height of the panel.</param>
    /// <param name="gap">Space to leave around the panel.</param>
    public static PixelBox Beside(PixelBox overlay, IReadOnlyList<PixelBox> later, PixelBox work, int width, int height, int gap)
    {
        // The best spot touches something: the overlay, one of its other shapes, or an edge of the screen.
        List<int> across = [overlay.X + ((overlay.Width - width) / 2), work.X, work.Right];
        List<int> down = [overlay.Y + ((overlay.Height - height) / 2), work.Y, work.Bottom];
        foreach (var box in later.Prepend(overlay))
        {
            across.AddRange([box.X - gap - width, box.Right + gap]);
            down.AddRange([box.Y - gap - height, box.Bottom + gap]);
        }

        return across
            .SelectMany(x => down.Select(y => Inside(new PixelBox(x, y, width, height), work, gap)))
            .MinBy(spot => (spot.OverlapWith(overlay), later.Sum(spot.OverlapWith), Distance(spot, overlay)));
    }

    /// <summary>Pushes a box back onto the screen, with some space to the edges where there is any.</summary>
    public static PixelBox Inside(PixelBox box, PixelBox work, int gap)
    {
        return box with { X = Fit(box.X, box.Width, work.X, work.Width), Y = Fit(box.Y, box.Height, work.Y, work.Height) };

        int Fit(int start, int length, int areaStart, int areaLength)
        {
            var margin = Math.Clamp((areaLength - length) / 2, 0, gap);
            return Math.Clamp(start, areaStart + margin, Math.Max(areaStart + margin, areaStart + areaLength - length - margin));
        }
    }

    private static double Distance(PixelBox one, PixelBox other) =>
        Math.Sqrt(
            Math.Pow(one.X + (one.Width / 2.0) - other.X - (other.Width / 2.0), 2)
                + Math.Pow(one.Y + (one.Height / 2.0) - other.Y - (other.Height / 2.0), 2)
        );

    private static int SnapAxis(int start, int length, int areaStart, int areaLength, int margin, float distance)
    {
        ReadOnlySpan<int> targets = [areaStart + margin, areaStart + areaLength - length - margin, areaStart + ((areaLength - length) / 2)];
        foreach (var target in targets)
        {
            if (Math.Abs(start - target) < distance)
            {
                return target;
            }
        }

        return start;
    }
}
