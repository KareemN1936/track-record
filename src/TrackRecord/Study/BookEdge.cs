namespace TrackRecord.Study;

/// <summary>
/// The tabs on the edge of a book: one for each session, longer for a longer one. When the edge is full, the oldest
/// make room, because a tab that cannot be seen or clicked says nothing.
/// </summary>
public static class BookEdge
{
    public const float Gap = 2;
    private const float Shortest = 9;
    private const float Longest = 34;

    /// <summary>Length of the tab of one hour.</summary>
    private const float PerHour = 28;

    /// <returns>Which session the first tab belongs to, and where each tab goes.</returns>
    /// <param name="sessions">Length of every session, the oldest first.</param>
    /// <param name="edge">Length of the edge.</param>
    public static (int First, IReadOnlyList<(float Start, float Length)> Tabs) Place(IReadOnlyList<TimeSpan> sessions, float edge)
    {
        var first = sessions.Count;
        var used = -Gap;
        while (first > 0 && used + Gap + LengthOf(sessions[first - 1]) <= edge)
        {
            first--;
            used += Gap + LengthOf(sessions[first]);
        }

        var tabs = new List<(float, float)>();
        var start = 0f;
        for (var i = first; i < sessions.Count; i++)
        {
            var length = LengthOf(sessions[i]);
            tabs.Add((start, length));
            start += length + Gap;
        }

        return (first, tabs);
    }

    private static float LengthOf(TimeSpan session) => Math.Clamp((float)session.TotalHours * PerHour, Shortest, Longest);
}
