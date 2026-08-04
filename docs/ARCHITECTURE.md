# Architecture

SpotifyLyricsOverlay is a Windows-only WPF application using manual composition in `App.xaml.cs`. The app intentionally avoids a dependency-injection framework so startup remains explicit and easy to inspect.

## Layers

- `Views` contain WPF XAML and window-specific mechanics such as dragging, resize thumb handling, and Escape-to-hide behavior.
- `ViewModels` expose bindable state and commands for the main control window and lyrics overlay.
- `Services` own operating-system integration, settings persistence, overlay lifecycle, lyrics lookup, synchronization, hotkeys, tray lifecycle, diagnostics, and caching.
- `Models` hold serializable or testable data types.
- `Helpers` contain reusable parsing, normalization, command, and interop helpers.

## Startup

`App.xaml.cs` creates the application graph in this order:

1. `DiagnosticsService`
2. `JsonSettingsService`
3. `OverlaySettingsViewModel`
4. `SpotifyMediaSessionService`
5. `LrcLibLyricsProvider`
6. `LyricsCacheService`
7. `LyricsLookupService`
8. `LyricsSynchronizationService`
9. `OverlayWindowService`
10. `MainViewModel`
11. `MainWindow`
12. `TrayIconService`
13. `GlobalHotkeyService`

The main window owns no overlay or Spotify-specific window logic. It binds to `MainViewModel`, which delegates overlay actions through `IOverlayWindowService`.

## Overlay Lifecycle

`OverlayWindowService` lazily creates one `LyricsOverlayWindow`, reuses it after hide/show cycles, and permanently closes it only during application shutdown. Overlay close gestures hide the window so the main application can keep running.

The service also applies persisted layout settings, validates restored positions against the Windows virtual desktop, saves stable size and position updates, and coordinates click-through and topmost behavior.

## Playback And Lyrics Flow

`SpotifyMediaSessionService` listens to Windows media sessions and selects Spotify Desktop sessions. Track, playback, and timeline changes flow to:

- `MainViewModel` for control-window status
- `LyricsLookupService` for track-based lyric lookup
- `LyricsSynchronizationService` for current-line selection

The same media-session service also exposes transport controls for previous track, play/pause, and next track. The overlay view model binds those commands into the compact player header without automating Spotify's UI.

`LyricsLookupService` checks `LyricsCacheService` before contacting LRCLIB. Synchronized LRC results are parsed by `LrcParser`; `SynchronizedLyricSelector` chooses previous/current/next lines using playback position and the user offset.

## Local Data

Settings are stored under:

```text
%LocalAppData%\SpotifyLyricsOverlay\settings.json
```

Lyrics cache files are stored under:

```text
%LocalAppData%\SpotifyLyricsOverlay\cache
```

Neither location is part of the repository or publish output.
