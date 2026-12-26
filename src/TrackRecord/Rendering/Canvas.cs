using System.Numerics;
using TrackRecord.Learning;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Graphics.Dxgi.Common;
using Windows.Win32.System.Com;

namespace TrackRecord.Rendering;

/// <summary>Direct2D drawing in 96 DPI units, limited to the handful of things this app draws.</summary>
internal readonly unsafe struct Canvas
{
    private const int EdgeSteps = 8;
    private const float EdgeWidth = 1.3f;

    /// <summary>The logo is drawn on a square of this size.</summary>
    private readonly ID2D1DeviceContext* _context;

    public Canvas(ID2D1DeviceContext* context, Vector2 origin)
    {
        _context = context;
        var transform = Matrix3x2.CreateTranslation(origin);
        context->SetTransform((D2D_MATRIX_3X2_F*)&transform);
        var clear = default(D2D1_COLOR_F);
        context->Clear(&clear);

        // ClearType fringes need a known background; on a see-through surface they would show as colour noise.
        context->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE.D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
    }

    /// <param name="text">What to draw.</param>
    /// <param name="at">Top left corner.</param>
    /// <param name="shade">Colour.</param>
    /// <param name="edge">Adds a thin edge in this colour, for words without a panel behind them.</param>
    public void Text(TextBlock text, Vector2 at, Shade shade, Shade? edge = null)
    {
        if (edge is { } edgeShade)
        {
            var edgeBrush = Brush(edgeShade.WithAlpha(0.5));
            for (var i = 0; i < EdgeSteps; i++)
            {
                var (y, x) = MathF.SinCos(i * MathF.Tau / EdgeSteps);
                _context->DrawTextLayout(
                    new D2D_POINT_2F { x = at.X + text.Inset + (x * EdgeWidth), y = at.Y + (y * EdgeWidth) },
                    text.Layout,
                    (ID2D1Brush*)edgeBrush,
                    D2D1_DRAW_TEXT_OPTIONS.D2D1_DRAW_TEXT_OPTIONS_NONE
                );
            }

            edgeBrush->Release();
        }

        var brush = Brush(shade);
        _context->DrawTextLayout(
            new D2D_POINT_2F { x = at.X + text.Inset, y = at.Y },
            text.Layout,
            (ID2D1Brush*)brush,
            D2D1_DRAW_TEXT_OPTIONS.D2D1_DRAW_TEXT_OPTIONS_ENABLE_COLOR_FONT
        );
        brush->Release();
    }

    /// <summary>Draws the text without these words, leaving their place empty.</summary>
    public void TextWithout(TextBlock text, IEnumerable<WordSpan> words, Vector2 at, Shade shade, Shade? edge)
    {
        var nothing = Brush(default);
        foreach (var word in words)
        {
            Colour(text, (uint)word.Start, (uint)word.Length, nothing);
        }

        Text(text, at, shade, edge);
        Colour(text, 0, uint.MaxValue, null);
        nothing->Release();
    }

    /// <summary>Draws one word exactly where it stands in the whole text.</summary>
    public void Word(TextBlock text, WordSpan word, Vector2 at, Shade shade, Shade? edge)
    {
        var nothing = Brush(default);
        Colour(text, 0, uint.MaxValue, nothing);
        Colour(text, (uint)word.Start, (uint)word.Length, null);
        Text(text, at, shade, edge);
        Colour(text, 0, uint.MaxValue, null);
        nothing->Release();
    }

    public void Box(Box box, float radius, Shade shade)
    {
        var brush = Brush(shade);
        var shape = Rounded(box, radius);
        _context->FillRoundedRectangle(&shape, (ID2D1Brush*)brush);
        brush->Release();
    }

    public void Outline(Box box, float radius, float width, Shade shade)
    {
        var brush = Brush(shade);
        var shape = Rounded(box.Shrink(width / 2), Math.Max(0, radius - (width / 2)));
        _context->DrawRoundedRectangle(&shape, (ID2D1Brush*)brush, width, null);
        brush->Release();
    }

    public void Line(Vector2 from, Vector2 to, float width, Shade shade)
    {
        var brush = Brush(shade);
        _context->DrawLine(
            new D2D_POINT_2F { x = from.X, y = from.Y },
            new D2D_POINT_2F { x = to.X, y = to.Y },
            (ID2D1Brush*)brush,
            width,
            null
        );
        brush->Release();
    }

    /// <summary>
    /// Fills an outline written the way SVG files write it, with M, L, H, V, A and Z in capitals. Where two parts of
    /// one outline overlap there is a hole.
    /// </summary>
    public void Fill(string outline, Shade shade)
    {
        ID2D1Factory* factory;
        _context->GetFactory(&factory);
        ID2D1PathGeometry* path;
        factory->CreatePathGeometry(&path);
        ID2D1GeometrySink* sink;
        path->Open(&sink);
        sink->SetFillMode(D2D1_FILL_MODE.D2D1_FILL_MODE_ALTERNATE);
        Outlines.Trace(outline, sink);
        sink->Close();
        var brush = Brush(shade);
        _context->FillGeometry((ID2D1Geometry*)path, (ID2D1Brush*)brush, null);
        brush->Release();
        sink->Release();
        path->Release();
        factory->Release();
    }

    /// <summary>Draws something larger or smaller than it is, with its top left corner here.</summary>
    public void Scaled(Vector2 at, float scale, Action<Canvas> draw)
    {
        D2D_MATRIX_3X2_F before;
        _context->GetTransform(&before);
        var transform = Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(at) * *(Matrix3x2*)&before;
        _context->SetTransform((D2D_MATRIX_3X2_F*)&transform);
        draw(this);
        _context->SetTransform(&before);
    }

    /// <summary>A page or a book: round at the spine, straight on the side of the tabs.</summary>
    public void Page(Box box, float radius, Shade shade)
    {
        var clip = new D2D_RECT_F
        {
            left = box.X,
            top = box.Y,
            right = box.Right,
            bottom = box.Bottom,
        };
        _context->PushAxisAlignedClip(&clip, D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_PER_PRIMITIVE);
        Box(box with { Width = box.Width + radius }, radius, shade);
        _context->PopAxisAlignedClip();
    }

    /// <summary>A tab beside a page: straight where it touches the page, round on the outside.</summary>
    public void Tab(Box box, float radius, Shade shade)
    {
        var clip = new D2D_RECT_F
        {
            left = box.X,
            top = box.Y,
            right = box.Right,
            bottom = box.Bottom,
        };
        _context->PushAxisAlignedClip(&clip, D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_PER_PRIMITIVE);
        Box(box with { X = box.X - radius, Width = box.Width + radius }, radius, shade);
        _context->PopAxisAlignedClip();
    }

    /// <summary>Everything drawn by <paramref name="draw"/> stays inside this box.</summary>
    public void Clipped(Box box, Action<Canvas> draw)
    {
        var clip = new D2D_RECT_F
        {
            left = box.X,
            top = box.Y,
            right = box.Right,
            bottom = box.Bottom,
        };
        _context->PushAxisAlignedClip(&clip, D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_PER_PRIMITIVE);
        draw(this);
        _context->PopAxisAlignedClip();
    }

    /// <summary>Lays a texture over a box. Its specks are as small as the pixels of the screen at any scale.</summary>
    /// <param name="box">Where.</param>
    /// <param name="radius">Round corners.</param>
    /// <param name="tile">From <see cref="Texture"/>.</param>
    /// <param name="strength">From 0 to 1.</param>
    public void Texture(Box box, float radius, byte[] tile, float strength)
    {
        float dpi;
        float same;
        _context->GetDpi(&dpi, &same);
        fixed (byte* pixels = tile)
        {
            var properties = BitmapProperties;
            const uint side = Rendering.Texture.Size;
            ID2D1Bitmap* bitmap;
            _context->CreateBitmap(new D2D_SIZE_U { width = side, height = side }, pixels, side * 4, &properties, &bitmap);
            var brushProperties = new D2D1_BITMAP_BRUSH_PROPERTIES1
            {
                extendModeX = D2D1_EXTEND_MODE.D2D1_EXTEND_MODE_WRAP,
                extendModeY = D2D1_EXTEND_MODE.D2D1_EXTEND_MODE_WRAP,
                interpolationMode = D2D1_INTERPOLATION_MODE.D2D1_INTERPOLATION_MODE_NEAREST_NEIGHBOR,
            };
            var transform = Matrix3x2.CreateScale(96 / dpi) * Matrix3x2.CreateTranslation(box.X, box.Y);
            var placement = new D2D1_BRUSH_PROPERTIES { opacity = strength, transform = *(D2D_MATRIX_3X2_F*)&transform };
            ID2D1BitmapBrush1* brush;
            _context->CreateBitmapBrush(bitmap, &brushProperties, &placement, &brush);
            var shape = Rounded(box, radius);
            _context->FillRoundedRectangle(&shape, (ID2D1Brush*)brush);
            brush->Release();
            bitmap->Release();
        }
    }

    /// <summary>Fills a box with a colour that turns into another one, from left to right or from top to bottom.</summary>
    public void Fade(Box box, Shade from, Shade to, bool isDown = false)
    {
        var stops = stackalloc D2D1_GRADIENT_STOP[2];
        stops[0] = new D2D1_GRADIENT_STOP { position = 0, color = ColorOf(from) };
        stops[1] = new D2D1_GRADIENT_STOP { position = 1, color = ColorOf(to) };
        ID2D1GradientStopCollection* collection;
        _context->CreateGradientStopCollection(stops, 2, D2D1_GAMMA.D2D1_GAMMA_2_2, D2D1_EXTEND_MODE.D2D1_EXTEND_MODE_CLAMP, &collection);
        var ends = new D2D1_LINEAR_GRADIENT_BRUSH_PROPERTIES
        {
            startPoint = new D2D_POINT_2F { x = box.X, y = box.Y },
            endPoint = isDown ? new D2D_POINT_2F { x = box.X, y = box.Bottom } : new D2D_POINT_2F { x = box.Right, y = box.Y },
        };
        ID2D1LinearGradientBrush* brush;
        _context->CreateLinearGradientBrush(&ends, null, collection, &brush);
        var area = new D2D_RECT_F
        {
            left = box.X,
            top = box.Y,
            right = box.Right,
            bottom = box.Bottom,
        };
        _context->FillRectangle(&area, (ID2D1Brush*)brush);
        brush->Release();
        collection->Release();
    }

    /// <summary>The soft shadow of a box. Many thin layers, because it is drawn once and then only shown.</summary>
    public void Shadow(Box box, float radius, float softness, float strength)
    {
        const int layers = 14;
        for (var i = 0; i < layers; i++)
        {
            var part = (i + 0.5f) / layers;
            var layer = box.Shrink((part - 0.72f) * softness);
            if (layer.Width > 0 && layer.Height > 0)
            {
                Box(layer, MathF.Max(0, radius + ((0.72f - part) * softness)), new Shade(0, 0, 0, strength * 2 * part / layers));
            }
        }
    }

    /// <summary>Everything drawn by <paramref name="draw"/> stays inside this shape: round on the left, straight on the right.</summary>
    public void InsidePage(Box box, float radius, Action<Canvas> draw) =>
        Inside(box, box with { Width = box.Width + radius }, radius, draw);

    /// <summary>The same for a tab: straight on the left, round on the right.</summary>
    public void InsideTab(Box box, float radius, Action<Canvas> draw) =>
        Inside(box, box with { X = box.X - radius, Width = box.Width + radius }, radius, draw);

    private void Inside(Box box, Box shape, float radius, Action<Canvas> draw)
    {
        ID2D1Factory* factory;
        _context->GetFactory(&factory);
        var outline = Rounded(shape, radius);
        ID2D1RoundedRectangleGeometry* geometry;
        factory->CreateRoundedRectangleGeometry(&outline, &geometry);
        var identity = Matrix3x2.Identity;
        var parameters = new D2D1_LAYER_PARAMETERS1
        {
            contentBounds = new D2D_RECT_F
            {
                left = box.X,
                top = box.Y,
                right = box.Right,
                bottom = box.Bottom,
            },
            geometricMask = (ID2D1Geometry*)geometry,
            maskAntialiasMode = D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_PER_PRIMITIVE,
            maskTransform = *(D2D_MATRIX_3X2_F*)&identity,
            opacity = 1,
            layerOptions = D2D1_LAYER_OPTIONS1.D2D1_LAYER_OPTIONS1_NONE,
        };
        _context->PushLayer(&parameters, null);
        draw(this);
        _context->PopLayer();
        geometry->Release();
        factory->Release();
    }

    /// <summary>Draws the whole cover, evenly scaled, with softened corners.</summary>
    public void Cover(CoverImage cover, Box box, float radius)
    {
        fixed (byte* pixels = cover.Pixels)
        {
            var properties = BitmapProperties;
            ID2D1Bitmap* bitmap;
            _context->CreateBitmap(
                new D2D_SIZE_U { width = (uint)cover.Width, height = (uint)cover.Height },
                pixels,
                (uint)cover.Width * 4,
                &properties,
                &bitmap
            );

            var fit = Math.Min(box.Width / cover.Width, box.Height / cover.Height);
            var width = cover.Width * fit;
            var height = cover.Height * fit;
            var left = box.X + ((box.Width - width) / 2);
            var top = box.Y + ((box.Height - height) / 2);

            ID2D1BitmapBrush1* brush;
            var brushProperties = new D2D1_BITMAP_BRUSH_PROPERTIES1
            {
                extendModeX = D2D1_EXTEND_MODE.D2D1_EXTEND_MODE_CLAMP,
                extendModeY = D2D1_EXTEND_MODE.D2D1_EXTEND_MODE_CLAMP,
                interpolationMode = D2D1_INTERPOLATION_MODE.D2D1_INTERPOLATION_MODE_HIGH_QUALITY_CUBIC,
            };
            var transform = Matrix3x2.CreateScale(fit) * Matrix3x2.CreateTranslation(left, top);
            var placement = new D2D1_BRUSH_PROPERTIES { opacity = 1, transform = *(D2D_MATRIX_3X2_F*)&transform };
            _context->CreateBitmapBrush(bitmap, &brushProperties, &placement, &brush);
            var shape = Rounded(new Box(left, top, width, height), radius);
            _context->FillRoundedRectangle(&shape, (ID2D1Brush*)brush);
            brush->Release();
            bitmap->Release();
        }
    }

    private static D2D1_BITMAP_PROPERTIES BitmapProperties =>
        new()
        {
            dpiX = 96,
            dpiY = 96,
            pixelFormat = new D2D1_PIXEL_FORMAT
            {
                alphaMode = D2D1_ALPHA_MODE.D2D1_ALPHA_MODE_PREMULTIPLIED,
                format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
            },
        };

    private static void Colour(TextBlock text, uint start, uint length, ID2D1SolidColorBrush* brush) =>
        text.Layout->SetDrawingEffect((IUnknown*)brush, new DWRITE_TEXT_RANGE { startPosition = start, length = length });

    private static D2D1_ROUNDED_RECT Rounded(Box box, float radius) =>
        new()
        {
            rect = new D2D_RECT_F
            {
                left = box.X,
                top = box.Y,
                right = box.Right,
                bottom = box.Bottom,
            },
            radiusX = radius,
            radiusY = radius,
        };

    private ID2D1SolidColorBrush* Brush(Shade shade)
    {
        ID2D1SolidColorBrush* brush;
        var color = ColorOf(shade);
        _context->CreateSolidColorBrush(&color, null, &brush);
        return brush;
    }

    private static D2D1_COLOR_F ColorOf(Shade shade) =>
        new()
        {
            r = shade.R,
            g = shade.G,
            b = shade.B,
            a = shade.A,
        };
}
