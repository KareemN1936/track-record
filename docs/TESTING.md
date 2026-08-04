# Testing

Run the standard verification commands from the repository root:

```powershell
dotnet restore
dotnet build SpotifyLyricsOverlay.sln --configuration Debug
dotnet test SpotifyLyricsOverlay.sln --configuration Debug
dotnet build SpotifyLyricsOverlay.sln --configuration Release
dotnet test SpotifyLyricsOverlay.sln --configuration Release
git diff --check
```

The automated test project does not require Spotify Desktop, an internet connection, a real LRCLIB response, a particular monitor layout, or user settings.

Current automated coverage includes:

- LRC parsing edge cases
- Synchronized lyric line selection
- Playback position estimation for pause, resume, and seek behavior
- Track metadata normalization and duration tolerance
- Settings validation, serialization, malformed JSON recovery, and clamping
- Lyrics cache key generation, round-tripping, corruption recovery, and clearing
- Lyrics lookup cache usage and stale-result protection
- Diagnostics service eventing

Runtime checks are still useful for Windows-specific behavior such as topmost windows, click-through mode, global hotkeys, tray menu behavior, and live Spotify media-session updates.
