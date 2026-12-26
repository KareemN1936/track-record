using System.Numerics;
using TrackRecord.Rendering;

namespace TrackRecord.Interface;

/// <summary>
/// Draws the things of this app as things: pages, tabs and books with a surface, an edge and light from the top left.
/// Words and numbers stay flat, because they are there to be read.
/// </summary>
internal static class Stationery
{
    /// <summary>A sheet that is round at its spine and straight where the tabs are.</summary>
    public static void Page(Canvas canvas, Box box, float radius, Shade surface)
    {
        canvas.Page(box, radius, surface);
        canvas.InsidePage(box, radius, inside => Paper(inside, box, surface));
    }

    /// <summary>What makes a coloured area look like paper, for where the colour itself is already there.</summary>
    public static void Paper(Canvas canvas, Box box, Shade surface)
    {
        var isLight = IsLight(surface);
        Grain(canvas, box, surface);

        // The page bends at the spine and shows the sheets below it at the other side.
        canvas.Fade(box with { Width = 5 }, Shade.Black.WithAlpha(isLight ? 0.09 : 0.26), Shade.Black.WithAlpha(0));
        canvas.Fade(box with { X = box.X + 5, Width = 12 }, Shade.White.WithAlpha(isLight ? 0.4 : 0.055), Shade.White.WithAlpha(0));
        for (var sheet = 0; sheet < 2; sheet++)
        {
            var x = box.Right - 1.5f - (sheet * 2);
            canvas.Line(
                new Vector2(x, box.Y),
                new Vector2(x, box.Bottom),
                1,
                isLight ? Shade.Black.WithAlpha(0.1 - (sheet * 0.04)) : Shade.White.WithAlpha(0.12 - (sheet * 0.05))
            );
        }
    }

    /// <summary>A book bound in linen, standing upright. Its shadow is drawn apart, below everything that stands beside it.</summary>
    public static void Book(Canvas canvas, Box box, float radius, Shade cloth)
    {
        var isLight = IsLight(cloth);
        canvas.Page(box, radius, cloth);
        canvas.InsidePage(box, radius, inside =>
        {
            inside.Texture(box, 0, Texture.Cloth, isLight ? 0.1f : 0.14f);
            inside.Fade(box, Shade.White.WithAlpha(isLight ? 0.22 : 0.09), Shade.Black.WithAlpha(isLight ? 0.05 : 0.14), isDown: true);

            // The spine is round, and beside it the cover bends when the book is opened.
            inside.Fade(box with { Width = 4 }, Shade.Black.WithAlpha(isLight ? 0.14 : 0.3), Shade.Black.WithAlpha(0));
            inside.Fade(box with { X = box.X + 3, Width = 7 }, Shade.White.WithAlpha(isLight ? 0.35 : 0.13), Shade.White.WithAlpha(0));
            inside.Fade(box with { X = box.X + 9, Width = 3 }, Shade.Black.WithAlpha(0), Shade.Black.WithAlpha(isLight ? 0.16 : 0.34));
            inside.Fade(box with { X = box.X + 12, Width = 3 }, Shade.Black.WithAlpha(isLight ? 0.16 : 0.34), Shade.Black.WithAlpha(0));
            inside.Line(
                new Vector2(box.X, box.Y + 0.5f),
                new Vector2(box.Right, box.Y + 0.5f),
                1,
                Shade.White.WithAlpha(isLight ? 0.6 : 0.2)
            );
            inside.Line(
                new Vector2(box.Right - 0.5f, box.Y),
                new Vector2(box.Right - 0.5f, box.Bottom),
                1,
                Shade.Black.WithAlpha(isLight ? 0.12 : 0.3)
            );
        });
    }

    /// <summary>The edge of the pages of a closed book, seen beside its cover.</summary>
    public static void Pages(Canvas canvas, Box box, Shade paper)
    {
        if (box.Width <= 0)
        {
            return;
        }

        var isLight = IsLight(paper);
        canvas.Box(box, 1, paper);
        for (var x = box.X + 1.5f; x < box.Right - 0.5f; x += 2)
        {
            canvas.Line(new Vector2(x, box.Y), new Vector2(x, box.Bottom), 0.8f, Shade.Black.WithAlpha(isLight ? 0.16 : 0.3));
        }

        canvas.Fade(box with { Width = MathF.Min(5, box.Width) }, Shade.Black.WithAlpha(0.28), Shade.Black.WithAlpha(0));
        canvas.Line(new Vector2(box.Right - 0.5f, box.Y), new Vector2(box.Right - 0.5f, box.Bottom), 1, Shade.Black.WithAlpha(0.2));
    }

    /// <summary>A book that lies open: its cover, two pages and the fold between them. Tabs come out at the right.</summary>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="box">The whole book without the tabs.</param>
    /// <param name="fold">Where the fold is, from the left.</param>
    /// <param name="cloth">The colour of the cover.</param>
    /// <param name="surface">The colour of the paper.</param>
    public static void OpenBook(Canvas canvas, Box box, float fold, Shade cloth, Shade surface)
    {
        const float border = 6;
        var isLight = IsLight(surface);
        canvas.Box(box, 13, cloth);
        canvas.Texture(box, 13, Texture.Cloth, 0.14f);
        canvas.Outline(box, 13, 1, Shade.White.WithAlpha(0.16));

        // The sheets below the open ones show a little at both sides.
        var pages = new Box(box.X + border, box.Y + border, box.Width - (2 * border) + 2, box.Height - (2 * border));
        var under = Shade.Black.WithAlpha(isLight ? 0.13 : 0.3).Over(surface);
        canvas.Box(pages, 8, under);
        var top = pages with { X = pages.X + 2.5f, Width = pages.Width - 5 };
        canvas.Box(top, 7, surface);
        canvas.Texture(top, 7, Texture.Paper, isLight ? 0.034f : 0.06f);

        // Paper rises towards the fold and then falls into it.
        var x = box.X + fold;
        canvas.Fade(new Box(x - 46, top.Y, 26, top.Height), Shade.White.WithAlpha(0), Shade.White.WithAlpha(isLight ? 0.35 : 0.035));
        canvas.Fade(
            new Box(x - 20, top.Y, 20, top.Height),
            Shade.White.WithAlpha(isLight ? 0.35 : 0.035),
            Shade.Black.WithAlpha(isLight ? 0.16 : 0.34)
        );
        canvas.Fade(new Box(x, top.Y, 22, top.Height), Shade.Black.WithAlpha(isLight ? 0.13 : 0.3), Shade.Black.WithAlpha(0));
        canvas.Line(new Vector2(x, top.Y), new Vector2(x, top.Bottom), 1, Shade.Black.WithAlpha(isLight ? 0.2 : 0.5));
    }

    /// <summary>The shadow a book throws on what is behind it.</summary>
    public static void BookShadow(Canvas canvas, Box box, bool isNear) =>
        canvas.Shadow(box with { X = box.X + 3, Y = box.Y + 5, Height = box.Height - 5 }, 6, isNear ? 18 : 10, isNear ? 0.32f : 0.16f);

    /// <summary>The surface alone, without the spine and the sheets at the edge.</summary>
    public static void Grain(Canvas canvas, Box box, Shade surface) =>
        canvas.Texture(box, 0, Texture.Paper, IsLight(surface) ? 0.034f : 0.06f);

    /// <summary>A tab of coloured paper that comes out from under a page on its left.</summary>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="box">The part of the tab that is seen.</param>
    /// <param name="radius">Round corners on the outside.</param>
    /// <param name="shade">Its colour.</param>
    /// <param name="shadow">How far the shadow of the page falls on it.</param>
    public static void Tab(Canvas canvas, Box box, float radius, Shade shade, float shadow)
    {
        radius = MathF.Min(radius, box.Height / 2);
        canvas.Tab(box, radius, shade);
        if (box.Height < 5)
        {
            canvas.Fade(box with { Width = shadow }, Shade.Black.WithAlpha(0.2 * shade.A), Shade.Black.WithAlpha(0));
            return;
        }

        canvas.InsideTab(box, radius, inside =>
        {
            inside.Texture(box, 0, Texture.Paper, 0.11f * shade.A);
            inside.Fade(box, Shade.White.WithAlpha(0.13 * shade.A), Shade.Black.WithAlpha(0.045 * shade.A), isDown: true);
            inside.Line(new Vector2(box.X, box.Y + 0.5f), new Vector2(box.Right, box.Y + 0.5f), 1, Shade.White.WithAlpha(0.3 * shade.A));
            inside.Line(
                new Vector2(box.X, box.Bottom - 0.5f),
                new Vector2(box.Right, box.Bottom - 0.5f),
                1,
                Shade.Black.WithAlpha(0.16 * shade.A)
            );
            inside.Fade(
                box with
                {
                    Width = shadow,
                },
                Shade.Black.WithAlpha((0.3 + (0.006 * (shadow - 13))) * shade.A),
                Shade.Black.WithAlpha(0)
            );
        });
    }

    /// <summary>
    /// A round stamp with the hours that were reached, pressed into the paper or the linen: two rings, the number, and
    /// the word that says what it counts.
    /// </summary>
    public static void Seal(Canvas canvas, TextEngine text, Vector2 centre, float radius, int hours, Palette palette)
    {
        var ink = palette.Accent;
        var ring = new Box(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);
        canvas.Outline(ring, radius, MathF.Max(1, radius * 0.055f), ink);
        canvas.Outline(ring.Shrink(radius * 0.13f), radius * 0.87f, MathF.Max(0.6f, radius * 0.025f), ink.WithAlpha(0.7));
        var hasWord = radius >= 26;
        var digits = hours.ToString(System.Globalization.CultureInfo.InvariantCulture);
        using var number = text.CreateNumber(
            hasWord ? digits : digits + "h",
            text.Interface,
            radius
                * (
                    hasWord
                        ? hours < 100
                            ? 0.92f
                            : 0.72f
                        : hours < 100
                            ? 0.78f
                            : 0.64f
                )
        );
        var height = number.Height * 0.72f;
        canvas.Text(
            number,
            new Vector2(centre.X - (number.Width / 2), centre.Y - (number.Height / 2) - (hasWord ? radius * 0.13f : radius * 0.02f)),
            ink
        );
        if (hasWord)
        {
            using var word = text.Create("hours", text.Interface, radius * 0.3f, Weight.Semibold, radius * 2, 1);
            canvas.Text(word, new Vector2(centre.X - (word.Width / 2), centre.Y + (height * 0.36f)), ink);
        }
    }

    private static bool IsLight(Shade surface) => surface.ToOklch().Lightness > 0.6;

    /// <summary>Ink for words on a tab: nearly black, with a little of its colour.</summary>
    public static Shade InkOn(Shade shade)
    {
        var (_, chroma, hue) = shade.ToOklch();
        return Shade.FromOklch(0.25, Math.Min(chroma * 0.4, 0.05), hue);
    }
}
