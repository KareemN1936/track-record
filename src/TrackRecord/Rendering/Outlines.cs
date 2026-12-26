using System.Globalization;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;

namespace TrackRecord.Rendering;

/// <summary>Reads the small part of SVG's path language that the logo is written in.</summary>
internal static unsafe class Outlines
{
    public static void Trace(ReadOnlySpan<char> outline, ID2D1GeometrySink* sink)
    {
        var at = default(D2D_POINT_2F);
        while (!outline.IsEmpty)
        {
            var command = outline[0];
            outline = outline[1..];
            switch (command)
            {
                case 'M':
                    at = new D2D_POINT_2F { x = Next(ref outline), y = Next(ref outline) };
                    sink->BeginFigure(at, D2D1_FIGURE_BEGIN.D2D1_FIGURE_BEGIN_FILLED);
                    break;
                case 'L':
                    at = new D2D_POINT_2F { x = Next(ref outline), y = Next(ref outline) };
                    sink->AddLine(at);
                    break;
                case 'H':
                    at.x = Next(ref outline);
                    sink->AddLine(at);
                    break;
                case 'V':
                    at.y = Next(ref outline);
                    sink->AddLine(at);
                    break;
                case 'A':
                    var arc = new D2D1_ARC_SEGMENT
                    {
                        size = new D2D_SIZE_F { width = Next(ref outline), height = Next(ref outline) },
                        rotationAngle = Next(ref outline),
                        arcSize = Next(ref outline) > 0 ? D2D1_ARC_SIZE.D2D1_ARC_SIZE_LARGE : D2D1_ARC_SIZE.D2D1_ARC_SIZE_SMALL,
                        sweepDirection =
                            Next(ref outline) > 0
                                ? D2D1_SWEEP_DIRECTION.D2D1_SWEEP_DIRECTION_CLOCKWISE
                                : D2D1_SWEEP_DIRECTION.D2D1_SWEEP_DIRECTION_COUNTER_CLOCKWISE,
                    };
                    at = new D2D_POINT_2F { x = Next(ref outline), y = Next(ref outline) };
                    arc.point = at;
                    sink->AddArc(&arc);
                    break;
                case 'Z':
                    sink->EndFigure(D2D1_FIGURE_END.D2D1_FIGURE_END_CLOSED);
                    break;
                default:
                    throw new FormatException($"'{command}' is not part of an outline.");
            }
        }
    }

    /// <summary>Takes the next number off the front.</summary>
    private static float Next(ref ReadOnlySpan<char> outline)
    {
        outline = outline.TrimStart(' ');
        var length = 0;
        while (length < outline.Length && (char.IsAsciiDigit(outline[length]) || outline[length] is '.' or '-'))
        {
            length++;
        }

        var number = float.Parse(outline[..length], CultureInfo.InvariantCulture);
        outline = outline[length..];
        return number;
    }
}
