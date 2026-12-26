using System.Numerics;
using TrackRecord.Rendering;
using Windows.UI.Composition;

namespace TrackRecord.Interface;

/// <summary>The coloured tabs, drawn below a page so that they seem to stick out from under it.</summary>
internal sealed class TabStrip : IDisposable
{
    /// <summary>Hidden under the page, so no seam ever shows.</summary>
    private const float Tuck = 4;
    private const float Corner = 3;

    /// <summary>How far the shadow of the page falls on the tabs.</summary>
    private const float Shadow = 9;

    private readonly Compositor _compositor;
    private readonly Motion _motion;
    private readonly ShapeVisual _visual;
    private readonly List<(CompositionRoundedRectangleGeometry Shape, CompositionLinearGradientBrush Brush)> _tabs = [];

    public TabStrip(Compositor compositor, Motion motion)
    {
        _compositor = compositor;
        _motion = motion;
        _visual = compositor.CreateShapeVisual();
        _visual.RelativeSizeAdjustment = Vector2.One;
    }

    public Visual Visual => _visual;

    /// <summary>Shows exactly these tabs. A new one grows from under the page.</summary>
    /// <param name="boxes">The part of each tab that is seen.</param>
    /// <param name="shades">Their colours.</param>
    /// <param name="isBelow">Whether the tabs hang from the bottom of the page instead of its right side.</param>
    /// <param name="animate">Whether to move there or simply be there.</param>
    public void Arrange(IReadOnlyList<Box> boxes, IReadOnlyList<Shade> shades, bool isBelow, bool animate)
    {
        while (_tabs.Count > boxes.Count)
        {
            Remove(_tabs.Count - 1);
        }

        for (var i = 0; i < boxes.Count; i++)
        {
            var box = isBelow
                ? boxes[i] with
                {
                    Y = boxes[i].Y - Tuck,
                    Height = boxes[i].Height + Tuck,
                }
                : boxes[i] with
                {
                    X = boxes[i].X - Tuck,
                    Width = boxes[i].Width + Tuck,
                };
            if (i == _tabs.Count)
            {
                Add();
                _tabs[i].Shape.Offset = box.Position;
                _tabs[i].Shape.Size = isBelow ? new Vector2(box.Width, 0) : new Vector2(0, box.Height);
                _motion.Tint(_tabs[i].Brush.ColorStops[0], InShadow(shades[i]), animate: false);
                _motion.Tint(_tabs[i].Brush.ColorStops[1], shades[i], animate: false);
            }

            var (shape, brush) = _tabs[i];
            _motion.Stretch(shape, box.Position, box.Size, animate);
            _motion.Tint(brush.ColorStops[0], InShadow(shades[i]), animate);
            _motion.Tint(brush.ColorStops[1], shades[i], animate);

            // The same distance from the page on every tab, however far it reaches.
            brush.StartPoint = isBelow ? new Vector2(0, box.Y + Tuck) : new Vector2(box.X + Tuck, 0);
            brush.EndPoint = isBelow ? new Vector2(0, box.Y + Tuck + Shadow) : new Vector2(box.X + Tuck + Shadow, 0);
        }
    }

    public void Dispose()
    {
        while (_tabs.Count > 0)
        {
            Remove(_tabs.Count - 1);
        }

        _visual.Dispose();
    }

    private static Shade InShadow(Shade shade)
    {
        var (lightness, chroma, hue) = shade.ToOklch();
        return Shade.FromOklch(lightness * 0.72, chroma * 0.86, hue).WithAlpha(shade.A);
    }

    private void Add()
    {
        var shape = _compositor.CreateRoundedRectangleGeometry();
        shape.CornerRadius = new Vector2(Corner);
        var brush = _compositor.CreateLinearGradientBrush();
        brush.MappingMode = CompositionMappingMode.Absolute;
        brush.ColorStops.Add(_compositor.CreateColorGradientStop(0, default));
        brush.ColorStops.Add(_compositor.CreateColorGradientStop(1, default));
        var sprite = _compositor.CreateSpriteShape(shape);
        sprite.FillBrush = brush;
        _visual.Shapes.Add(sprite);
        _tabs.Add((shape, brush));
    }

    private void Remove(int index)
    {
        var sprite = _visual.Shapes[index];
        _visual.Shapes.RemoveAt(index);
        sprite.Dispose();
        _tabs[index].Shape.Dispose();
        _tabs[index].Brush.Dispose();
        _tabs.RemoveAt(index);
    }
}
