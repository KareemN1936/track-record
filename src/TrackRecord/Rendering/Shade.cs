namespace TrackRecord.Rendering;

/// <summary>
/// A colour, usually described in OKLCH: equal lightness numbers look equally light in every hue, which is what
/// lets one set of rules give readable text on any album cover.
/// </summary>
public readonly record struct Shade(float R, float G, float B, float A = 1)
{
    public static Shade White { get; } = new(1, 1, 1);

    public static Shade Black { get; } = new(0, 0, 0);

    public static Shade FromOklch(double lightness, double chroma, double hue, double alpha = 1)
    {
        // Reduce chroma until the colour exists on a normal screen, instead of clipping it to another hue.
        for (var amount = chroma; ; amount -= 0.01)
        {
            var color = Convert(lightness, Math.Max(0, amount), hue);
            if (amount <= 0 || (InRange(color.R) && InRange(color.G) && InRange(color.B)))
            {
                return new Shade(Encode(color.R), Encode(color.G), Encode(color.B), (float)alpha);
            }
        }
    }

    public Shade WithAlpha(double alpha) => this with { A = (float)alpha };

    public Windows.UI.Color ToColor() => Windows.UI.Color.FromArgb(ToByte(A), ToByte(R), ToByte(G), ToByte(B));

    public (double Lightness, double Chroma, double Hue) ToOklch()
    {
        double r = Decode(R),
            g = Decode(G),
            b = Decode(B);
        var l = Math.Cbrt((0.4122214708 * r) + (0.5363325363 * g) + (0.0514459929 * b));
        var m = Math.Cbrt((0.2119034982 * r) + (0.6806995451 * g) + (0.1073969566 * b));
        var s = Math.Cbrt((0.0883024619 * r) + (0.2817188376 * g) + (0.6299787005 * b));
        var lightness = (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s);
        var x = (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s);
        var y = (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s);
        return (lightness, Math.Sqrt((x * x) + (y * y)), Math.Atan2(y, x));
    }

    /// <summary>WCAG contrast between two solid colours, from 1 to 21.</summary>
    public static double Contrast(Shade first, Shade second)
    {
        var a = first.Luminance();
        var b = second.Luminance();
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <summary>This colour drawn over another.</summary>
    public Shade Over(Shade below) => new((R * A) + (below.R * (1 - A)), (G * A) + (below.G * (1 - A)), (B * A) + (below.B * (1 - A)));

    private double Luminance() => (0.2126 * Decode(R)) + (0.7152 * Decode(G)) + (0.0722 * Decode(B));

    private static (double R, double G, double B) Convert(double lightness, double chroma, double hue)
    {
        var x = chroma * Math.Cos(hue);
        var y = chroma * Math.Sin(hue);
        var l = Math.Pow(lightness + (0.3963377774 * x) + (0.2158037573 * y), 3);
        var m = Math.Pow(lightness - (0.1055613458 * x) - (0.0638541728 * y), 3);
        var s = Math.Pow(lightness - (0.0894841775 * x) - (1.2914855480 * y), 3);
        return (
            (4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s),
            (-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s),
            (-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s)
        );
    }

    private static bool InRange(double value) => value is >= -0.0005 and <= 1.0005;

    private static float Encode(double value)
    {
        value = Math.Clamp(value, 0, 1);
        return (float)(value <= 0.0031308 ? value * 12.92 : (1.055 * Math.Pow(value, 1 / 2.4)) - 0.055);
    }

    private static double Decode(float value) => value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);

    private static byte ToByte(float value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
}
