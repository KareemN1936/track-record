using System.Globalization;

namespace TrackRecord.Study;

public enum Stretch
{
    Day,
    Week,
    Month,
    All,
}

/// <summary>A stretch of time to look back at, found through any day in it.</summary>
public sealed record Period(Stretch Stretch, DateOnly Day)
{
    public DateOnly First =>
        Stretch switch
        {
            Stretch.Day => Day,
            Stretch.Week => StudyDay.MondayOf(Day),
            Stretch.Month => StudyDay.FirstOfMonth(Day),
            _ => DateOnly.MinValue,
        };

    /// <summary>The first day that no longer belongs to it.</summary>
    public DateOnly End =>
        Stretch switch
        {
            Stretch.Day => Day.AddDays(1),
            Stretch.Week => First.AddDays(7),
            Stretch.Month => First.AddMonths(1),
            _ => DateOnly.MaxValue,
        };

    public bool Contains(DateOnly day) => day >= First && day < End;

    public bool Contains(StudySession session) => Contains(session.Day);

    /// <summary>The way a person would name it, for example "7 to 13 December".</summary>
    public string Name
    {
        get
        {
            var last = End.AddDays(-1);
            return Stretch switch
            {
                Stretch.Day => Say(Day, "dddd d MMMM"),
                Stretch.Week when First.Month == last.Month => $"{First.Day} to {Say(last, "d MMMM")}",
                Stretch.Week => $"{Say(First, "d MMMM")} to {Say(last, "d MMMM")}",
                Stretch.Month => Say(Day, "MMMM yyyy"),
                _ => "All time",
            };
        }
    }

    private static string Say(DateOnly day, string format) => day.ToString(format, CultureInfo.InvariantCulture);
}
