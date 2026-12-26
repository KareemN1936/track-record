using System.Numerics;
using System.Runtime.InteropServices;
using Windows.Graphics.DirectX;
using Windows.UI.Composition;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.Direct3D;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.Dxgi;
using Windows.Win32.Graphics.Dxgi.Common;

namespace TrackRecord.Rendering;

/// <summary>
/// Owns the graphics device and paints still pictures for the compositor. Everything that moves is moved by
/// Windows itself, so this only runs when content changes.
/// </summary>
internal sealed unsafe class GraphicsDevice : IDisposable
{
    private const uint Direct3DVersion = 7;

    private readonly ID2D1Factory1* _factory;
    private ID2D1Device* _device;
    private readonly CompositionGraphicsDevice _composition;

    public GraphicsDevice(Compositor compositor)
    {
        Compositor = compositor;
        var iid = ID2D1Factory1.IID_Guid;
        void* factory;
        PInvoke.D2D1CreateFactory(D2D1_FACTORY_TYPE.D2D1_FACTORY_TYPE_SINGLE_THREADED, &iid, null, &factory).ThrowOnFailure();
        _factory = (ID2D1Factory1*)factory;
        _device = CreateDevice();
        _composition = CompositionInterop.CreateGraphicsDevice(compositor, _device);
    }

    /// <summary>Raised after a driver update, sleep or docking replaced the device: every picture must be painted again.</summary>
    public event Action? Restored;

    public Compositor Compositor { get; }

    /// <summary>Paints a picture of <paramref name="size"/> 96 DPI units, sharp at <paramref name="scale"/>.</summary>
    public CompositionDrawingSurface Paint(Vector2 size, float scale, Action<Canvas> paint)
    {
        var pixels = new Windows.Foundation.Size(Math.Max(1, MathF.Ceiling(size.X * scale)), Math.Max(1, MathF.Ceiling(size.Y * scale)));
        var surface = _composition.CreateDrawingSurface(pixels, DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);
        if (TryPaint(surface, scale, paint))
        {
            return surface;
        }

        surface.Dispose();
        Replace();
        surface = _composition.CreateDrawingSurface(pixels, DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);
        TryPaint(surface, scale, paint);

        // Raised later: the caller is still in the middle of building the picture that hit the loss.
        Windows.System.DispatcherQueue.GetForCurrentThread().TryEnqueue(() => Restored?.Invoke());
        return surface;
    }

    /// <summary>Lets go of the textures Direct2D keeps in case something similar is painted soon.</summary>
    public void Tidy() => _device->ClearResources(0);

    /// <summary>Paints a picture for a file instead of the screen.</summary>
    /// <returns>Its pixels: blue, green, red, alpha.</returns>
    public byte[] Render(int width, int height, float scale, Action<Canvas> paint)
    {
        try
        {
            return RenderOnce(width, height, scale, paint);
        }
        catch (COMException exception) when (IsLost(exception.HResult))
        {
            // The graphics driver was updated or restarted. Like on the screen, a new device gets a second try.
            Replace();
            Windows.System.DispatcherQueue.GetForCurrentThread().TryEnqueue(() => Restored?.Invoke());
            return RenderOnce(width, height, scale, paint);
        }
    }

    private byte[] RenderOnce(int width, int height, float scale, Action<Canvas> paint)
    {
        ID2D1DeviceContext* context;
        _device->CreateDeviceContext(D2D1_DEVICE_CONTEXT_OPTIONS.D2D1_DEVICE_CONTEXT_OPTIONS_NONE, &context);
        var size = new D2D_SIZE_U { width = (uint)width, height = (uint)height };
        var drawn = Create(context, D2D1_BITMAP_OPTIONS.D2D1_BITMAP_OPTIONS_TARGET);
        var read = Create(context, D2D1_BITMAP_OPTIONS.D2D1_BITMAP_OPTIONS_CPU_READ | D2D1_BITMAP_OPTIONS.D2D1_BITMAP_OPTIONS_CANNOT_DRAW);
        try
        {
            context->SetTarget((ID2D1Image*)drawn);
            context->SetDpi(96 * scale, 96 * scale);
            context->BeginDraw();
            paint(new Canvas(context, default));
            context->EndDraw(null, null);
            context->SetTarget(null);
            read->CopyFromBitmap(null, (ID2D1Bitmap*)drawn, null);
            D2D1_MAPPED_RECT mapped;
            read->Map(D2D1_MAP_OPTIONS.D2D1_MAP_OPTIONS_READ, &mapped);
            var pixels = new byte[width * height * 4];
            for (var y = 0; y < height; y++)
            {
                new ReadOnlySpan<byte>(mapped.bits + (y * mapped.pitch), width * 4).CopyTo(pixels.AsSpan(y * width * 4));
            }

            read->Unmap();
            return pixels;
        }
        finally
        {
            read->Release();
            drawn->Release();
            context->Release();
        }

        ID2D1Bitmap1* Create(ID2D1DeviceContext* target, D2D1_BITMAP_OPTIONS options)
        {
            var properties = new D2D1_BITMAP_PROPERTIES1
            {
                pixelFormat = new D2D1_PIXEL_FORMAT
                {
                    format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
                    alphaMode = D2D1_ALPHA_MODE.D2D1_ALPHA_MODE_PREMULTIPLIED,
                },
                dpiX = 96,
                dpiY = 96,
                bitmapOptions = options,
            };
            ID2D1Bitmap1* bitmap;
            target->CreateBitmap(size, null, 0, &properties, &bitmap);
            return bitmap;
        }
    }

    public void Dispose()
    {
        _composition.Dispose();
        _device->Release();
        _factory->Release();
    }

    private static bool TryPaint(CompositionDrawingSurface surface, float scale, Action<Canvas> paint)
    {
        var code = CompositionInterop.BeginDraw(surface, out var context, out var offset);
        if (code < 0)
        {
            return IsLost(code) ? false : throw Marshal.GetExceptionForHR(code)!;
        }

        var wasLost = false;
        try
        {
            context->SetDpi(96 * scale, 96 * scale);
            paint(new Canvas(context, new Vector2(offset.X / scale, offset.Y / scale)));
        }
        catch (COMException exception) when (IsLost(exception.HResult))
        {
            wasLost = true;
        }
        finally
        {
            context->Release();
            code = CompositionInterop.EndDraw(surface);
        }

        return !wasLost && (code >= 0 || (IsLost(code) ? false : throw Marshal.GetExceptionForHR(code)!));
    }

    private void Replace()
    {
        var replacement = CreateDevice();
        CompositionInterop.ReplaceDevice(_composition, replacement);
        _device->Release();
        _device = replacement;
    }

    private static bool IsLost(int code) =>
        code == HRESULT.DXGI_ERROR_DEVICE_REMOVED
        || code == HRESULT.DXGI_ERROR_DEVICE_RESET
        || code == HRESULT.DXGI_ERROR_DEVICE_HUNG
        || code == HRESULT.D2DERR_RECREATE_TARGET;

    private ID2D1Device* CreateDevice()
    {
        ID3D11Device* direct3D = null;
        var result = Create(D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE, &direct3D);
        if (result.Failed)
        {
            Create(D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_WARP, &direct3D).ThrowOnFailure();
        }

        try
        {
            var iid = IDXGIDevice.IID_Guid;
            void* dxgi;
            direct3D->QueryInterface(&iid, &dxgi).ThrowOnFailure();
            try
            {
                ID2D1Device* device;
                _factory->CreateDevice((IDXGIDevice*)dxgi, &device);
                return device;
            }
            finally
            {
                ((IDXGIDevice*)dxgi)->Release();
            }
        }
        finally
        {
            direct3D->Release();
        }

        static HRESULT Create(D3D_DRIVER_TYPE type, ID3D11Device** device) =>
            PInvoke.D3D11CreateDevice(
                null,
                type,
                HMODULE.Null,
                D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_BGRA_SUPPORT | D3D11_CREATE_DEVICE_FLAG.D3D11_CREATE_DEVICE_SINGLETHREADED,
                null,
                0,
                Direct3DVersion,
                device,
                null,
                null
            );
    }
}
