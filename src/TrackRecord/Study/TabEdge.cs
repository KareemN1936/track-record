namespace TrackRecord.Study;

/// <summary>
/// Where the tabs go along an edge. The edge is a clock: a tab is as long as its song was heard, and the part that is
/// still bare is the time left.
/// </summary>
public static class TabEdge
{
    public const float Gap = 2;
    private const float Shortest = 3;

    /// <summary>Counting up has no end to measure against, so the edge stands for this much time, then twice as much, and so on.</summary>
    private static readonly TimeSpan OpenStretch = TimeSpan.FromMinutes(25);

    public static TimeSpan Whole(TimeSpan elapsed, TimeSpan? goal) =>
        goal is { } length
            ? length > elapsed
                ? length
                : elapsed
            : OpenStretch * Math.Max(1, Math.Ceiling(elapsed / OpenStretch));

    /// <param name="seconds">How long each song was heard.</param>
    /// <param name="whole">The time the whole edge stands for.</param>
    /// <param name="length">Length of the edge.</param>
    public static IReadOnlyList<(float Start, float Length)> Place(IReadOnlyList<double> seconds, TimeSpan whole, float length)
    {
        var places = new (float Start, float Length)[seconds.Count];
        var heard = 0.0;
        var free = 0f;
        for (var i = 0; i < seconds.Count; i++)
        {
            var start = MathF.Max(free, (float)(heard / whole.TotalSeconds * length));
            heard += seconds[i];
            var end = (float)(heard / whole.TotalSeconds * length) - Gap;
            places[i] = (start, MathF.Max(Shortest, end - start));
            free = start + places[i].Length + Gap;
        }

        // Many very short songs need more than their share; then all move together a little.
        var used = free - Gap;
        if (used > length)
        {
            var fit = length / used;
            for (var i = 0; i < places.Length; i++)
            {
                places[i] = (places[i].Start * fit, places[i].Length * fit);
            }
        }

        return places;
    }

    /// <summary>
    /// Fills the whole edge with a few tabs that all have room for a name. What is left after that goes to those that
    /// were heard longer.
    /// </summary>
    public static IReadOnlyList<(float Start, float Length)> Share(IReadOnlyList<double> seconds, float length, float least)
    {
        var places = new (float Start, float Length)[seconds.Count];
        var spare = Math.Max(0, length - (seconds.Count * (least + Gap)) + Gap);
        var total = Math.Max(1, seconds.Sum());
        var at = 0f;
        for (var i = 0; i < places.Length; i++)
        {
            // One or two songs look lost as walls of colour, so a tab only grows so far.
            places[i] = (at, MathF.Min(least + (float)(spare * seconds[i] / total), MathF.Max(least, length / 4)));
            at += places[i].Length + Gap;
        }

        return places;
    }
}
