# User Guide

## Running The App

Start Spotify Desktop, play or pause a track, then launch SpotifyLyricsOverlay:

```powershell
dotnet run --project src/SpotifyLyricsOverlay.App/SpotifyLyricsOverlay.App.csproj
```

The main control window shows Spotify connection state, track metadata, playback position, lyric lookup status, overlay settings, diagnostics, and local data paths.

## Overlay Controls

- `Show Lyrics` opens the floating lyrics overlay.
- `Hide Lyrics` hides the overlay without closing the app.
- The overlay `Hide` button also hides the overlay.
- The overlay header shows album artwork when Spotify provides it.
- Use the overlay previous, play/pause, and next buttons to control Spotify when those actions are available.
- Drag the overlay background to move it.
- Drag the bottom-right handle to resize it.
- Press `Esc` while the overlay has focus to hide it.
- Use `Reset Overlay Layout` to restore default size, position, opacity, and font size.

## Appearance And Behavior

- Opacity controls the overlay transparency.
- Current lyric size controls the highlighted lyric line.
- Lyric offset shifts synchronized lines earlier or later relative to Spotify playback.
- Always on top keeps the overlay above ordinary windows.
- Lock position prevents accidental mouse dragging.
- Click-through lets mouse clicks pass to windows underneath the overlay.
- Start minimized hides the control window to the notification area at launch.

## Global Shortcuts

- `Ctrl+Alt+L`: show or hide the overlay.
- `Ctrl+Alt+K`: enable or disable click-through mode.
- `Ctrl+Alt+Up`: increase lyric synchronization offset.
- `Ctrl+Alt+Down`: decrease lyric synchronization offset.

If another application already owns one of these shortcuts, the diagnostics area may report partial shortcut registration.

## Tray Menu

Closing the main control window hides it to the notification area. Use the tray menu to show or hide lyrics, reopen the control window, pause or resume overlay updates, open settings, or exit the application.

Use the tray `Exit` command for a full shutdown.

## Troubleshooting

- If Spotify is not detected, confirm Spotify Desktop is running and media playback has started at least once.
- If lyrics are unavailable, the track may not exist in LRCLIB or the provider may be temporarily unreachable.
- If synchronized lyrics are unavailable, plain lyrics may still appear when LRCLIB provides them.
- If the overlay appears in an awkward position, use `Reset Overlay Layout`.
- If cached lyrics appear stale, use `Clear Lyrics Cache`.

The diagnostics area shows the current settings file and lyrics cache locations for manual inspection.
