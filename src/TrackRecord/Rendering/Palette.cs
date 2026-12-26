using TrackRecord.Settings;

namespace TrackRecord.Rendering;

/// <summary>The colours of the overlay. All of them share the cover's hue, so the panel feels cut from the sleeve.</summary>
public sealed record Palette(Shade Surface, Shade Text, Shade Accent, bool IsLight)
{
    private const int HueSteps = 24;

    /// <summary>A warm, almost grey tone for covers without colour.</summary>
    public const double NeutralHue = 1.2;

    /// <summary>Deep blue for when there is no cover at all: before the first song, and while studying in silence.</summary>
    private const double NightHue = 4.8;
    private const double NightChroma = 0.1;

    public static Palette Night(Theme theme) => Create(theme, NightHue, NightChroma);

    /// <summary>
    /// Opacity for a line that should look this strong. Dark words on a light panel fade faster to the eye, so they
    /// are kept stronger to stay readable.
    /// </summary>
    public float Strength(float strength) => IsLight ? strength + ((1 - strength) * 0.42f) : strength;

    public static Palette Create(Theme theme, CoverImage? cover)
    {
        if (cover is null)
        {
            return Night(theme);
        }

        var (hue, chroma) = ColourOf(cover);
        return Create(theme, hue, chroma);
    }

    public static Palette Create(Theme theme, double hue, double chroma) =>
        theme switch
        {
            Theme.Paper => new Palette(
                Shade.FromOklch(0.955, Math.Min(chroma * 0.18, 0.022), hue),
                Shade.FromOklch(0.24, Math.Min(chroma * 0.3, 0.045), hue),
                Shade.FromOklch(0.52, Math.Min(chroma, 0.13), hue),
                true
            ),
            Theme.Ink => new Palette(
                Shade.FromOklch(0.165, 0.004, hue),
                Shade.FromOklch(0.97, 0.004, hue),
                Shade.FromOklch(0.82, Math.Min(chroma, 0.11), hue),
                false
            ),
            _ => new Palette(
                Shade.FromOklch(0.285 - (0.055 * Mud(hue)), Math.Clamp(chroma * 0.62, 0.006, 0.085) * (1 - (0.84 * Mud(hue))), hue),
                Shade.FromOklch(0.975, Math.Min(chroma * 0.08, 0.012), hue),
                Shade.FromOklch(0.86, Math.Min(chroma, 0.145), hue),
                false
            ),
        };

    /// <summary>
    /// How much a dark shade of this hue would look like mud, from 0 to 1. Yellow and lime do, so their pages are nearly
    /// black and leave the colour to the number.
    /// </summary>
    private static double Mud(double hue)
    {
        const double lime = 1.85;
        const double reach = 0.6;
        var turn = Math.IEEERemainder(hue - lime, 2 * Math.PI) / reach;
        return Math.Exp(-turn * turn);
    }

    public static (double Hue, double Chroma) ColourOf(CoverImage? cover) => cover is null ? (NeutralHue, 0) : FindColor(cover);

    /// <summary>
    /// Finds the hue a person would name when asked what colour the cover is: colourful pixels count more than
    /// large dull areas, and nearly black or white pixels do not count.
    /// </summary>
    private static (double Hue, double Chroma) FindColor(CoverImage cover)
    {
        Span<double> weights = stackalloc double[HueSteps];
        Span<double> chromas = stackalloc double[HueSteps];
        Span<double> sines = stackalloc double[HueSteps];
        Span<double> cosines = stackalloc double[HueSteps];
        weights.Clear();
        chromas.Clear();
        sines.Clear();
        cosines.Clear();

        var step = Math.Max(1, Math.Min(cover.Width, cover.Height) / 40);
        var counted = 0;
        for (var y = step / 2; y < cover.Height; y += step)
        {
            for (var x = step / 2; x < cover.Width; x += step)
            {
                var (lightness, chroma, hue) = cover.PixelAt(x, y).ToOklch();
                counted++;
                if (chroma < 0.03 || lightness is < 0.12 or > 0.97)
                {
                    continue;
                }

                var slot = (int)((hue + Math.PI) / (2 * Math.PI) * HueSteps) % HueSteps;
                weights[slot] += chroma;
                chromas[slot] += chroma * chroma;
                sines[slot] += Math.Sin(hue) * chroma;
                cosines[slot] += Math.Cos(hue) * chroma;
            }
        }

        var best = 0;
        var bestWeight = 0.0;
        for (var slot = 0; slot < HueSteps; slot++)
        {
            // Neighbours are added so a hue that straddles two slots is not split in half.
            var weight = weights[slot] + (0.5 * (weights[(slot + 1) % HueSteps] + weights[(slot + HueSteps - 1) % HueSteps]));
            if (weight > bestWeight)
            {
                (best, bestWeight) = (slot, weight);
            }
        }

        // A few coloured pixels on a black and white photo should not tint everything.
        if (weights[best] < counted * 0.004)
        {
            return (NeutralHue, 0);
        }

        return (Math.Atan2(sines[best], cosines[best]), chromas[best] / weights[best]);
    }
}
