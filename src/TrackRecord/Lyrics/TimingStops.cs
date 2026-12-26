namespace TrackRecord.Lyrics;

/// <summary>
/// Where the slider for the timing of the lyrics can stop. The stops are close together around "in time", where a tenth
/// of a second can be heard, and further apart towards the ends.
/// </summary>
public static class TimingStops
{
    private static readonly int[] Milliseconds =
    [
        -5000,
        -2000,
        -1000,
        -750,
        -500,
        -300,
        -200,
        -100,
        0,
        100,
        200,
        300,
        500,
        750,
        1000,
        2000,
        5000,
    ];

    public static int Count => Milliseconds.Length;

    /// <summary>The stop in the middle, where nothing is changed.</summary>
    public static int InTime => Count / 2;

    public static int At(int stop) => Milliseconds[Math.Clamp(stop, 0, Count - 1)];

    /// <summary>The place of any timing among the stops. One set with the keys may lie between two of them, or beyond the last.</summary>
    public static float PositionOf(int milliseconds)
    {
        if (milliseconds <= Milliseconds[0])
        {
            return 0;
        }

        for (var i = 1; i < Count; i++)
        {
            if (milliseconds <= Milliseconds[i])
            {
                return i - ((float)(Milliseconds[i] - milliseconds) / (Milliseconds[i] - Milliseconds[i - 1]));
            }
        }

        return Count - 1;
    }
}
