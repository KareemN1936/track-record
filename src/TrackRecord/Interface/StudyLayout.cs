using System.Numerics;
using TrackRecord.Rendering;

namespace TrackRecord.Interface;

/// <summary>
/// Where everything goes while studying. One idea at every size: the time and its buttons on top, the song and its
/// buttons at the bottom. What gives way to a button stands in the same place, so nothing moves under the pointer.
/// </summary>
public static class StudyLayout
{
    /// <summary>How far tabs may reach out from under the page.</summary>
    public const float TabReach = 30;

    /// <summary>The same for a line, whose tabs hang from the bottom.</summary>
    public const float ShortTabReach = 14;

    /// <summary>What two buttons with words on them need, and what they need with icons.</summary>
    public const float TwoWords = 154;
    public const float TwoIcons = 78;

    public const float ButtonHeight = 36;

    /// <summary>Height of one of the two lines that say what the number means.</summary>
    public const float LabelRow = 21;

    /// <summary>Space above the first and below the last tab.</summary>
    private const float TabMargin = 10;

    private const float LargestDigits = 125;
    private const float DigitWidth = 0.8f;
    private const float Beside = 14;

    /// <summary>What a line needs for both buttons after a break, and how wide it has to be to have that to spare.</summary>
    private const float TwoChoices = 156;
    private const float RoomForTwo = 330;

    /// <summary>The song at the bottom needs this much below the words of a break.</summary>
    private const float LeastLyrics = 110;

    /// <summary>A session. The window keeps its size; the page gives up a strip so that the tabs have somewhere to be.</summary>
    /// <param name="width">Width of the window.</param>
    /// <param name="height">Height of the window.</param>
    /// <param name="digits">How many digits the number has.</param>
    public static OverlayLayout ForWork(float width, float height, int digits)
    {
        if (OverlayLayout.ShapeFor(width, height) == Shape.Line)
        {
            var line = Line(width, height - ShortTabReach);
            var clock = new Box(width - 18 - 104, 0, 104, line.Page.Y);
            return line with
            {
                IsForStudying = true,
                Tabs = new Box(TabMargin, line.Page.Y, width - (2 * TabMargin), ShortTabReach),
                Clock = clock,
                BigHeading = line.BigHeading with { Width = clock.X - 10 - line.BigHeading.X },
            };
        }

        var (frame, above) = Frame(width - TabReach, height, OverlayLayout.ShapeFor(width, height));
        var (number, labels, actions) = Time(above, digits, frame.Shape);
        return frame with
        {
            Tabs = new Box(frame.Page.X, TabMargin, TabReach, height - (2 * TabMargin)),
            Clock = number,
            Labels = labels,
            Actions = actions,
        };
    }

    /// <summary>After a break. The question takes the place of the time.</summary>
    public static OverlayLayout ForQuestion(float width, float height)
    {
        var shape = OverlayLayout.ShapeFor(width, height);
        if (shape == Shape.Line)
        {
            var line = Line(width, height);
            var room = width >= RoomForTwo ? TwoChoices : 84;
            var answers = new Box(width - 18 - room, (height / 2) - 16, room, 32);
            return line with
            {
                IsForStudying = true,
                Clock = line.BigHeading with { Width = answers.X - 10 - line.BigHeading.X },
                Actions = answers,
                BigHeading = Box.Empty,
            };
        }

        var (frame, above) = Frame(width, height, shape);
        if (frame.Shape == Shape.Card)
        {
            // There is no room for the song as well, and its cover is still there.
            above = above with { Height = frame.BigHeading.Bottom - above.Y };
            frame = frame with { BigHeading = Box.Empty };
        }

        var button = frame.Shape == Shape.Card ? 36 : 40;
        var words = above with { Height = MathF.Min(above.Height - button - (frame.Shape == Shape.Card ? 8 : 18), 116) };
        var top = frame.Shape == Shape.Card ? above.Bottom - button : words.Bottom + 18;
        return frame with { Clock = words, Actions = new Box(above.X, top, above.Width, button) };
    }

    /// <summary>A break has lyrics again, with the time left above them.</summary>
    public static OverlayLayout ForBreak(float width, float height, double textScale, int digits)
    {
        const float caption = 18;
        const float number = 46;
        var plain = OverlayLayout.Create(width, height, textScale);
        switch (plain.Shape)
        {
            case Shape.Line:
                var clock = new Box(width - 18 - 64, 0, 64, height);
                var narrow = plain.Lyrics with { Width = clock.X - 10 - plain.Lyrics.X };
                return plain with { Clock = clock, Lyrics = narrow, BigHeading = narrow };
            case Shape.Card:
                var below = new Box(plain.Lyrics.X, plain.Lyrics.Y + caption + 4, plain.Lyrics.Width, plain.Lyrics.Height - caption - 4);
                return plain with { Caption = plain.Lyrics with { Height = caption }, Lyrics = below, BigHeading = below };
            case Shape.Stage:
                var time = new Box(plain.Lyrics.X, 26, number * DigitWidth * digits, number);
                var words = plain.Lyrics with { Y = time.Bottom + 18, Height = plain.Lyrics.Bottom - time.Bottom - 18 };
                return plain with
                {
                    Clock = time,
                    Labels = LabelsBeside(time, words.Right),
                    Lyrics = words,
                    BigCover = plain.Cover,
                    BigHeading = words,
                };
        }

        const float pad = 20;
        var (cover, song) = SongRow(width, height, pad);
        var top = pad + number + 22;
        var isRoomy = cover.Y - 16 - top >= LeastLyrics;
        if (!isRoomy)
        {
            top = pad + caption + 10;
        }

        var lyrics = new Box(pad, top, width - (2 * pad), cover.Y - 16 - top);
        var side = MathF.Min(lyrics.Width, lyrics.Height);
        var left = isRoomy ? new Box(pad, pad + 2, number * DigitWidth * digits, number) : Box.Empty;
        return plain with
        {
            Clock = left,
            Labels = isRoomy ? LabelsBeside(left, width - pad) : Box.Empty,
            Actions = isRoomy
                ? LabelsBeside(left, width - pad) with
                {
                    Y = left.Bottom - ButtonHeight,
                    Height = ButtonHeight,
                }
                : new Box(pad, pad, 0, 0),
            Caption = isRoomy ? Box.Empty : new Box(pad, pad, width - (2 * pad), caption),
            Cover = cover,
            Heading = song,
            Lyrics = lyrics,
            BigCover = new Box(pad, lyrics.Y + ((lyrics.Height - side) / 2), side, side),
            BigHeading = song with { X = pad, Width = width - (2 * pad) },
            BigTitleSize = 15,
            HasSongRow = true,
        };
    }

    /// <summary>In a short line the cover stays small, because there are more words than usual.</summary>
    private static OverlayLayout Line(float width, float height)
    {
        var line = OverlayLayout.Create(width, height, 1);
        var side = MathF.Min(line.Cover.Width, width * 0.16f);
        var cover = new Box(line.Cover.X, (height - side) / 2, side, side);
        var words = line.BigHeading with { X = cover.Right + 16, Width = line.BigHeading.Right - cover.Right - 16 };
        return line with { Cover = cover, BigCover = cover, BigHeading = words, Lyrics = words };
    }

    /// <summary>The cover and the song at the bottom, and the space above them that is free for the time.</summary>
    private static (OverlayLayout Frame, Box Above) Frame(float width, float height, Shape shape)
    {
        // Two columns side by side need more room than a cover with lyrics does.
        shape = shape == Shape.Stage && width < 560 ? Shape.Column : shape;
        var frame = OverlayLayout.Create(width, height, 1) with
        {
            Shape = shape,
            Page = new Vector2(width, height),
            Heading = Box.Empty,
            Lyrics = Box.Empty,
            IsForStudying = true,
            HasSongRow = true,
        };
        if (shape == Shape.Column)
        {
            const float pad = 20;
            var (cover, song) = SongRow(width, height, pad);
            var top = height >= 300 ? 28 : pad;
            return (
                frame with
                {
                    Cover = cover,
                    BigCover = cover,
                    BigHeading = song,
                    BigTitleSize = 15,
                },
                new Box(pad, top, width - (2 * pad), cover.Y - 18 - top)
            );
        }

        var isCard = shape == Shape.Card;
        var edge = isCard ? 14 : 26;
        var side = isCard ? MathF.Min(height - (2 * edge), width * 0.38f) : MathF.Min(height - (2 * edge), width * 0.4f);
        var picture = new Box(edge, (height - side) / 2, side, side);
        var x = picture.Right + (isCard ? 20 : 34);
        var room = width - x - (isCard ? 18 : 26);
        var row = isCard ? 40 : 54;
        var title = new Box(x, height - edge - row, room, row);
        var y = edge + 2;
        return (
            frame with
            {
                Cover = picture,
                BigCover = picture,
                BigHeading = title,
                BigTitleSize = isCard ? 15.5f : 21,
            },
            new Box(x, y, room, title.Y - (isCard ? 6 : 14) - y)
        );
    }

    private static (Box Cover, Box Song) SongRow(float width, float height, float pad)
    {
        var side = Math.Clamp(height * 0.13f, 44, 60);
        var cover = new Box(pad, height - pad - side, side, side);
        return (cover, new Box(cover.Right + 14, cover.Y, width - cover.Right - 14 - pad, side));
    }

    /// <summary>The number as large as it can be, with room for what it means and for the two buttons.</summary>
    private static (Box Number, Box Labels, Box Actions) Time(Box area, int digits, Shape shape)
    {
        // With enough height, the buttons have a place of their own and nothing has to give way to them.
        var high = area.Height - 16 - ButtonHeight;
        if (shape == Shape.Column && high - 12 - (2 * LabelRow) >= 52)
        {
            var number = area with { Height = Digits(high - 12 - (2 * LabelRow), area.Width) };
            var labels = area with { Y = number.Bottom + 12, Height = 2 * LabelRow };
            return (number, labels, area with { Y = labels.Bottom + 16, Height = ButtonHeight });
        }

        if (shape == Shape.Stage)
        {
            var number = Narrow(Digits(high, area.Width - Beside - 150));
            return (number, LabelsBeside(number, area.Right), area with { Y = number.Bottom + 18, Height = ButtonHeight });
        }

        // Words on the buttons are worth a smaller number, but not a tiny one.
        foreach (var (needed, least) in ((float, float)[])[(TwoWords, 42), (TwoIcons, 34)])
        {
            var height = MathF.Min(shape == Shape.Card ? 50 : LargestDigits, Digits(area.Height, area.Width - Beside - needed));
            if (height >= least)
            {
                var number = Narrow(height);
                var labels = LabelsBeside(number, area.Right);
                return (number, labels, labels with { Y = number.Bottom - ButtonHeight, Height = ButtonHeight });
            }
        }

        // So small that there is only a number, and it gives way itself.
        var only = area with { Height = MathF.Min(area.Height, Digits(48, area.Width)) };
        return (only, Box.Empty, only with { Y = only.Bottom - ButtonHeight, Height = ButtonHeight });

        float Digits(float height, float width) => MathF.Min(LargestDigits, MathF.Min(height, width / (digits * DigitWidth)));

        Box Narrow(float height) => new(area.X, area.Y, height * DigitWidth * digits, height);
    }

    private static Box LabelsBeside(Box number, float right) =>
        new(number.Right + Beside, number.Bottom - (2 * LabelRow) + 4, right - number.Right - Beside, 2 * LabelRow);
}
