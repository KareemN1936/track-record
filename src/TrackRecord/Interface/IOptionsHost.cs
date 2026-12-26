using TrackRecord.Rendering;
using TrackRecord.Settings;

namespace TrackRecord.Interface;

/// <summary>What the options panel can read and change.</summary>
internal interface IOptionsHost
{
    AppSettings Settings { get; }

    Palette Palette { get; }

    Palette PreviewPalette(Theme theme);

    Shape Shape { get; }

    /// <summary>Extra delay for this song in milliseconds, or null if its lyrics have no times to adjust.</summary>
    int? SongNudge { get; }

    /// <summary>
    /// How many words of this song are hidden, from 0 to <see cref="Learning.HiddenWords.LastStep"/>, or null if it cannot be learned.
    /// </summary>
    int? LearningStep { get; }

    /// <summary>For example "Try another" or "2 of 5", or null when there is no song to look up.</summary>
    string? AlternativeLabel { get; }

    bool StartsWithWindows { get; set; }

    /// <summary>Whether a session is running or paused.</summary>
    bool IsStudying { get; }

    bool IsPaused { get; }

    /// <summary>Whether the user wants to see the small window.</summary>
    bool ShowsOverlay { get; set; }

    /// <summary>Whether two soft notes say that a session or a break is over.</summary>
    bool Sound { get; set; }

    void Change(AppSettings settings);

    void Resize(Shape shape);

    void Nudge(int milliseconds);

    void Learn(int step);

    /// <summary>Starts a session, or pauses or continues the one that is running.</summary>
    void ToggleStudying();

    /// <summary>Starts or stops learning this song by heart, where the user had got to.</summary>
    void ToggleLearning();

    void FindClearSpot();

    void TryAnother();

    /// <summary>Deletes every lyrics file kept on this PC.</summary>
    void ClearSavedLyrics();

    /// <summary>What the user has collected so far, for example "48 sessions, 34 h".</summary>
    string Collected { get; }

    /// <summary>How many songs the user took out of the soundtracks.</summary>
    int SongsLeftOut { get; }

    void BringBackSongs();

    /// <summary>Writes the whole study book into one file.</summary>
    bool SaveCopy(string path);

    /// <summary>Adds what is in a copy to what is here.</summary>
    /// <returns>How many sessions came back, or null if the file is not a copy.</returns>
    int? BringBack(string path);

    void OpenDataFolder();
}
