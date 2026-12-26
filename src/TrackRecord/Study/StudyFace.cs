using System.Globalization;

namespace TrackRecord.Study;

/// <summary>What the window shows of a session at this moment, in words and numbers.</summary>
public sealed record StudyFace(StudyPhase Phase)
{
    /// <summary>Whether to show minutes and tabs. A session that has just ended stays until its page opens.</summary>
    public bool IsSession => Phase is StudyPhase.Focus or StudyPhase.Paused or StudyPhase.LastSong or StudyPhase.Done;

    /// <summary>The minutes, or a few words where a number would say nothing.</summary>
    public string Number { get; init; } = string.Empty;

    /// <summary>How much room the number needs. Words are two rows of about the width of two digits.</summary>
    public int Digits => IsNumber ? Number.Length : 2;

    public bool IsNumber => Number.Length > 0 && char.IsAsciiDigit(Number[0]);

    /// <summary>What the number means, for a small and for a large window.</summary>
    public string ShortUnit { get; init; } = string.Empty;

    public string LongUnit { get; init; } = string.Empty;

    public string Subject { get; init; } = string.Empty;

    public IReadOnlyList<StudyTab> Tabs { get; init; } = [];

    /// <summary>The time the whole edge stands for.</summary>
    public TimeSpan Whole { get; init; }

    /// <summary>Length of the session that would come next, for example "25 min".</summary>
    public string Next { get; init; } = string.Empty;

    public static StudyFace Of(StudyTimer timer, StudyBook book)
    {
        var face = new StudyFace(timer.Phase) { Subject = timer.Subject, Next = Length(book.FocusMinutes) };
        if (timer.Phase == StudyPhase.Break)
        {
            var rest = Up(timer.BreakLeft);
            return face with
            {
                Number = rest.ToString(CultureInfo.InvariantCulture),
                ShortUnit = "min",
                LongUnit = (rest == 1 ? "minute" : "minutes") + " left",
            };
        }

        if (!face.IsSession)
        {
            return face;
        }

        var minutes =
            timer.Phase == StudyPhase.Done ? timer.Session.Minutes
            : timer.Left is { } left ? Up(left)
            : (int)timer.Elapsed.TotalMinutes;
        var word = minutes == 1 ? "minute" : "minutes";
        face = face with
        {
            Tabs = timer.Tabs,
            Whole = TabEdge.Whole(timer.Elapsed, timer.Goal),
            Number = minutes.ToString(CultureInfo.InvariantCulture),
        };
        return timer.Phase switch
        {
            StudyPhase.LastSong => face with { Number = "Last song", LongUnit = "then you're done" },
            StudyPhase.Done => face with { ShortUnit = "min done", LongUnit = word + " done" },
            StudyPhase.Paused => face with { ShortUnit = "paused", LongUnit = "paused" },
            _ => face with { ShortUnit = "min", LongUnit = timer.Left is null ? word : word + " left" },
        };
    }

    /// <summary>A length the way it is chosen, for example "25 min" or "Open".</summary>
    public static string Length(int minutes) => minutes == 0 ? "Open" : $"{minutes} min";

    /// <summary>A total the way a person would say it, for example "6 h 40 min".</summary>
    public static string Total(TimeSpan time)
    {
        var minutes = (int)Math.Round(time.TotalMinutes, MidpointRounding.AwayFromZero);
        return minutes < 60 ? $"{minutes} min"
            : minutes % 60 == 0 ? $"{minutes / 60} h"
            : $"{minutes / 60} h {minutes % 60} min";
    }

    /// <summary>25 minutes stay 25 until the first of them has passed.</summary>
    private static int Up(TimeSpan time) => (int)Math.Ceiling(Math.Round(time.TotalMinutes, 3));
}
