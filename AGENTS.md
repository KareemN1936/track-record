# SpotifyLyricsOverlay Agent Guide

## Project Purpose

SpotifyLyricsOverlay is a Windows-only WPF companion app that reads Spotify Desktop playback metadata from Windows media sessions and displays synchronized lyrics in a movable, resizable, always-on-top overlay.

## Architecture

- `Views` contain WPF XAML and window-specific mechanics.
- `ViewModels` expose bindable state and commands.
- `Services` handle operating-system access, settings, lyrics, caching, hotkeys, tray lifecycle, and shutdown.
- `Models` contain serializable and testable data types.
- `Helpers` contain reusable command, parsing, normalization, and interop helpers.
- Application composition is manual in `App.xaml.cs`; do not introduce a service locator.

## Naming Conventions

- Interfaces use the `I` prefix.
- Services end with `Service`.
- View models end with `ViewModel`.
- Window views end with `Window`.
- Use file-scoped namespaces and nullable-aware C#.

## Build Commands

```powershell
dotnet restore
dotnet build SpotifyLyricsOverlay.sln --configuration Debug
dotnet build SpotifyLyricsOverlay.sln --configuration Release
```

## Test Commands

```powershell
dotnet test SpotifyLyricsOverlay.sln --configuration Debug
dotnet test SpotifyLyricsOverlay.sln --configuration Release
```

## Release Commands

```powershell
dotnet publish src/SpotifyLyricsOverlay.App/SpotifyLyricsOverlay.App.csproj `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true
```

## Git Rules

- Commit only after restore, build, tests, and `git diff --check` pass.
- Do not force-push or rewrite published history.
- Do not commit `bin`, `obj`, publish output, settings, cache files, secrets, or credentials.
- Work on feature branches; do not merge directly into `main` or `master`.

## Zero-Warning Requirement

All Debug and Release builds must finish with `0 Warning(s)` and `0 Error(s)` unless a warning is documented with a strong technical justification.

## No-Secret Policy

The app must not require Spotify credentials for the first release. Do not commit tokens, API keys, personal settings, cached lyrics, or local diagnostic data.

## Windows-Only Requirement

The app targets WPF and Windows media/session APIs. Keep the project targeting `net10.0-windows10.0.19041.0` or a justified later Windows TFM.

## Media Detection

Spotify playback is detected through `Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager`. The app inspects media sessions, selects sessions whose source application identifier or metadata clearly belongs to Spotify, subscribes to media, playback, timeline, and session-list changes, and marshals updates to the WPF UI thread.

## Lyric Synchronization

Synchronized lyrics are parsed from LRC data into timestamped lines. Runtime synchronization uses the last reported Spotify position plus monotonic elapsed time while playing, with a user-configurable offset. Line selection should be efficient and testable.

## Settings And Caching

Settings live under `%LocalAppData%\SpotifyLyricsOverlay\settings.json` and are validated before use. Lyrics cache data lives under `%LocalAppData%\SpotifyLyricsOverlay\cache`, uses safe hashed keys, and must tolerate corrupted entries.

## Definition Of Done

- Debug and Release builds pass with zero warnings.
- Automated tests pass.
- Runtime checks pass for overlay lifecycle, Spotify/no-Spotify states, lyrics states, hotkeys, tray lifecycle, persistence, and shutdown.
- README and docs match actual behavior.
- No generated output, local settings, cache data, or secrets are tracked.
