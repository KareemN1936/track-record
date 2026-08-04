# Implementation Plan

## Stage 1 - Baseline And Persistent Overlay Settings

Status: Completed

Notes: Persistent overlay opacity, font size, size, position, safe off-screen restoration, reset layout, and resize handle are implemented and committed. Remaining preference fields are being expanded to support later stages.

## Stage 2 - Spotify Desktop Media-Session Detection

Status: Completed

Notes: Implemented Windows media-session abstraction and Spotify session selection using `Windows.Media.Control`. Runtime verification detected real Spotify Desktop metadata in this environment.

## Stage 3 - Live Playback Metadata

Status: Completed

Notes: Main window displays Spotify connection, track, artist, album, playback status, position, duration, and lyrics status. Overlay shows real track metadata with a neutral lyrics-searching state.

## Stage 4 - Lyrics Provider

Status: Completed

Notes: Implemented LRCLIB provider with exact lookup, normalized fallback, search fallback, long-lived HttpClient, User-Agent, timeout, cancellation, and UI lyric status updates. Live runtime verification loaded synchronized lyrics for the detected Spotify track.

## Stage 5 - LRC Parsing

Status: Completed

Notes: Added robust LRC parser and xUnit coverage for ordering, fractional timestamps, multiple timestamps, offset metadata, duplicates, malformed lines, blank timestamped lines, Unicode, and RTL text.

## Stage 6 - Lyrics Synchronization

Status: Completed

Notes: Added synchronization service using reported Spotify position, local stopwatch progression while playing, user offset, parsed LRC lines, and binary-search line selection. Overlay now displays previous/current/next synchronized lines.

## Stage 7 - Overlay Usability

Status: Completed

Notes: Added pin/always-on-top setting, lock-position setting, click-through mode, synchronization offset control, and native global hotkeys for overlay toggle, click-through toggle, and offset adjustment.

## Stage 8 - System Tray And Lifecycle

Status: Completed

Notes: Added notification-area icon, tray menu actions, close-to-tray behavior, start-minimized setting, pause/resume overlay updates action, and explicit Exit lifecycle path.

## Stage 9 - Cache And Resilience

Status: Completed

Notes: Added hashed local lyrics cache storage under `%LocalAppData%\SpotifyLyricsOverlay\cache`, cache-first lookup, corrupted-entry tolerance, clear-cache UI, and automated cache coverage.

## Stage 10 - Automated Tests

Status: Completed

Notes: Expanded automated coverage for settings loading/saving, malformed settings fallback, numeric clamping, lyrics cache clearing, track metadata normalization, duration matching, LRC parsing, cache behavior, and synchronized lyric selection.

## Stage 11 - UI Polish And Accessibility

Status: Completed

Notes: Added smaller UI copy corrections, scroll-safe main-window layout, tooltips, automation help text, overlay accessibility metadata, and Escape-to-hide keyboard behavior.

## Stage 12 - Diagnostics And Error States

Status: Completed

Notes: Added lightweight diagnostics service, runtime diagnostic display, non-sensitive settings/cache paths, startup/hotkey/media status reporting, clear-cache status reporting, and automated diagnostics service tests.

## Stage 13 - Continuous Integration

Status: Completed

Notes: Added Windows GitHub Actions workflow for .NET 10 restore, Debug build/test, Release build/test, and whitespace checking.

## Stage 14 - Release Publishing

Status: Completed

Notes: Added release metadata and a self-contained Windows x64 folder publish profile that writes to ignored `artifacts/publish/win-x64/` output.

## Stage 15 - Documentation

Status: Completed

Notes: Added architecture, user guide, testing, troubleshooting, and privacy documentation, refreshed README links and project structure, and aligned final documentation with current behavior.
