namespace TrackRecord.Study;

/// <summary>The lengths of a session and of a break that can be chosen on the desk.</summary>
public static class StudyLengths
{
    private const int Step = 5;

    /// <summary>0 counts up until the user finishes.</summary>
    private static readonly int[] Usual = [25, 50, 90, 0];

    public static IReadOnlyList<int> Breaks { get; } = [5, 10, 15];

    /// <summary>The usual lengths. One set by hand takes the place of the nearest, so there are never more of them.</summary>
    public static IReadOnlyList<int> Around(int chosen)
    {
        if (Usual.Contains(chosen))
        {
            return Usual;
        }

        var nearest = Usual.Where(static minutes => minutes > 0).MinBy(minutes => Math.Abs(minutes - chosen));
        return [.. Usual.Select(minutes => minutes == nearest ? chosen : minutes)];
    }

    /// <summary>The next multiple of five minutes. Without a limit there is nothing to add to, so it starts from the usual length.</summary>
    public static int Next(int chosen, bool isLonger) =>
        chosen == 0
            ? Usual[0]
            : Math.Clamp(isLonger ? ((chosen / Step) + 1) * Step : (((chosen - 1) / Step) * Step), Step, StudyBook.LongestFocus);

    /// <summary>The next longer or shorter break, or the same one at the end of the list.</summary>
    public static int NextBreak(int chosen, bool isLonger) =>
        isLonger
            ? Breaks.FirstOrDefault(minutes => minutes > chosen, Breaks[^1])
            : Breaks.LastOrDefault(minutes => minutes < chosen, Breaks[0]);
}
