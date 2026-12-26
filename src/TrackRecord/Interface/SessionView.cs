using System.Numerics;
using TrackRecord.Rendering;
using TrackRecord.Study;

namespace TrackRecord.Interface;

/// <summary>The time of a session or a break, what it means, and the question after a break.</summary>
internal sealed class SessionView : IDisposable
{
    /// <summary>Height of a capital or a digit as a part of the letter size.</summary>
    private const float DigitHeight = 0.71f;

    /// <summary>Two rows of words are as high as one number.</summary>
    private const float WordRow = 0.98f;
    private const float WordsHeight = DigitHeight + WordRow + 0.1f;

    /// <summary>Letters such as g reach below the line that a box ends at.</summary>
    private const float Descent = 26;

    /// <summary>From the line that words stand on to the bottom of their row.</summary>
    private const float UnderWords = 4;
    private const float LabelSize = 14.5f;

    private readonly TextEngine _text;
    private Command? _hovered;

    public SessionView(GraphicsDevice device, TextEngine text)
    {
        _text = text;
        Number = new Picture(device);
        Labels = new Picture(device);
        Answers = new Picture(device);
    }

    /// <summary>The number of minutes, or the question.</summary>
    public Picture Number { get; }

    /// <summary>What the number means, or the whole time of a break in words.</summary>
    public Picture Labels { get; }

    public Picture Answers { get; }

    public static Command? ButtonAt(OverlayLayout layout, Vector2 at)
    {
        var (start, later) = layout.Choices();
        return start.Contains(at) ? Command.StartAgain
            : later.Contains(at) ? Command.NotNow
            : null;
    }

    /// <returns>Whether this changed anything.</returns>
    public bool Hover(Command? command)
    {
        var changed = _hovered != command;
        _hovered = command;
        return changed;
    }

    public void Paint(OverlayLayout layout, StudyFace face, Palette palette, string family, float scale)
    {
        var clock = layout.Clock;
        if (face.Phase == StudyPhase.BreakOver)
        {
            Number.Paint(clock.Size, scale, canvas => DrawQuestion(canvas, layout, face, palette, family));
            Number.Place(clock.Position, scale);
            Answers.Paint(layout.Actions.Size, scale, canvas => DrawAnswers(canvas, layout, face, palette));
            Answers.Place(layout.Actions.Position, scale);
            return;
        }

        if (clock.Width > 0)
        {
            Number.Paint(clock.Size + new Vector2(0, Descent), scale, canvas =>
            {
                if (layout.Shape == Shape.Line || layout.Labels.Width <= 0)
                {
                    DrawRow(canvas, clock, face, palette, family, endsRight: layout.Shape == Shape.Line);
                }
                else
                {
                    DrawNumber(canvas, clock, face, Shades(face, palette).Number, family);
                }
            });
            Number.Place(clock.Position, scale);
        }

        var words = layout.Caption.Width > 0 ? layout.Caption : layout.Labels;
        if (words.Width > 0)
        {
            Labels.Paint(words.Size, scale, canvas =>
            {
                if (layout.Caption.Width > 0)
                {
                    using var caption = _text.Create(
                        $"{NameOf(face)}, {face.Number} {face.ShortUnit} left",
                        _text.Interface,
                        13,
                        Weight.Semibold,
                        words.Width,
                        1
                    );
                    canvas.Text(caption, new Vector2(0, words.Height - UnderWords - 13), palette.Accent);
                }
                else
                {
                    DrawLabels(canvas, words, face, palette, isBelow: words.Y >= clock.Bottom);
                }
            });
            Labels.Place(words.Position, scale);
        }
    }

    public void Dispose()
    {
        Number.Dispose();
        Labels.Dispose();
        Answers.Dispose();
    }

    private static string NameOf(StudyFace face) => face.Phase == StudyPhase.Break ? "Break" : face.Subject;

    /// <summary>Colours of the number and of what it means. While paused, the word matters more than the number.</summary>
    private static (Shade Number, Shade Unit) Shades(StudyFace face, Palette palette) =>
        face.Phase == StudyPhase.Paused
            ? (palette.Accent.WithAlpha(palette.Strength(0.42f)), palette.Text)
            : (palette.Accent, palette.Text.WithAlpha(palette.Strength(0.66f)));

    /// <summary>A number stands on the bottom of its box and fills it. Words fill the same space in two rows.</summary>
    private void DrawNumber(Canvas canvas, Box box, StudyFace face, Shade shade, string family)
    {
        var rows = face.IsNumber ? [face.Number] : face.Number.Split(' ', 2);
        var size = box.Height / (rows.Length == 1 ? DigitHeight : WordsHeight);
        var width = 0f;
        foreach (var row in rows)
        {
            using var block = _text.CreateNumber(row, family, size);
            width = MathF.Max(width, block.Width);
        }

        size *= MathF.Min(1, (box.Width + 2) / width);
        for (var i = 0; i < rows.Length; i++)
        {
            using var block = _text.CreateNumber(rows[i], family, size);
            var baseline = box.Height - (rows.Length == 1 ? 0 : size * (0.1f + ((rows.Length - 1 - i) * WordRow)));
            canvas.Text(block, new Vector2(-block.Lean, baseline - size), shade);
        }
    }

    /// <summary>Number and unit in one row, for a window with little room.</summary>
    private void DrawRow(Canvas canvas, Box box, StudyFace face, Palette palette, string family, bool endsRight)
    {
        var size =
            !face.IsNumber ? 16
            : endsRight ? 24
            : MathF.Min(box.Height / DigitHeight, 48);
        using var number = _text.CreateNumber(face.Number, family, size);
        using var unit = _text.Create(face.ShortUnit, _text.Interface, 13, Weight.Regular, box.Width, 1);
        var gap = face.IsNumber ? 5 : 0;
        var x = endsRight ? box.Width - number.Width - unit.Width - gap : 0;
        var baseline = endsRight ? (box.Height + (size * DigitHeight)) / 2 : box.Height;
        var (strong, weak) = Shades(face, palette);
        canvas.Text(number, new Vector2(endsRight ? x : -number.Lean, baseline - size), strong);
        canvas.Text(unit, new Vector2(x + number.Width + gap, baseline - 13), weak);
    }

    private void DrawLabels(Canvas canvas, Box box, StudyFace face, Palette palette, bool isBelow)
    {
        var name = NameOf(face);
        var last = box.Height - UnderWords;
        var first = name.Length > 0 || isBelow ? last - StudyLayout.LabelRow : last;
        var size = MathF.Min(SizeFor(face.LongUnit, Weight.Regular), SizeFor(name, Weight.Semibold));
        using var unit = _text.Create(face.LongUnit, _text.Interface, size, Weight.Regular, 10000, 1);
        if (unit.Width <= box.Width + 1)
        {
            // Half a sentence says less than none.
            canvas.Text(unit, new Vector2(0, first - size), Shades(face, palette).Unit);
        }

        if (name.Length > 0)
        {
            using var subject = _text.Create(name, _text.Interface, size, Weight.Semibold, box.Width, 1);
            canvas.Text(subject, new Vector2(0, last - size), palette.Text);
        }

        float SizeFor(string words, Weight weight)
        {
            using var block = _text.Create(words, _text.Interface, LabelSize, weight, 10000, 1);
            return Math.Clamp(LabelSize * box.Width / MathF.Max(1, block.Width), 12, LabelSize);
        }
    }

    private void DrawQuestion(Canvas canvas, OverlayLayout layout, StudyFace face, Palette palette, string family)
    {
        const float small = 14;
        var box = layout.Clock;
        var isLine = layout.Shape == Shape.Line;
        var isPoster = layout.HasSongRow && box.Height >= 90;
        var hasSubject = face.Subject.Length > 0 && box.Height >= 44 && box.Width >= 90;
        var room = box.Height - (hasSubject ? 24 : 0);
        var question =
            isLine && box.Width < 170 ? "Ready?"
            : isPoster ? "Ready when\nyou are"
            : "Ready when you are";
        var largest =
            isLine ? 16
            : isPoster ? 34
            : 21;
        var rows = isPoster ? 2 : 1;
        var size = (float)largest;
        var title = _text.Create(question, family, size, Weight.Semibold, box.Width);
        while ((title.Lines > rows || title.Height > room) && size > 13)
        {
            title.Dispose();
            size *= 0.94f;
            title = _text.Create(question, family, size, Weight.Semibold, box.Width);
        }

        using (title)
        {
            var y = isLine ? (box.Height - title.Height - (hasSubject ? 20 : 0)) / 2 : -size * 0.16f;
            canvas.Text(title, new Vector2(0, y), palette.Text);
            if (hasSubject)
            {
                using var subject = _text.Create(face.Subject, _text.Interface, isLine ? 13 : small, Weight.Regular, box.Width, 1);
                canvas.Text(subject, new Vector2(0, y + title.Height + (isLine ? 1 : 4)), palette.Text.WithAlpha(palette.Strength(0.7f)));
            }
        }
    }

    private void DrawAnswers(Canvas canvas, OverlayLayout layout, StudyFace face, Palette palette)
    {
        var (start, later) = layout.Choices();
        Button(start, start.Width < 110 ? "Start" : $"Start {face.Next.ToLowerInvariant()}", Command.StartAgain, isMain: true);
        if (later.Width > 0)
        {
            Button(later, "Not now", Command.NotNow, isMain: false);
        }

        void Button(Box at, string label, Command command, bool isMain)
        {
            var box = at with { X = at.X - layout.Actions.X, Y = at.Y - layout.Actions.Y };
            var isHovered = _hovered == command;
            var (fill, ink) = isMain
                ? (palette.Text.WithAlpha(isHovered ? 1 : 0.92), palette.Surface.WithAlpha(1))
                : (palette.Text.WithAlpha(isHovered ? 0.2 : 0.11), palette.Text);
            canvas.Box(box, box.Height / 2, fill);
            using var text = _text.Create(label, _text.Interface, 13.5f, Weight.Semibold, box.Width, 1);
            canvas.Text(text, new Vector2(box.X + ((box.Width - text.Width) / 2), box.Y + ((box.Height - text.Height) / 2)), ink);
        }
    }
}
