using System.Numerics;

namespace TrackRecord.Rendering;

/// <summary>A rectangle in 96 DPI units.</summary>
public readonly record struct Box(float X, float Y, float Width, float Height)
{
    public static Box Empty { get; } = default;

    public float Right => X + Width;

    public float Bottom => Y + Height;

    public Vector2 Position => new(X, Y);

    public Vector2 Size => new(Width, Height);

    public Vector2 Center => new(X + (Width / 2), Y + (Height / 2));

    public bool Contains(Vector2 point) => point.X >= X && point.X < Right && point.Y >= Y && point.Y < Bottom;

    public bool Overlaps(Box other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    public Box Shrink(float by) => new(X + by, Y + by, Math.Max(0, Width - (2 * by)), Math.Max(0, Height - (2 * by)));
}
