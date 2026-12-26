using System.Text.Json.Serialization;
using TrackRecord.Learning;

namespace TrackRecord.Settings;

public enum Theme
{
    /// <summary>A dark shade of the cover's own colour.</summary>
    Cover,
    Ink,
    Paper,
}

public enum Typeface
{
    Modern,
    Editorial,
    Condensed,
}

/// <summary>
/// Everything the user can change. Read from a file people may edit, so every value is checked. The properties are
/// settable because the JSON reader would give an <c>init</c> property that is missing from the file 0 or false
/// instead of the default written here.
/// </summary>
public sealed record AppSettings
{
    public const double SmallestText = 0.7;
    public const double LargestText = 2.0;

    /// <summary>Fainter than this and the window could not be found again.</summary>
    public const double LeastOpacity = 0.2;

    public static AppSettings Default { get; } = new();

    public Theme Theme { get; set; } = Theme.Cover;

    public Typeface Typeface { get; set; } = Typeface.Modern;

    public double TextScale { get; set; } = 1;

    /// <summary>Strength of the panel behind the lyrics, 0 to 1. The words themselves always stay solid.</summary>
    public double Backing { get; set; } = 1;

    /// <summary>Strength of the whole window, words and cover included. It turns solid while the pointer is on it.</summary>
    public double Opacity { get; set; } = 1;

    /// <summary>Clicks go to whatever is underneath, and the overlay fades while the pointer is over it.</summary>
    public bool ClickThrough { get; set; }

    /// <summary>Lets the overlay glide to a calmer part of the screen after the user switches window.</summary>
    public bool MoveAside { get; set; }

    public bool CoverMoments { get; set; } = true;

    /// <summary>Off by default: many people want lyrics exactly there, over a borderless game.</summary>
    public bool HideInFullscreen { get; set; }

    /// <summary>Follow whichever app Windows considers current instead of only Spotify.</summary>
    public bool AnyPlayer { get; set; }

    /// <summary>Ctrl+Alt shortcuts. On some keyboards Ctrl+Alt types letters, so they can be turned off.</summary>
    public bool Shortcuts { get; set; } = true;

    /// <summary>Puts a copy of the study book in Documents after every session.</summary>
    public bool CopyToDocuments { get; set; }

    public WindowPlace? Place { get; set; }

    public AppSettings Checked() =>
        this with
        {
            Theme = Enum.IsDefined(Theme) ? Theme : Theme.Cover,
            Typeface = Enum.IsDefined(Typeface) ? Typeface : Typeface.Modern,
            TextScale = Limit(TextScale, SmallestText, LargestText, 1),
            Backing = Limit(Backing, 0, 1, Default.Backing),
            Opacity = Limit(Opacity, LeastOpacity, 1, Default.Opacity),
            Place = Place?.Checked(),
        };

    private static double Limit(double value, double low, double high, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, low, high) : fallback;
}

/// <summary>
/// Where the overlay sits, stored relative to a monitor so it survives scaling, resolution and cable changes.
/// </summary>
/// <param name="Monitor">Device name of the monitor.</param>
/// <param name="X">0 is touching the left edge of the work area, 1 the right edge.</param>
/// <param name="Y">0 is touching the top edge of the work area, 1 the bottom edge.</param>
/// <param name="Width">Width in 96 DPI units.</param>
/// <param name="Height">Height in 96 DPI units.</param>
public sealed record WindowPlace(string Monitor, double X, double Y, double Width, double Height)
{
    public WindowPlace? Checked() =>
        double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Width) && double.IsFinite(Height) && Width > 0 && Height > 0
            ? this with
            {
                Monitor = Monitor ?? string.Empty,
                X = Math.Clamp(X, 0, 1),
                Y = Math.Clamp(Y, 0, 1),
            }
            : null;
}

/// <summary>Corrections the user made for one song.</summary>
/// <param name="NudgeMilliseconds">Positive shows the lines later.</param>
/// <param name="LyricsId">The LRCLIB entry the user picked over the automatic choice.</param>
/// <param name="Step">How far the user has got in learning the words. Kept while learning is switched off.</param>
/// <param name="IsLearning">Hides words so the user can remember them.</param>
public sealed record SongFix(int NudgeMilliseconds = 0, long? LyricsId = null, int Step = 0, bool IsLearning = false)
{
    /// <summary>One past the step that hides everything: the song was sung through without any help.</summary>
    public const int Known = HiddenWords.LastStep + 1;

    public static SongFix None { get; } = new();

    /// <summary>The step to show now, or 0 for ordinary lyrics.</summary>
    [JsonIgnore]
    public int HidingStep => IsLearning ? Math.Clamp(Step, 1, HiddenWords.LastStep) : 0;

    public SongFix WithStep(int step) => this with { Step = Math.Clamp(step, 0, Known), IsLearning = step > 0 };
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(Dictionary<string, SongFix>))]
internal sealed partial class SettingsJson : JsonSerializerContext;
