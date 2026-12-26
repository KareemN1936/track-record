namespace TrackRecord.Study;

/// <summary>Hours that are worth a mark on the cover of a book. They can only be reached, never lost.</summary>
public static class HourMarks
{
    private static readonly int[] First = [5, 10, 25, 50, 100];
    private const int Then = 50;

    /// <returns>The highest mark reached, or 0.</returns>
    public static int Reached(TimeSpan total)
    {
        // A total of 4 h 59 min 40 s is shown as 5 h, so it has to count as 5 h.
        var hours = (int)Math.Floor((total.TotalMinutes + 0.5) / 60);
        return hours >= First[^1] ? hours / Then * Then : First.LastOrDefault(mark => mark <= hours);
    }

    public static int After(TimeSpan total)
    {
        var reached = Reached(total);
        return reached >= First[^1] ? reached + Then : First.First(mark => mark > reached);
    }
}
