using System.Numerics;
using Windows.UI.Composition;

namespace TrackRecord.Rendering;

/// <summary>A still picture on screen: a visual and the surface it shows.</summary>
internal sealed class Picture : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly CompositionSurfaceBrush _brush;
    private CompositionDrawingSurface? _surface;

    public Picture(GraphicsDevice device)
    {
        _device = device;
        _brush = device.Compositor.CreateSurfaceBrush();
        _brush.Stretch = CompositionStretch.Fill;
        Visual = device.Compositor.CreateSpriteVisual();
        Visual.Brush = _brush;
    }

    public SpriteVisual Visual { get; }

    public CompositionBrush Brush => _brush;

    public void Paint(Vector2 size, float scale, Action<Canvas> paint)
    {
        var old = _surface;
        _surface = _device.Paint(size, scale, paint);
        _brush.Surface = _surface;

        // The surface is a whole number of pixels; matching it exactly avoids any resampling blur.
        Visual.Size = new Vector2(MathF.Ceiling(size.X * scale), MathF.Ceiling(size.Y * scale)) / scale;
        old?.Dispose();
    }

    /// <summary>Places the picture on whole pixels.</summary>
    public void Place(Vector2 at, float scale) =>
        Visual.Offset = new Vector3(MathF.Round(at.X * scale) / scale, MathF.Round(at.Y * scale) / scale, 0);

    public void Dispose()
    {
        Visual.Dispose();
        _brush.Dispose();
        _surface?.Dispose();
    }
}
