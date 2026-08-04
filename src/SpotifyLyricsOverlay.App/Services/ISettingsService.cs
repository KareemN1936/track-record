using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Services;

public interface ISettingsService
{
    string SettingsPath { get; }

    AppSettings Load();

    void Save(AppSettings settings);
}
