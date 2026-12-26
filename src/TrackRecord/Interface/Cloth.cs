using TrackRecord.Rendering;
using TrackRecord.Study;

namespace TrackRecord.Interface;

/// <summary>The colours of the books. A subject has the same colour wherever it appears.</summary>
internal static class Cloth
{
    /// <summary>Hues in the order books get them, chosen so that neighbours differ.</summary>
    private static readonly double[] Hues = [160, 290, 12, 238, 345, 128, 312, 205];

    /// <summary>Studying without a subject.</summary>
    private const double Plain = 48;

    public static double HueOf(Subject? subject) =>
        (
            subject is null || subject.Name.Length == 0 ? Plain
            : subject.Colour < Hues.Length ? Hues[subject.Colour]
            : subject.Colour * 137.5
        )
        * Math.PI
        / 180;

    public static double HueOf(StudyBook book, string subject) =>
        HueOf(book.Subjects.FirstOrDefault(known => known.Name.Equals(subject, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The strong colour of the book that is chosen or open.</summary>
    public static Shade Strong(double hue, bool isLight) => isLight ? Shade.FromOklch(0.42, 0.088, hue) : Shade.FromOklch(0.5, 0.11, hue);

    /// <summary>A small piece of the same colour on paper, where the strong one would look black.</summary>
    public static Shade Mark(double hue, bool isLight) => isLight ? Shade.FromOklch(0.64, 0.115, hue) : Shade.FromOklch(0.72, 0.115, hue);
}
