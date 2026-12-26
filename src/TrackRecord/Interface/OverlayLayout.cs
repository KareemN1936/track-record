using System.Numerics;
using TrackRecord.Rendering;

namespace TrackRecord.Interface;

public enum Shape
{
    /// <summary>One slim row for working alongside.</summary>
    Line,
    Card,
    Column,
    Stage,
}

/// <summary>
/// Where everything goes for a given window size. There are no display modes to pick: the size the user drags the
/// window to decides which arrangement fits best.
/// </summary>
public sealed record OverlayLayout
{
    public const float SmallestWidth = 260;
    public const float SmallestHeight = 56;
    public const float LargestWidth = 1200;
    public const float LargestHeight = 900;
    public const float Corner = 18;

    public required Shape Shape { get; init; }

    /// <summary>The part of the window that is the page. Everything but the tabs is on it.</summary>
    public required Vector2 Page { get; init; }

    /// <summary>The edge along which the songs of a session leave their tabs. Empty when there is no session.</summary>
    public Box Tabs { get; init; }

    /// <summary>The number of minutes. Empty when there is no session and no break.</summary>
    public Box Clock { get; init; }

    /// <summary>What the number means, below it or beside it. Empty where there is only room for the number.</summary>
    public Box Labels { get; init; }

    /// <summary>The buttons that belong to the time. They may take the place of what is written there.</summary>
    public Box Actions { get; init; }

    /// <summary>The time of a break in one small row, where there is no room for a large number.</summary>
    public Box Caption { get; init; }

    /// <summary>A session or the question after a break: no lyrics, and one cover that stays where it is.</summary>
    public bool IsForStudying { get; init; }

    /// <summary>The song has a row of its own at the bottom, and the buttons for the music take the place of its name.</summary>
    public bool HasSongRow { get; init; }

    /// <summary>The small cover that stays beside the lyrics.</summary>
    public required Box Cover { get; init; }

    /// <summary>Title and artist beside the lyrics. Empty where there is no room for them.</summary>
    public required Box Heading { get; init; }

    public required Box Lyrics { get; init; }

    public required float LyricSize { get; init; }

    /// <summary>Where the current line sits in the lyric area: 0 is the top, 1 the bottom.</summary>
    public required float Anchor { get; init; }

    /// <summary>The large cover shown when a song starts and while nobody is singing.</summary>
    public required Box BigCover { get; init; }

    public required Box BigHeading { get; init; }

    public required float BigTitleSize { get; init; }

    /// <summary>Playback controls, shown while the pointer is over the overlay.</summary>
    public required Box Controls { get; init; }

    public static (float Width, float Height) PresetSize(Shape shape) =>
        shape switch
        {
            Shape.Line => (560, 68),
            Shape.Card => (440, 148),
            Shape.Column => (340, 460),
            _ => (720, 320),
        };

    public static Shape ShapeFor(float width, float height)
    {
        if (height < 104)
        {
            return Shape.Line;
        }

        if (width / height < 1.35f)
        {
            return Shape.Column;
        }

        // A stage has two columns, and each needs room for words.
        return height < 236 ? Shape.Card
            : width < 440 ? Shape.Column
            : Shape.Stage;
    }

    /// <summary>
    /// The part of <see cref="BigHeading"/> that stays free while the controls are visible. Empty if they need all of it.
    /// </summary>
    public Box BigHeadingBeside(ControlLayout controls)
    {
        if (Shape == Shape.Line || HasSongRow)
        {
            var first = controls
                .Boxes.Where(box => box.Overlaps(BigHeading))
                .Select(static box => box.X)
                .DefaultIfEmpty(BigHeading.Right + 8)
                .Min();
            var width = first - 8 - BigHeading.X;
            return width >= 60 ? BigHeading with { Width = width } : Box.Empty;
        }

        // The time of a break gives way too, so that the title fits above the controls.
        var top = Caption.Width > 0 ? Caption.Y : BigHeading.Y;
        return Shape == Shape.Column ? Box.Empty : BigHeading with { Y = top, Height = Controls.Y - 2 - top };
    }

    public static OverlayLayout Create(float width, float height, double textScale) =>
        ShapeFor(width, height) switch
        {
            Shape.Line => CreateLine(width, height, (float)textScale),
            Shape.Card => CreateCard(width, height, (float)textScale),
            Shape.Column => CreateColumn(width, height, (float)textScale),
            _ => CreateStage(width, height, (float)textScale),
        };

    /// <summary>The two answers to the question after a break. The second one is empty where there is no room for it.</summary>
    public (Box Start, Box Later) Choices()
    {
        var gap = Shape == Shape.Line ? 6 : 8;
        var later = Shape == Shape.Line ? 78 : 84;
        var room = Actions.Width - gap - later;
        return room >= 72
            ? (Actions with { Width = MathF.Min(room, 144) }, Actions with { X = Actions.X + MathF.Min(room, 144) + gap, Width = later })
            : (Actions with { Width = MathF.Min(Actions.Width, 144) }, Box.Empty);
    }

    private static OverlayLayout CreateLine(float width, float height, float textScale)
    {
        const float pad = 10;
        var cover = new Box(pad, pad, height - (2 * pad), height - (2 * pad));
        var left = cover.Right + 16;
        var words = new Box(left, 4, width - left - 20, height - 8);

        // A short line gives up buttons rather than squeezing the title out or reaching into the cover.
        var controls =
            width - 292 >= cover.Right + 90 ? 292
            : width - 236 >= cover.Right + 90 ? 236
            : width - 196 >= cover.Right + 8 ? 196
            : 156;
        return new OverlayLayout
        {
            Shape = Shape.Line,
            Page = new Vector2(width, height),
            Cover = cover,
            Heading = Box.Empty,
            Lyrics = words,
            LyricSize = Math.Clamp(height * 0.3f, 17, 26) * textScale,
            Anchor = 0.5f,
            BigCover = cover,
            BigHeading = words,
            BigTitleSize = 16,
            Controls = new Box(width - controls, 0, controls, height),
        };
    }

    private static OverlayLayout CreateCard(float width, float height, float textScale)
    {
        const float pad = 14;
        var side = Math.Min(height - (2 * pad), width * 0.38f);
        var cover = new Box(pad, (height - side) / 2, side, side);
        var left = cover.Right + 20;
        var words = new Box(left, pad, width - left - 18, height - (2 * pad));
        return new OverlayLayout
        {
            Shape = Shape.Card,
            Page = new Vector2(width, height),
            Cover = cover,
            Heading = Box.Empty,
            Lyrics = words,
            LyricSize = Math.Clamp(height * 0.138f, 18, 28) * textScale,
            Anchor = 0.5f,
            BigCover = cover,
            BigHeading = words,
            BigTitleSize = 21,
            Controls = new Box(left - 8, height - 60, width - left + 8, 60),
        };
    }

    private static OverlayLayout CreateColumn(float width, float height, float textScale)
    {
        const float pad = 20;
        const float small = 52;
        var cover = new Box(pad, pad, small, small);
        var heading = new Box(cover.Right + 14, pad, width - cover.Right - 14 - pad, small);
        var top = cover.Bottom + 18;

        const float words = 92;
        var side = Math.Max(48, Math.Min(width - (2 * pad), height - (2 * pad) - words));
        var gap = Math.Max(pad, (height - side - words) / 2);
        var left = (width - side) / 2;
        return new OverlayLayout
        {
            Shape = Shape.Column,
            Page = new Vector2(width, height),
            Cover = cover,
            Heading = heading,
            Lyrics = new Box(pad, top, width - (2 * pad), height - top - 16),
            LyricSize = Math.Clamp(width * 0.071f, 19, 34) * textScale,
            Anchor = 0.3f,
            BigCover = new Box(left, gap, side, side),
            BigHeading = new Box(left, gap + side + 16, Math.Max(side, width - left - pad), words - 16),
            BigTitleSize = 23,
            Controls = new Box(0, height - 72, width, 72),
        };
    }

    private static OverlayLayout CreateStage(float width, float height, float textScale)
    {
        const float pad = 26;
        const float words = 60;
        var side = Math.Min(height - (2 * pad) - words, width * 0.36f);
        var top = (height - side - words) / 2;
        var cover = new Box(pad, top, side, side);
        var left = cover.Right + 34;

        var bigSide = Math.Min(height - (2 * pad), width * 0.46f);
        var bigLeft = pad + bigSide + 32;
        return new OverlayLayout
        {
            Shape = Shape.Stage,
            Page = new Vector2(width, height),
            Cover = cover,
            Heading = new Box(pad, cover.Bottom + 12, side + 16, words - 12),
            Lyrics = new Box(left, pad - 6, width - left - 26, height - (2 * pad) + 12),
            LyricSize = Math.Clamp(height * 0.084f, 22, 44) * textScale,
            Anchor = 0.36f,
            BigCover = new Box(pad, (height - bigSide) / 2, bigSide, bigSide),
            BigHeading = new Box(bigLeft, pad, width - bigLeft - pad, height - (2 * pad)),
            BigTitleSize = Math.Clamp(height * 0.1f, 26, 44),
            Controls = new Box(left - 14, height - 74, width - left + 14, 74),
        };
    }
}
