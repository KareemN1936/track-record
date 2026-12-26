using Windows.Win32;
using Windows.Win32.Graphics.Imaging;
using Windows.Win32.System.Com;

namespace TrackRecord.Rendering;

/// <summary>A decoded album cover, kept in memory only while its song is playing.</summary>
public sealed unsafe class CoverImage
{
    /// <summary>Larger than the cover is ever shown at normal scaling; decoding more would only use memory.</summary>
    private const int LargestSide = 640;

    public CoverImage(int width, int height, byte[] pixels)
    {
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Blue, green, red, alpha; premultiplied.</summary>
    public byte[] Pixels { get; }

    public Shade PixelAt(int x, int y)
    {
        var index = ((y * Width) + x) * 4;
        return new Shade(Pixels[index + 2] / 255f, Pixels[index + 1] / 255f, Pixels[index] / 255f);
    }

    /// <returns>Null if the data is not an image Windows can read.</returns>
    public static CoverImage? Decode(byte[] data)
    {
        IWICImagingFactory* factory = null;
        IWICStream* stream = null;
        IWICBitmapDecoder* decoder = null;
        IWICBitmapFrameDecode* frame = null;
        IWICBitmapScaler* scaler = null;
        IWICFormatConverter* converter = null;
        try
        {
            PInvoke.CoCreateInstance(PInvoke.CLSID_WICImagingFactory, null, CLSCTX.CLSCTX_INPROC_SERVER, out factory).ThrowOnFailure();
            fixed (byte* bytes = data)
            {
                factory->CreateStream(&stream);
                stream->InitializeFromMemory(bytes, (uint)data.Length);
                decoder = factory->CreateDecoderFromStream((IStream*)stream, null, WICDecodeOptions.WICDecodeMetadataCacheOnDemand);
                decoder->GetFrame(0, &frame);
                uint width,
                    height;
                frame->GetSize(&width, &height);
                if (width == 0 || height == 0)
                {
                    return null;
                }

                var shrink = Math.Min(1.0, (double)LargestSide / Math.Max(width, height));
                var newWidth = Math.Max(1, (uint)Math.Round(width * shrink));
                var newHeight = Math.Max(1, (uint)Math.Round(height * shrink));
                factory->CreateBitmapScaler(&scaler);
                scaler->Initialize(
                    (IWICBitmapSource*)frame,
                    newWidth,
                    newHeight,
                    WICBitmapInterpolationMode.WICBitmapInterpolationModeFant
                );
                factory->CreateFormatConverter(&converter);
                var format = PInvoke.GUID_WICPixelFormat32bppPBGRA;
                converter->Initialize(
                    (IWICBitmapSource*)scaler,
                    &format,
                    WICBitmapDitherType.WICBitmapDitherTypeNone,
                    null,
                    0,
                    WICBitmapPaletteType.WICBitmapPaletteTypeCustom
                );

                var pixels = new byte[newWidth * newHeight * 4];
                fixed (byte* target = pixels)
                {
                    converter->CopyPixels(null, newWidth * 4, (uint)pixels.Length, target);
                }

                return new CoverImage((int)newWidth, (int)newHeight, pixels);
            }
        }
        catch (Exception exception)
            when (exception is System.Runtime.InteropServices.COMException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        finally
        {
            Release((IUnknown*)converter);
            Release((IUnknown*)scaler);
            Release((IUnknown*)frame);
            Release((IUnknown*)decoder);
            Release((IUnknown*)stream);
            Release((IUnknown*)factory);
        }

        static void Release(IUnknown* pointer)
        {
            if (pointer is not null)
            {
                pointer->Release();
            }
        }
    }
}
