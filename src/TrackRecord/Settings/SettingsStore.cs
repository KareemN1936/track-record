namespace TrackRecord.Settings;

/// <summary>Loads and saves settings and per-song fixes.</summary>
public sealed class SettingsStore(string folder)
{
    private readonly JsonFile<AppSettings> _settings = new(Path.Combine(folder, "settings.json"), SettingsJson.Default.AppSettings);
    private readonly JsonFile<Dictionary<string, SongFix>> _songs = new(
        Path.Combine(folder, "songs.json"),
        SettingsJson.Default.DictionaryStringSongFix
    );
    private Dictionary<string, SongFix>? _fixes;

    public AppSettings Load() => (_settings.Read() ?? AppSettings.Default).Checked();

    public void Save(AppSettings settings) => _settings.Write(settings);

    public SongFix FixFor(string songKey) => Fixes.GetValueOrDefault(songKey) ?? SongFix.None;

    public void SaveFix(string songKey, SongFix fix)
    {
        if (fix == SongFix.None)
        {
            Fixes.Remove(songKey);
        }
        else
        {
            Fixes[songKey] = fix;
        }

        _songs.Write(Fixes);
    }

    private Dictionary<string, SongFix> Fixes => _fixes ??= _songs.Read() ?? [];
}
