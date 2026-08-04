# SpotifyLyricsOverlay

SpotifyLyricsOverlay is an independent Windows companion application designed to display synchronized lyrics in an always-on-top overlay while Spotify Desktop is playing.

## Current Development Status

The current version contains the application foundation, a functional overlay, Spotify Desktop media-session detection, LRCLIB lyric lookup, LRC parsing, synchronized lyric line selection, global overlay shortcuts, notification-area lifecycle support, resilient local lyrics caching, accessibility-focused UI refinements, and a lightweight diagnostics surface. It provides a main control window, a reusable always-on-top lyrics overlay, overlay dragging, bottom-right resizing, adjustable opacity, adjustable current lyric font size, persistent overlay position, persistent overlay size, persistent appearance settings, safe fallback for invalid settings, a reset-layout control, live Spotify metadata from Windows media sessions, synchronized/plain lyric retrieval, parsed lyric text, previous/current/next synchronized lyric display, click-through mode, lock-position mode, global hotkeys, close-to-tray behavior, start-minimized support, a tray menu, cache status display, a clear-cache control, keyboard-friendly overlay hiding, tooltips, automation metadata, runtime diagnostics, and non-sensitive settings/cache path display.

## Screenshots

Screenshots are not committed yet. Planned screenshot slots for release notes:

- Main control window showing Spotify metadata, lyric status, overlay settings, and diagnostics.
- Floating always-on-top lyrics overlay with album artwork, playback controls, and previous/current/next lyric lines.

## Features

- Detects Spotify Desktop playback through Windows media sessions.
- Displays current track title, artist, album, playback state, position, and duration.
- Retrieves synchronized and plain lyrics from LRCLIB.
- Parses LRC lyrics and synchronizes previous/current/next lyric lines with playback.
- Provides a movable, resizable, transparent-capable, always-on-top overlay.
- Shows current track artwork and compact previous/play-pause/next controls in the overlay header.
- Supports opacity, font size, visible-line count, timing offset, always-on-top, lock-position, click-through, and start-minimized settings.
- Persists overlay layout and appearance.
- Caches lyric results locally and supports clearing the cache.
- Provides global shortcuts and a notification-area tray menu.
- Shows non-blocking diagnostics for common runtime states.

## Current Limitations

- Spotify account authentication and the Spotify Web API are intentionally not used.
- Automatic Windows startup registration is not implemented.
- Installer packaging is not implemented; releases are portable folder publishes.
- Album artwork, themes, translations, and lyric-provider selection are not implemented.
- Screenshots have not yet been captured for the repository.

Settings are stored for the current Windows user under the local application-data folder:

```text
%LocalAppData%\SpotifyLyricsOverlay\settings.json
```

Cached lyrics are stored for the current Windows user under:

```text
%LocalAppData%\SpotifyLyricsOverlay\cache
```

## Planned Core Features

- Detect Spotify Desktop playback on Windows.
- Retrieve synchronized lyrics from a supported lyrics source.
- Synchronize displayed lyrics with current playback position.
- Provide an always-on-top lyrics overlay.
- Support global shortcuts for common overlay actions.
- Offer system-tray controls for background use.

## Technology Stack

- C#
- .NET 10
- WPF
- Windows Desktop SDK-style project
- System.Text.Json for local settings persistence
- System.Text.Json for local lyrics cache persistence
- Windows.Media.Control for Spotify Desktop media-session detection
- HttpClient and LRCLIB for synchronized/plain lyrics lookup

## Prerequisites

- Windows 10 version 2004 or later.
- .NET 10 SDK with Windows Desktop runtime support.
- Visual Studio or another editor that supports SDK-style .NET projects and .NET 10.

## Build Instructions

```powershell
dotnet restore
dotnet build SpotifyLyricsOverlay.sln --configuration Debug
```

The GitHub Actions workflow at `.github/workflows/windows-build.yml` runs restore, Release build/test, publish, `git diff --check`, and publish-output artifact upload on Windows.

## Test Instructions

```powershell
dotnet test SpotifyLyricsOverlay.sln --configuration Debug
dotnet test SpotifyLyricsOverlay.sln --configuration Release
```

Additional documentation:

- [Architecture](docs/ARCHITECTURE.md)
- [Privacy](docs/PRIVACY.md)
- [Testing](docs/TESTING.md)
- [Troubleshooting](docs/TROUBLESHOOTING.md)
- [User Guide](docs/USER_GUIDE.md)

## Run Instructions

```powershell
dotnet run --project src/SpotifyLyricsOverlay.App/SpotifyLyricsOverlay.App.csproj
```

## First Use

1. Start Spotify Desktop.
2. Play or pause a track.
3. Launch SpotifyLyricsOverlay.
4. Click `Show Lyrics` or press `Ctrl+Alt+L`.
5. Move or resize the overlay as needed.

## Publish Instructions

Create a self-contained Windows x64 folder publish under `artifacts/publish/win-x64/`:

```powershell
dotnet publish src/SpotifyLyricsOverlay.App/SpotifyLyricsOverlay.App.csproj `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  /p:PublishProfile=win-x64-self-contained
```

## Current Project Structure

```text
SpotifyLyricsOverlay/
|-- src/
|   `-- SpotifyLyricsOverlay.App/
|       |-- Helpers/
|       |   |-- LrcParser.cs
|       |   |-- RelayCommand.cs
|       |   |-- SynchronizedLyricSelector.cs
|       |   |-- TrackMetadataNormalizer.cs
|       |   `-- WindowInteropHelpers.cs
|       |-- Models/
|       |   |-- AppSettings.cs
|       |   |-- LyricLine.cs
|       |   |-- LyricsCacheEntry.cs
|       |   |-- LyricsChangedEventArgs.cs
|       |   |-- LyricsLookupStatus.cs
|       |   |-- LyricsResult.cs
|       |   |-- PlaybackPositionChangedEventArgs.cs
|       |   |-- PlaybackStateChangedEventArgs.cs
|       |   |-- PlaybackStatus.cs
|       |   |-- SynchronizedLyricsChangedEventArgs.cs
|       |   `-- TrackInfo.cs
|       |-- Services/
|       |   |-- Lyrics/
|       |   |   |-- ILyricsLookupService.cs
|       |   |   |-- ILyricsProvider.cs
|       |   |   |-- ILyricsSynchronizationService.cs
|       |   |   |-- LrcLibLyricsProvider.cs
|       |   |   |-- LyricsCacheService.cs
|       |   |   |-- LyricsLookupService.cs
|       |   |   `-- LyricsSynchronizationService.cs
|       |   |-- Media/
|       |   |   |-- IMediaSessionService.cs
|       |   |   `-- SpotifyMediaSessionService.cs
|       |   |-- DiagnosticsService.cs
|       |   |-- IDiagnosticsService.cs
|       |   |-- IOverlayWindowService.cs
|       |   |-- ISettingsService.cs
|       |   |-- JsonSettingsService.cs
|       |   |-- GlobalHotkeyService.cs
|       |   |-- OverlayWindowService.cs
|       |   `-- TrayIconService.cs
|       |-- ViewModels/
|       |   |-- LyricsOverlayViewModel.cs
|       |   |-- MainViewModel.cs
|       |   `-- OverlaySettingsViewModel.cs
|       |-- Views/
|       |   |-- LyricsOverlayWindow.xaml
|       |   |-- LyricsOverlayWindow.xaml.cs
|       |   |-- MainWindow.xaml
|       |   `-- MainWindow.xaml.cs
|       |-- Properties/
|       |   `-- PublishProfiles/
|       |       `-- win-x64-self-contained.pubxml
|       |-- App.xaml
|       |-- App.xaml.cs
|       `-- SpotifyLyricsOverlay.App.csproj
|-- SpotifyLyricsOverlay.sln
|-- docs/
|   |-- ARCHITECTURE.md
|   |-- IMPLEMENTATION_PLAN.md
|   |-- PRIVACY.md
|   |-- TESTING.md
|   |-- TROUBLESHOOTING.md
|   `-- USER_GUIDE.md
|-- tests/
|   `-- SpotifyLyricsOverlay.Tests/
|       |-- DiagnosticsServiceTests.cs
|       |-- JsonSettingsServiceTests.cs
|       |-- LrcParserTests.cs
|       |-- LyricsCacheServiceTests.cs
|       |-- LyricsLookupServiceTests.cs
|       |-- PlaybackPositionEstimatorTests.cs
|       |-- SynchronizedLyricSelectorTests.cs
|       |-- TrackMetadataNormalizerTests.cs
|       `-- SpotifyLyricsOverlay.Tests.csproj
|-- .github/
|   `-- workflows/
|       `-- windows-build.yml
|-- AGENTS.md
|-- .editorconfig
|-- .gitignore
`-- README.md
```

## Spotify Detection

SpotifyLyricsOverlay reads playback metadata locally through Windows media sessions using `GlobalSystemMediaTransportControlsSessionManager`. It selects sessions whose source application identifier clearly belongs to Spotify and ignores unrelated media sessions. The app does not use Spotify account authentication and does not inspect or automate Spotify Desktop's internal user interface.

## Lyrics Provider

Lyrics are retrieved from LRCLIB using its public `/api/get` and `/api/search` endpoints. The app sends track title, artist, album, and duration when available, uses a long-lived `HttpClient`, includes a SpotifyLyricsOverlay User-Agent, applies a request timeout, and cancels stale lyric requests when the Spotify track changes. Synchronized lyrics are preferred when available; plain lyrics are used as an honest fallback.

Lyrics data is provided by LRCLIB when available. SpotifyLyricsOverlay is an independent client and does not bundle LRCLIB data.

## Lyrics Cache

Successful synchronized, plain, and instrumental lyric results are cached as readable JSON files under `%LocalAppData%\SpotifyLyricsOverlay\cache`. Cache file names use stable SHA-256 hashes of normalized track identity fields rather than raw song titles. The lookup service checks the cache before contacting LRCLIB, ignores malformed or expired cache entries without crashing, and exposes a main-window control to clear cached lyrics.

## LRC Parsing

Synchronized LRC text is parsed into timestamped lyric lines before display. The parser supports multiple timestamps per line, two- and three-digit fractional timestamps, offset metadata, duplicate timestamps, out-of-order input, malformed-line tolerance, blank timestamped lines, Unicode text, and right-to-left text.

## Lyric Synchronization

The overlay selects previous, current, and next lyric lines from parsed LRC data using the last reported Spotify playback position plus local stopwatch elapsed time while playback is active. A user synchronization offset setting is applied before line selection. Line selection uses binary search over ordered timestamps.

## Overlay Controls And Shortcuts

- `Ctrl+Alt+L`: show or hide the overlay.
- `Ctrl+Alt+K`: enable or disable click-through mode.
- `Ctrl+Alt+Up`: increase lyric synchronization offset.
- `Ctrl+Alt+Down`: decrease lyric synchronization offset.

Click-through mode lets mouse input pass to windows underneath the overlay. Use `Ctrl+Alt+K` to disable it again.

The overlay can also be dragged by its background, resized from the bottom-right handle, hidden with its `X` button, and hidden with `Esc` when focused. The overlay header includes album artwork, song title, artist, previous-track, play/pause, and next-track buttons when Spotify exposes those controls through Windows media sessions.

## Tray Lifecycle

Closing the main control window hides it to the Windows notification area. Use the tray menu to show or hide lyrics, reopen the control window, pause or resume overlay updates, open settings, or exit the app. The explicit Exit action shuts down the overlay, media subscriptions, hotkeys, lyric services, settings persistence, and tray resources.

## Accessibility And Input

The control window uses labeled sliders, tooltips, and automation metadata for key controls. The overlay hide button is keyboard-focusable, and the overlay can be hidden with `Esc` when it has keyboard focus.

## Diagnostics

The control window displays the latest non-sensitive runtime diagnostic message, diagnostic severity, settings file path, and lyrics cache folder. Startup, global shortcut registration, media-session startup, and cache clearing report status through an in-process diagnostics service. Detailed non-fatal failures are written to debug output without requiring a logging package.

## Privacy

Playback metadata is read locally from Windows media sessions. Lyrics queries send track metadata to LRCLIB only when lyrics are needed. Settings and cached lyrics are stored locally under the current user's local application-data folder. The app does not require Spotify credentials and does not include analytics.

## Contributing

Use the commands in [Testing](docs/TESTING.md) before committing. Keep changes Windows-compatible, nullable-clean, warning-free, and free of secrets, generated publish output, user settings, and cache data.

## Spotify Affiliation

SpotifyLyricsOverlay is not affiliated with, endorsed by, or sponsored by Spotify AB.
