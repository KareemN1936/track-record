using TrackRecord.Rendering;

namespace TrackRecord.Study;

/// <summary>
/// The page of a finished session: a large number on the page, and beside it one wide tab for every song with its name
/// on it. The window and the picture to share are the same page in two sizes.
/// </summary>
public sealed record PageLayout
{
    /// <summary>Size of the page in the window, without the tabs; everything else is measured in the same units.</summary>
    public const float Width = 300;
    public const float Height = 500;

    /// <summary>How far a tab reaches out at least, and what the longer ones add.</summary>
    public const float ShortestTab = 176;
    public const float TabStep = 9;

    /// <summary>How far a tab comes out further while the pointer is on it.</summary>
    public const float Pull = 8;

    /// <summary>How far anything ever reaches out.</summary>
    public const float FarthestTab = ShortestTab + (2 * TabStep) + Pull;

    public const float Pad = 24;
    private const float NameHeight = 18;
    private const float NameInset = 14;
    private const float TabMargin = 12;

    /// <summary>A tab lower than this has no room for words.</summary>
    private const float LeastForName = 15;

    /// <summary>The column for the number and what it was for.</summary>
    public static Box Left { get; } = new(Pad, 24, Width - (2 * Pad), Height - 24 - Pad);

    /// <summary>How far each tab reaches out where the edge should look used: never two the same in a row.</summary>
    public static float Uneven(int index, float shortest, float step) => shortest + (step * (((index * 7) + (index / 3)) % 3));

    public required IReadOnlyList<Box> Tabs { get; init; }

    /// <summary>One box on each tab, empty where the tab is too small to write on.</summary>
    public required IReadOnlyList<Box> Names { get; init; }

    public static PageLayout Create(IReadOnlyList<StudyTab> tabs, float height = Height)
    {
        var length = height - (2 * TabMargin);
        var total = TimeSpan.FromSeconds(Math.Max(1, tabs.Sum(static tab => tab.Seconds)));

        // The last tab ends with the edge rather than with the gap after it.
        var places = TabEdge.Place([.. tabs.Select(static tab => tab.Seconds)], total, length + TabEdge.Gap);
        var boxes = places
            .Select(static (place, i) => new Box(Width, TabMargin + place.Start, Uneven(i, ShortestTab, TabStep), place.Length))
            .ToList();
        var names = boxes
            .Select(
                (box, i) =>
                    tabs[i].IsQuiet || box.Height < LeastForName
                        ? Box.Empty
                        : new Box(box.X + NameInset, box.Center.Y - (NameHeight / 2), box.Width - (2 * NameInset), NameHeight)
            )
            .ToList();
        return new PageLayout { Tabs = boxes, Names = names };
    }
}
