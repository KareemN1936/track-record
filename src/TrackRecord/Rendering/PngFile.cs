using Windows.Win32;
using Windows.Win32.Graphics.Imaging;
using Windows.Win32.System.Com;

namespace TrackRecord.Rendering;

/// <summary>Writes pixels as a PNG image.</summary>
internal static unsafe class PngFile
{
    public static byte[] Encode(byte[] pixels, int width, int height)
    {
        IWICImagingFactory* factory = null;
        IStream* stream = null;
        IWICBitmapEncoder* encoder = null;
        IWICBitmapFrameEncode* frame = null;
        try
        {
            PInvoke.CoCreateInstance(PInvoke.CLSID_WICImagingFactory, null, CLSCTX.CLSCTX_INPROC_SERVER, out factory).ThrowOnFailure();
            PInvoke.CreateStreamOnHGlobal(default, true, &stream).ThrowOnFailure();
            var container = PInvoke.GUID_ContainerFormatPng;
            encoder = factory->CreateEncoder(&container, null);
            encoder->Initialize(stream, WICBitmapEncoderCacheOption.WICBitmapEncoderNoCache);
            encoder->CreateNewFrame(&frame, null);
            frame->Initialize(null);
            frame->SetSize((uint)width, (uint)height);
            var format = PInvoke.GUID_WICPixelFormat32bppPBGRA;
            frame->SetPixelFormat(&format);

            // PNG has no premultiplied format. The pictures of this app are opaque, so both mean the same.
            fixed (byte* first = pixels)
            {
                frame->WritePixels((uint)height, (uint)width * 4, (uint)pixels.Length, first);
            }

            frame->Commit();
            encoder->Commit();

            Windows.Win32.Foundation.HGLOBAL memory;
            PInvoke.GetHGlobalFromStream(stream, &memory).ThrowOnFailure();
            STATSTG about;
            stream->Stat(&about, (uint)STATFLAG.STATFLAG_NONAME);
            var file = new ReadOnlySpan<byte>(PInvoke.GlobalLock(memory), (int)about.cbSize).ToArray();
            PInvoke.GlobalUnlock(memory);
            return file;
        }
        finally
        {
            Release((IUnknown*)frame);
            Release((IUnknown*)encoder);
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
