using System.Globalization;
using System.Numerics;
using TrackRecord.Rendering;
using TrackRecord.Study;

namespace TrackRecord.Interface;

/// <summary>Draws what is written on the page of a session, for the window and for the picture to share.</summary>
internal static class SessionPage
{
    public const float NumberSize = 172;

    /// <summary>From this height on, a tab is a wall of colour with room for larger words.</summary>
    private const float Tall = 120;

    /// <summary>A recording longer than this is a mix or a lecture, and gets marks for the time.</summary>
    private const double LongRecording = 15 * 60;

    /// <summary>A lower tab only has room for the name of the song.</summary>
    public const float LeastForArtist = 38;

    /// <summary>A tab lower than this has no room for words at all.</summary>
    private const float LeastForName = 15;

    /// <summary>The page has the colour of the song that was heard longest.</summary>
    public static Palette PaletteFor(StudySession session, Settings.Theme theme)
    {
        var longest = session.Tabs.Where(static tab => !tab.IsQuiet).MaxBy(static tab => tab.Seconds);
        return longest is null ? Palette.Night(theme) : Palette.Create(theme, longest.Hue, longest.Chroma);
    }

    /// <summary>The number and what it was for.</summary>
    /// <returns>Where the words end.</returns>
    public static float DrawNumber(Canvas canvas, TextEngine text, StudySession session, Palette palette, string family) =>
        DrawNumber(
            canvas,
            text,
            Recap.NumberOf(session.Length),
            Recap.MeaningOf(session.Length),
            session.Subject.Length > 0 ? session.Subject : "studying",
            palette,
            family,
            PageLayout.Left,
            NumberSize
        );

    /// <param name="canvas">Where to draw.</param>
    /// <param name="text">For the words.</param>
    /// <param name="number">The number.</param>
    /// <param name="meaning">What it counts, for example "minutes of".</param>
    /// <param name="subject">What it was for, or empty if something else says so.</param>
    /// <param name="palette">The colours of the page.</param>
    /// <param name="family">Font of the number.</param>
    /// <param name="room">Where it starts, and how wide it may be.</param>
    /// <param name="size">Largest size of the number.</param>
    /// <param name="wordSize">Size of the words below it.</param>
    /// <returns>Where the words end.</returns>
    public static float DrawNumber(
        Canvas canvas,
        TextEngine text,
        string number,
        string meaning,
        string subject,
        Palette palette,
        string family,
        Box room,
        float size,
        float wordSize = 15.5f
    )
    {
        var block = text.CreateNumber(number, family, size);
        if (block.Width > room.Width)
        {
            size *= room.Width / block.Width;
            block.Dispose();
            block = text.CreateNumber(number, family, size);
        }

        // The tops of the digits line up with the first tab.
        var y = room.Y + (size * 0.71f);
        canvas.Text(block, new Vector2(room.X - block.Lean, y - size), palette.Text);
        block.Dispose();

        y += 16;
        Row(meaning, Weight.Regular, palette.Text.WithAlpha(palette.Strength(0.62f)), 1);
        Row(subject, Weight.Semibold, palette.Text, 0);
        return y + 4;

        void Row(string words, Weight weight, Shade shade, int lines)
        {
            if (words.Length == 0)
            {
                return;
            }

            using var row = text.Create(words, text.Interface, wordSize, weight, room.Width, lines);
            canvas.Text(row, new Vector2(room.X, y), shade);
            y += row.Height + 1;
        }
    }

    /// <summary>
    /// Artists on every other tab would look like a mistake. They are shown if most tabs have room for them, and
    /// otherwise on none.
    /// </summary>
    public static bool ShowArtists(IReadOnlyList<Box> tabs)
    {
        var named = tabs.Count(static tab => tab.Height >= LeastForName);
        return tabs.Count(static tab => tab.Height >= LeastForArtist) * 3 >= named * 2;
    }

    /// <summary>One song: its tab, and its name and artist if there is room for them.</summary>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="text">For the name.</param>
    /// <param name="song">The song.</param>
    /// <param name="tab">The part of the tab that is seen.</param>
    /// <param name="name">Where the name goes, or empty.</param>
    /// <param name="shade">Colour of the tab.</param>
    /// <param name="showsArtist">Whether the artist stands below the name.</param>
    /// <param name="scale">How much larger than usual the words are.</param>
    /// <param name="tuck">How much of the tab lies under the page, in the shadow, until it is pulled out.</param>
    public static void DrawTab(
        Canvas canvas,
        TextEngine text,
        StudyTab song,
        Box tab,
        Box name,
        Shade shade,
        bool showsArtist,
        float scale = 1,
        float tuck = 0
    )
    {
        Stationery.Tab(canvas, tab with { X = tab.X - tuck, Width = tab.Width + tuck }, 5, shade, 13 + tuck);
        if (name.Width <= 0)
        {
            return;
        }

        const float lead = 1;
        var ink = Stationery.InkOn(shade);
        if (tab.Height >= Tall)
        {
            scale = MathF.Max(scale, 1.3f);
        }

        using var title = text.CreateFitting(song.Title, text.Interface, 13.5f * scale, 12, Weight.Semibold, name.Width);
        var middle = tab.Y + (tab.Height / 2);
        if (song.Artist.Length == 0 || !showsArtist || tab.Height < LeastForArtist)
        {
            canvas.Text(title, new Vector2(name.X - title.Left, middle - (title.Height / 2)), ink);
            return;
        }

        using var artist = text.CreateFitting(song.Artist, text.Interface, 11.5f * scale, 11, Weight.Regular, name.Width);
        var top = middle - ((title.Height + artist.Height - lead) / 2);
        canvas.Text(title, new Vector2(name.X - title.Left, top), ink);
        canvas.Text(artist, new Vector2(name.X - artist.Left, top + title.Height - lead), ink.WithAlpha(0.78));
    }

    /// <summary>
    /// Marks for the time along the edge of a long recording, like on a ruler: short ones for ten minutes, long ones
    /// for an hour. Three hours of one mix are then more than a wall of colour.
    /// </summary>
    public static void DrawTime(Canvas canvas, StudyTab song, Box tab, Shade shade)
    {
        if (song.Seconds < LongRecording || song.IsQuiet || tab.Height < 60)
        {
            return;
        }

        var ink = Stationery.InkOn(shade).WithAlpha(0.34);
        var step = tab.Height * 600 / (float)song.Seconds;
        for (var i = 1; i * step < tab.Height - 4; i++)
        {
            var y = tab.Y + (i * step);
            canvas.Line(new Vector2(tab.Right - (i % 6 == 0 ? 26 : 11), y), new Vector2(tab.Right, y), 1.2f, ink);
        }
    }

    public static string DateOf(StudySession session, bool withTime) =>
        session.Started.ToString(withTime ? "d MMMM, H:mm" : "d MMMM yyyy", CultureInfo.InvariantCulture);
}
