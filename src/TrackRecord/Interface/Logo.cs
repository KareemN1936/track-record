using TrackRecord.Rendering;

namespace TrackRecord.Interface;

/// <summary>
/// The logo: an open book whose right page is a record. The first line of writing crosses the fold and becomes the
/// groove. The outlines are those of brand/logo/track-record-mark.svg and track-record-mark-black.svg.
/// </summary>
internal static class Logo
{
    private const float Size = 256;

    private const string Page =
        "M6.5 45.117A5 5 0 0 1 9.374 40.591A112 112 0 0 1 108.5 42.503V200.503A112 112 0 0 0 13.444 196.777A5 5 0 0 1 6.5 192.17ZM108.5 59.116A116.5 116.5 0 0 0 27.875 50.814A4.5 4.5 0 0 0 30.125 59.528A107.5 107.5 0 0 1 108.5 69.253ZM27.875 78.814A4.5 4.5 0 0 0 30.125 87.528A107.5 107.5 0 0 1 84.835 87.78A4.5 4.5 0 0 0 87.165 79.087A116.5 116.5 0 0 0 27.875 78.814ZM27.875 106.814A4.5 4.5 0 0 0 30.125 115.528A107.5 107.5 0 0 1 84.835 115.78A4.5 4.5 0 0 0 87.165 107.087A116.5 116.5 0 0 0 27.875 106.814ZM27.875 134.814A4.5 4.5 0 0 0 30.125 143.528A107.5 107.5 0 0 1 52.201 140.221A4.5 4.5 0 0 0 51.799 131.23A116.5 116.5 0 0 0 27.875 134.814Z";

    private const string Record =
        "M117.5 42.503A88 88 0 0 1 208.469 193.099A5 5 0 0 1 204.2 193.636A112 112 0 0 0 117.5 200.503ZM152.5 119A8.5 8.5 0 1 0 169.5 119A8.5 8.5 0 1 0 152.5 119ZM117.5 58.519V70.031A65.5 65.5 0 0 1 204.828 167.676A4.5 4.5 0 0 0 210.85 174.364A74.5 74.5 0 0 0 117.5 58.519Z";

    /// <summary>The label of the record and the pages underneath.</summary>
    private const string Label =
        "M130 119A31 31 0 1 1 192 119A31 31 0 1 1 130 119ZM152.5 119A8.5 8.5 0 1 0 169.5 119A8.5 8.5 0 1 0 152.5 119ZM6.5 211.169A3.5 3.5 0 0 1 8.484 208.014A112 112 0 0 1 113 211.966A112 112 0 0 1 208.505 204.159A3.5 3.5 0 0 1 210.77 207.434V216.928A3.5 3.5 0 0 1 206.062 220.214A140 140 0 0 0 113 218.966A140 140 0 0 0 11.421 223.69A3.5 3.5 0 0 1 6.5 220.491Z";

    /// <summary>All of it as one shape.</summary>
    private const string Whole =
        "M6.5 45.117A5 5 0 0 1 9.374 40.591A112 112 0 0 1 108.5 42.503V200.503A112 112 0 0 0 13.444 196.777A5 5 0 0 1 6.5 192.17ZM108.5 59.116A116.5 116.5 0 0 0 27.875 50.814A4.5 4.5 0 0 0 30.125 59.528A107.5 107.5 0 0 1 108.5 69.253ZM27.875 78.814A4.5 4.5 0 0 0 30.125 87.528A107.5 107.5 0 0 1 84.835 87.78A4.5 4.5 0 0 0 87.165 79.087A116.5 116.5 0 0 0 27.875 78.814ZM27.875 106.814A4.5 4.5 0 0 0 30.125 115.528A107.5 107.5 0 0 1 84.835 115.78A4.5 4.5 0 0 0 87.165 107.087A116.5 116.5 0 0 0 27.875 106.814ZM27.875 134.814A4.5 4.5 0 0 0 30.125 143.528A107.5 107.5 0 0 1 52.201 140.221A4.5 4.5 0 0 0 51.799 131.23A116.5 116.5 0 0 0 27.875 134.814ZM117.5 42.503A88 88 0 0 1 208.469 193.099A5 5 0 0 1 204.2 193.636A112 112 0 0 0 117.5 200.503ZM130 119A31 31 0 1 0 192 119A31 31 0 1 0 130 119ZM152.5 119A8.5 8.5 0 1 1 169.5 119A8.5 8.5 0 1 1 152.5 119ZM117.5 58.519V70.031A65.5 65.5 0 0 1 204.828 167.676A4.5 4.5 0 0 0 210.85 174.364A74.5 74.5 0 0 0 117.5 58.519ZM6.5 211.169A3.5 3.5 0 0 1 8.484 208.014A112 112 0 0 1 113 211.966A112 112 0 0 1 208.505 204.159A3.5 3.5 0 0 1 210.77 207.434V216.928A3.5 3.5 0 0 1 206.062 220.214A140 140 0 0 0 113 218.966A140 140 0 0 0 11.421 223.69A3.5 3.5 0 0 1 6.5 220.491Z";

    private static readonly Shade Orange = Colour(0xFF, 0x5A, 0x24);
    private static readonly Shade Ink = Colour(0x16, 0x17, 0x1D);
    private static readonly Shade Paper = Colour(0xFF, 0xF1, 0xE0);

    /// <summary>In its own colours.</summary>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="box">A square. The drawing is as wide as the box, with a little air above and below.</param>
    /// <param name="isOnDark">Whether the ground is dark. The record is light then.</param>
    public static void Draw(Canvas canvas, Box box, bool isOnDark) => canvas.Scaled(box.Position, box.Width / Size, inside =>
        {
            inside.Fill(Page, Orange);
            inside.Fill(Record, isOnDark ? Paper : Ink);
            inside.Fill(Label, Orange);
        });

    /// <summary>In one colour, for the place of a cover that is missing.</summary>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="box">A square with room around the drawing.</param>
    /// <param name="shade">Colour of the drawing.</param>
    public static void Draw(Canvas canvas, Box box, Shade shade)
    {
        var place = box.Shrink(box.Width * 0.19f);
        canvas.Scaled(place.Position, place.Width / Size, inside => inside.Fill(Whole, shade));
    }

    private static Shade Colour(int red, int green, int blue) => new(red / 255f, green / 255f, blue / 255f);
}
