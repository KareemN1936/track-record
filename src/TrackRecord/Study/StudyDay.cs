namespace TrackRecord.Study;

/// <summary>
/// Which day a moment belongs to. Someone who studies at 00:40 calls that "tonight", so a day of studying lasts until
/// four in the morning. The clock where the session was recorded counts, so a trip never moves an old session.
/// </summary>
public static class StudyDay
{
    private static readonly TimeSpan Begins = TimeSpan.FromHours(4);

    public static DateOnly Of(DateTimeOffset moment) =>
        moment.DateTime < DateTime.MinValue + Begins ? DateOnly.MinValue : DateOnly.FromDateTime(moment.DateTime - Begins);

    public static DateOnly MondayOf(DateOnly day) =>
        ((int)day.DayOfWeek + 6) % 7 is var past && day.DayNumber >= past ? day.AddDays(-past) : day;

    public static DateOnly FirstOfMonth(DateOnly day) => new(day.Year, day.Month, 1);
}
