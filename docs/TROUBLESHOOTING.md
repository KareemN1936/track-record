# Troubleshooting

## Spotify Is Not Detected

- Start Spotify Desktop and begin playback at least once.
- Confirm the official Spotify Desktop app is being used rather than a browser tab.
- Check the main window diagnostics area for media-session startup status.

## Lyrics Are Unavailable

- The track may not exist in LRCLIB.
- The network may be unavailable.
- LRCLIB may be rate-limiting requests.
- Cached lyrics may still be used when available.

## The Overlay Is Missing Or Off Screen

Use `Reset Overlay Layout` from the main control window. Saved off-screen positions are also corrected automatically when the overlay is created.

## Click-Through Is Enabled

Use `Ctrl+Alt+K` to disable click-through mode. The global shortcut remains available even when the overlay is ignoring mouse input.

## Global Shortcuts Do Not Work

Another application may already own the shortcut. The diagnostics area reports whether global shortcut registration succeeded or partially failed.

## Cached Lyrics Need Refreshing

Use `Clear Lyrics Cache` in the main control window. Cache files are stored under:

```text
%LocalAppData%\SpotifyLyricsOverlay\cache
```
