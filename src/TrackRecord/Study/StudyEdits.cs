namespace TrackRecord.Study;

/// <summary>What the user can put right on a session afterwards.</summary>
public static class StudyEdits
{
    /// <summary>Takes a song off the page. Its minutes were studied all the same, so they stay, without a name.</summary>
    public static IReadOnlyList<StudyTab> TakeOff(IReadOnlyList<StudyTab> tabs, StudyTab song) =>
        StudyTimer.Fold([.. tabs.Select(tab => tab.IsSameSong(song) ? new StudyTab(Seconds: tab.Seconds) : tab)]);

    /// <summary>Takes time off the end, for someone who left and forgot to stop.</summary>
    public static IReadOnlyList<StudyTab> Shorten(IReadOnlyList<StudyTab> tabs, TimeSpan by)
    {
        var left = tabs.Sum(static tab => tab.Seconds) - by.TotalSeconds;
        var kept = new List<StudyTab>();
        foreach (var tab in tabs)
        {
            if (left <= 0)
            {
                break;
            }

            kept.Add(tab with { Seconds = Math.Min(tab.Seconds, left) });
            left -= tab.Seconds;
        }

        return StudyTimer.Fold(kept);
    }
}
