using System.Numerics;
using TrackRecord.Rendering;
using TrackRecord.Settings;
using TrackRecord.Study;

namespace TrackRecord.Interface;

/// <summary>What the page of a shared picture lies on.</summary>
internal enum Backdrop
{
    Light,
    Dark,
    Colour,
}

/// <summary>How the user wants a picture.</summary>
/// <param name="Backdrop">What it lies on.</param>
/// <param name="ShowsSubject">Whether it says what was studied.</param>
/// <param name="Nameless">Tabs whose song nobody needs to know about.</param>
internal sealed record PictureStyle(Backdrop Backdrop, bool ShowsSubject, IReadOnlySet<int> Nameless);

/// <summary>
/// Draws a picture to show others: a page or a book with its tabs, lying on a desk. It contains colours, names and
/// times, never a cover, because covers belong to their artists.
/// </summary>
internal static class SharePicture
{
    public const int Width = 1080;
    public const int Height = 1350;
    private const float Scale = 1.97f;
    private const float PageHeight = 610;
    private const float LargestNumber = 184;
    private const float LargestName = 62;
    private const float MeaningSize = 25;
    private const float LargestSubject = 42;
    private const float DetailSize = 18;
    private const float Pad = PageLayout.Pad;

    /// <summary>Size of the picture in the units it is drawn in.</summary>
    public static Vector2 Size { get; } = new(Width / Scale, Height / Scale);

    private static Vector2 Corner { get; } =
        new((Size.X - PageLayout.Width - PageLayout.ShortestTab - (2 * PageLayout.TabStep)) / 2, (Size.Y - PageHeight) / 2);

    /// <summary>Where the tabs are on the picture, to find the one that was clicked.</summary>
    public static IReadOnlyList<Box> TabsOf(ShareCard card) =>
        [.. TabsOnPage(card).Select(static box => box with { X = box.X + Corner.X, Y = box.Y + Corner.Y })];

    public static byte[] Render(GraphicsDevice device, TextEngine text, ShareCard card, PictureStyle style, string family) =>
        device.Render(Width, Height, Scale, canvas => Draw(canvas, text, card, style, family));

    public static void Draw(Canvas canvas, TextEngine text, ShareCard card, PictureStyle style, string family)
    {
        var desk = new Box(0, 0, Size.X, Size.Y);
        var wood = DeskOf(card, style.Backdrop);
        canvas.Box(desk, 0, wood);
        canvas.Texture(desk, 0, Texture.Paper, 0.07f);
        canvas.Fade(
            desk,
            Shade.White.WithAlpha(style.Backdrop == Backdrop.Dark ? 0.03 : 0.2),
            Shade.Black.WithAlpha(style.Backdrop == Backdrop.Light ? 0.05 : 0.14),
            isDown: true
        );
        canvas.Scaled(Corner, 1, page => DrawPage(page, text, card, style, family));
    }

    /// <summary>A light desk goes with a page as dark as the overlay, the other two with paper.</summary>
    public static Shade DeskOf(ShareCard card, Backdrop backdrop) =>
        backdrop switch
        {
            Backdrop.Light => Shade.FromOklch(0.905, Math.Min(card.Chroma * 0.36, 0.04), card.Hue),
            Backdrop.Dark => Shade.FromOklch(0.215, Math.Min(card.Chroma * 0.2, 0.02), card.Hue),
            _ => Shade.FromOklch(0.62, Math.Clamp(card.Chroma, 0.03, 0.12), card.Hue),
        };

    private static List<Box> TabsOnPage(ShareCard card)
    {
        // Like on the page itself, but no name gets lost as long as there is room for all. One mix may fill the edge.
        const float margin = 14;
        const float length = PageHeight - (2 * margin);
        var hasRoom = card.Tabs.Count * (SessionPage.LeastForArtist + TabEdge.Gap) <= length + TabEdge.Gap;
        if (card.IsTimed && (card.Tabs.Count < 4 || !hasRoom))
        {
            return [.. PageLayout.Create(card.Tabs, PageHeight).Tabs];
        }

        var places = TabEdge.Share([.. card.Tabs.Select(static tab => tab.Seconds)], length, SessionPage.LeastForArtist);
        return
        [
            .. places.Select(
                static (place, i) =>
                    new Box(
                        PageLayout.Width,
                        margin + place.Start,
                        PageLayout.Uneven(i, PageLayout.ShortestTab, PageLayout.TabStep),
                        place.Length
                    )
            ),
        ];
    }

    private static void DrawPage(Canvas canvas, TextEngine text, ShareCard card, PictureStyle style, string family)
    {
        var page = new Box(0, 0, PageLayout.Width, PageHeight);
        var tabs = TabsOnPage(card);
        var shades = TabColours.For(card.Tabs);
        var strength = style.Backdrop == Backdrop.Dark ? 0.4f : 0.17f;
        foreach (var tab in tabs)
        {
            canvas.Shadow(tab with { X = tab.X - 20, Y = tab.Y + 1.5f, Width = tab.Width + 20 }, 5, 9, strength);
        }

        canvas.Shadow(page with { Y = 5 }, 14, 30, style.Backdrop == Backdrop.Dark ? 0.55f : 0.3f);
        // Most people see the picture as small as a message, so the names use all the room they all have.
        var scale = tabs.Count == 0 ? 1 : Math.Clamp(tabs.Min(static tab => tab.Height) / 44, 1, 1.5f);
        var showsArtists = SessionPage.ShowArtists(tabs);
        for (var i = 0; i < tabs.Count; i++)
        {
            var box = tabs[i];
            var hasName = !card.Tabs[i].IsQuiet && !style.Nameless.Contains(i) && box.Height >= 15;
            SessionPage.DrawTab(
                canvas,
                text,
                card.Tabs[i],
                box,
                hasName ? new Box(box.X + 15, box.Y, box.Width - 28, box.Height) : Box.Empty,
                shades[i],
                showsArtists,
                scale
            );
            if (card.IsTimed)
            {
                SessionPage.DrawTime(canvas, card.Tabs[i], box, shades[i]);
            }
        }

        Palette palette;
        if (card.IsBook)
        {
            var cloth = Shade.FromOklch(0.42, 0.095, card.Hue);
            palette = new Palette(cloth, Shade.FromOklch(0.985, 0.012, card.Hue), Shade.FromOklch(0.86, 0.1, card.Hue), false);
            Stationery.Book(canvas, page, 12, cloth);
        }
        else
        {
            palette = Palette.Create(style.Backdrop == Backdrop.Light ? Theme.Cover : Theme.Paper, card.Hue, card.Chroma);
            Stationery.Page(canvas, page, 14, palette.Surface);
        }

        DrawWords(canvas, text, card, style, palette, family, card.IsBook ? 14 : 0);
    }

    private static void DrawWords(
        Canvas canvas,
        TextEngine text,
        ShareCard card,
        PictureStyle style,
        Palette palette,
        string family,
        float shift
    )
    {
        var left = Pad + shift;
        var width = PageLayout.Width - left - Pad;
        var quiet = palette.Text.WithAlpha(palette.Strength(0.66f));
        card = card.Without(!style.ShowsSubject, style.Nameless);
        var subject = card.Subject.Length > 0 ? card.Subject : card.Instead;
        float y;
        if (card.IsNumber)
        {
            y =
                SessionPage.DrawNumber(
                    canvas,
                    text,
                    card.Headline,
                    card.Meaning,
                    string.Empty,
                    palette,
                    family,
                    new Box(left, PageLayout.Left.Y, width, 0),
                    LargestNumber,
                    MeaningSize
                ) - 7;
        }
        else
        {
            using var name = LargeName(text, card.Headline, width, LargestName, 4);
            canvas.Text(name, new Vector2(left, 26), palette.Text);
            y = 26 + name.Height + 14;
            Row(card.Meaning.Replace("through ", "through\n", StringComparison.Ordinal), MeaningSize, Weight.Regular, quiet);
            y -= 3;
        }

        using (var what = LargeName(text, subject, width, LargestSubject, 3))
        {
            canvas.Text(what, new Vector2(left - 1, y), palette.Text);
            y += what.Height + 14;
        }

        if (card.Detail.Length > 0)
        {
            // A row that has to break does so between its two thoughts, not inside a name.
            using var whole = text.Create(card.Detail, text.Interface, DetailSize, Weight.Regular, 10000, 1);
            Row(
                whole.Width > width ? card.Detail.Replace(", ", "\n", StringComparison.Ordinal) : card.Detail,
                DetailSize,
                Weight.Regular,
                quiet
            );
        }

        const float logo = 42;
        var bottom = PageHeight - Pad;
        if (card.Mark > 0)
        {
            Stationery.Seal(canvas, text, new Vector2(PageLayout.Width - Pad - 34, bottom - 108), 34, card.Mark, palette);
        }

        using var app = text.Create("Track Record", text.Interface, 17, Weight.Semibold, 200, 1);
        using var date = text.CreateFitting(card.When, text.Interface, 14.5f, 11, Weight.Regular, width - logo - 9);
        Logo.Draw(canvas, new Box(left - 1, bottom - logo - 1, logo, logo), !palette.IsLight);
        canvas.Text(app, new Vector2(left + logo + 10, bottom - 44), palette.Text);
        canvas.Text(date, new Vector2(left + logo + 10, bottom - 21), quiet);

        void Row(string words, float size, Weight weight, Shade shade)
        {
            using var row = text.Create(words, text.Interface, size, weight, width);
            canvas.Text(row, new Vector2(left, y), shade);
            y += row.Height + 1;
        }
    }

    /// <summary>As large as the longest word and the number of rows allow.</summary>
    private static TextBlock LargeName(TextEngine text, string name, float width, float largest, int rows)
    {
        for (var size = largest; ; size -= 2)
        {
            var block = text.Create(name, text.Interface, size, Weight.Semibold, width);
            if ((block.LongestWord <= width && block.Height <= size * 1.33f * (rows + 0.1f)) || size <= 20)
            {
                return block;
            }

            block.Dispose();
        }
    }
}
