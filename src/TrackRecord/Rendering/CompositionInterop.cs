using System.Runtime.InteropServices;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using WinRT;

namespace TrackRecord.Rendering;

/// <summary>The few native calls that connect Windows.UI.Composition to a plain window and to Direct2D.</summary>
internal static unsafe partial class CompositionInterop
{
    private static readonly Guid CompositorDesktop = new("29E691FA-4567-4DCA-B319-D0F207EB6807");
    private static readonly Guid CompositorNative = new("25297D5C-3AD4-4C9C-B5CF-E36A38512330");
    private static readonly Guid DrawingSurface = new("FD04E6E3-FE0C-4C3C-AB19-A07601A576EE");
    private static readonly Guid DeviceNative = new("A116FF71-F8BF-4C8A-9C98-70779A32A9C8");

    [StructLayout(LayoutKind.Sequential)]
    private struct DispatcherQueueOptions
    {
        public int Size;
        public int ThreadType;
        public int ApartmentType;
    }

    [LibraryImport("CoreMessaging.dll")]
    private static partial int CreateDispatcherQueueController(DispatcherQueueOptions options, out nint controller);

    /// <summary>The compositor needs a dispatcher queue on its thread. The result must stay alive as long as the thread.</summary>
    public static Windows.System.DispatcherQueueController CreateDispatcherQueue()
    {
        const int currentThread = 2;
        const int singleThreadedApartment = 2;
        var options = new DispatcherQueueOptions
        {
            Size = sizeof(DispatcherQueueOptions),
            ThreadType = currentThread,
            ApartmentType = singleThreadedApartment,
        };
        Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options, out var controller));
        try
        {
            return Windows.System.DispatcherQueueController.FromAbi(controller);
        }
        finally
        {
            Marshal.Release(controller);
        }
    }

    public static DesktopWindowTarget CreateTarget(Compositor compositor, HWND window)
    {
        using var native = new NativeInterface(compositor, CompositorDesktop);
        nint result;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, HWND, int, nint*, int>)native.Slot(3))(native.Pointer, window, 1, &result));
        try
        {
            return DesktopWindowTarget.FromAbi(result);
        }
        finally
        {
            Marshal.Release(result);
        }
    }

    public static CompositionGraphicsDevice CreateGraphicsDevice(Compositor compositor, ID2D1Device* device)
    {
        using var native = new NativeInterface(compositor, CompositorNative);
        nint result;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, ID2D1Device*, nint*, int>)native.Slot(5))(native.Pointer, device, &result));
        try
        {
            return CompositionGraphicsDevice.FromAbi(result);
        }
        finally
        {
            Marshal.Release(result);
        }
    }

    public static void ReplaceDevice(CompositionGraphicsDevice graphics, ID2D1Device* device)
    {
        using var native = new NativeInterface(graphics, DeviceNative);
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, ID2D1Device*, int>)native.Slot(4))(native.Pointer, device));
    }

    /// <returns>A failure code, because a lost graphics device shows up here and is recoverable.</returns>
    public static int BeginDraw(CompositionDrawingSurface surface, out ID2D1DeviceContext* context, out System.Drawing.Point offset)
    {
        using var native = new NativeInterface(surface, DrawingSurface);
        var iid = ID2D1DeviceContext.IID_Guid;
        void* result = null;
        System.Drawing.Point origin;
        var code = ((delegate* unmanaged<nint, RECT*, Guid*, void**, System.Drawing.Point*, int>)native.Slot(3))(
            native.Pointer,
            null,
            &iid,
            &result,
            &origin
        );
        context = (ID2D1DeviceContext*)result;
        offset = origin;
        return code;
    }

    public static int EndDraw(CompositionDrawingSurface surface)
    {
        using var native = new NativeInterface(surface, DrawingSurface);
        return ((delegate* unmanaged<nint, int>)native.Slot(4))(native.Pointer);
    }

    private readonly ref struct NativeInterface
    {
        public NativeInterface(object source, Guid iid)
        {
            var unknown = ((IWinRTObject)source).NativeObject.ThisPtr;
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in iid, out var pointer));
            Pointer = pointer;
            GC.KeepAlive(source);
        }

        public nint Pointer { get; }

        public void* Slot(int index) => (*(void***)Pointer)[index];

        public void Dispose() => Marshal.Release(Pointer);
    }
}
