using TrackRecord.Rendering;

namespace TrackRecord.Interface;

/// <summary>
/// Exactly where each control goes. Kept apart from drawing so a test can prove, for every window size, that nothing
/// touches anything else. A button without room is left out (its box is empty) instead of squeezed in.
/// </summary>
public sealed record ControlLayout(Box Rail, Box Time, Box Previous, Box PlayPause, Box Next, Box Study, Box Options, Box Hide)
{
    private const float Small = 36;
    private const float Large = 40;
    private const float Gap = 4;

    /// <summary>Room for the position and the length of the song.</summary>
    public const float FullTime = 66;

    /// <summary>Room for the position alone.</summary>
    private const float LeastTime = 33;

    /// <summary>The icons are narrower than their buttons, so the buttons start early to line the icons up with the words.</summary>
    private const float IconInset = 10;

    /// <summary>Buttons that say what they do. The first also has to hold "Continue".</summary>
    private const float PauseWidth = 82;
    private const float FinishWidth = 64;
    private const float StartWidth = 96;
    private const float StudyWidth = 66;

    public IEnumerable<Box> Boxes =>
        ((Box[])[Rail, Time, Previous, PlayPause, Next, Study, Options, Hide]).Where(static box => box.Width > 0);

    /// <param name="layout">The arrangement of the window.</param>
    /// <param name="besideBigCover">True while the big cover is shown, which reaches further than the small one.</param>
    /// <param name="hasMusic">False leaves out what only makes sense with a song.</param>
    public static ControlLayout Create(OverlayLayout layout, bool besideBigCover, bool hasMusic = true)
    {
        if (layout.IsForStudying && layout.Shape == Shape.Line)
        {
            return InOneRow(layout, hasMusic);
        }

        if (layout.HasSongRow)
        {
            return InTwoRows(layout, layout.IsForStudying || besideBigCover ? layout.BigHeading : layout.Heading, hasMusic);
        }

        var area = layout.Controls;
        var isLine = layout.Shape == Shape.Line;
        var words = besideBigCover && layout.Shape == Shape.Stage ? layout.BigHeading : layout.Lyrics;
        var left = isLine ? area.X + 4 : words.X - IconInset;
        var right = isLine ? area.Right - 12 : words.Right + IconInset;
        var middle = isLine ? area.Center.Y : area.Bottom - (layout.Shape == Shape.Card ? 25 : 30);

        var last = new Box(right - Small, middle - (Small / 2), Small, Small);
        var canHide = right - left >= Large + (3 * Small) + (3 * Gap);
        var hide = canHide ? last : Box.Empty;
        var options = canHide ? last with { X = last.X - Gap - Small } : last;
        var free = options.X - Gap - left;

        var hasPrevious = free >= Small + Large + Small + (2 * Gap);
        var hasNext = free >= Large + Small + Gap;

        // The disc of the main button fills its box, so without a button before it, it starts right where the words do.
        var x = hasPrevious || isLine ? left : left + Math.Min(IconInset, Math.Max(0, free - (hasNext ? Large + Small + Gap : Large)));
        var previous = hasPrevious ? Take(Small) : Box.Empty;
        var playPause = Take(Large);
        var next = hasNext ? Take(Small) : Box.Empty;

        // Studying is what the app is for, so the button says so wherever there is room for the word.
        var room = options.X - Gap - x;
        var study =
            room >= StudyWidth + Gap ? new Box(options.X - Gap - StudyWidth, middle - 16, StudyWidth, 32)
            : room >= Small ? options with { X = options.X - Gap - Small }
            : Box.Empty;
        var end = (study.Width > 0 ? study.X : options.X) - 6;
        x += 12 - Gap;
        var time = isLine || end - x < LeastTime ? Box.Empty : new Box(x, middle - 9, end - x, 18);
        var rail = isLine ? Box.Empty : new Box(words.X, area.Y + (layout.Shape == Shape.Card ? 7 : 10), words.Width, 3);
        if (!hasMusic)
        {
            return new ControlLayout(Box.Empty, Box.Empty, Box.Empty, Box.Empty, Box.Empty, study, options, hide);
        }

        return new ControlLayout(rail, time, previous, playPause, next, study, options, hide);

        Box Take(float size)
        {
            var box = new Box(x, middle - (size / 2), size, size);
            x += size + Gap;
            return box;
        }
    }

    /// <summary>A line while working: the music takes the place of the title, and pausing and finishing that of the time.</summary>
    private static ControlLayout InOneRow(OverlayLayout layout, bool hasMusic)
    {
        var left = layout.BigHeading.X - IconInset;
        var right = layout.Page.X - 12;
        var middle = layout.Page.Y / 2;
        var hasWords = right - left >= Small + Large + Small + (3 * Gap) + 12 + PauseWidth + FinishWidth + Small;
        var finish = hasWords ? FinishWidth : Small;
        var pause = hasWords ? PauseWidth : Small;
        var hide = new Box(right - Small, middle - (Small / 2), Small, Small);
        var second = Beside(hide, finish);
        var first = Beside(second, pause);
        var (previous, play, next) = hasMusic ? Music(left, first.X - 8, middle, Gap) : default;
        return new ControlLayout(Box.Empty, Box.Empty, previous, play, next, first, second, hide);

        static Box Beside(Box other, float width) =>
            new(other.X - Gap - width, other.Y + ((other.Height - PillHeight(width)) / 2), width, PillHeight(width));

        static float PillHeight(float width) => width > Small ? 32 : Small;
    }

    /// <summary>The time and its buttons on top, the song and its buttons at the bottom.</summary>
    private static ControlLayout InTwoRows(OverlayLayout layout, Box song, bool hasMusic)
    {
        var hide = new Box(song.Right + IconInset - Small, song.Center.Y - (Small / 2), Small, Small);
        var (previous, play, next) = hasMusic
            ? Music(song.X - IconInset, hide.X - Gap, song.Center.Y, song.Width >= 190 ? 12 : Gap)
            : default;
        var actions = layout.Actions;
        if (!layout.IsForStudying)
        {
            // In a break there is one thing to decide: to go on now.
            return new ControlLayout(
                Box.Empty,
                Box.Empty,
                previous,
                play,
                next,
                actions with
                {
                    Width = actions.Width >= StartWidth ? StartWidth : 0,
                },
                Box.Empty,
                hide
            );
        }

        var hasWords = actions.Width >= StudyLayout.TwoWords;
        var pause = actions with { Width = hasWords ? PauseWidth : Small };
        var finish = pause with { X = pause.Right + (hasWords ? 8 : 6), Width = hasWords ? FinishWidth : Small };
        return new ControlLayout(Box.Empty, Box.Empty, previous, play, next, pause, finish, hide);
    }

    /// <summary>Three buttons, or fewer where there is no room. The one that matters most goes last.</summary>
    private static (Box Previous, Box PlayPause, Box Next) Music(float left, float right, float middle, float gap)
    {
        var free = right - left;
        var hasPrevious = free >= Small + Large + Small + (2 * gap);
        var hasNext = free >= Large + Small + gap;
        if (free < Large)
        {
            return default;
        }

        // The disc of the main button fills its box, so without a button before it, it starts right where the words do.
        var x = hasPrevious ? left : left + Math.Min(IconInset, free - (hasNext ? Large + Small + gap : Large));
        var previous = hasPrevious ? Take(Small) : Box.Empty;
        var play = Take(Large);
        return (previous, play, hasNext ? Take(Small) : Box.Empty);

        Box Take(float size)
        {
            var box = new Box(x, middle - (size / 2), size, size);
            x += size + gap;
            return box;
        }
    }
}
