# Privacy

SpotifyLyricsOverlay is designed as a local Windows companion app and does not require Spotify account credentials.

## Local Playback Metadata

Playback metadata is read locally from Windows media sessions through `Windows.Media.Control`. The app does not modify, inject into, scrape, automate, or patch Spotify Desktop's internal interface.

## Lyrics Queries

When lyrics are needed, the app sends track metadata such as title, artist, album, and duration to the configured lyrics provider, currently LRCLIB.

## Local Storage

Settings are stored locally under:

```text
%LocalAppData%\SpotifyLyricsOverlay\settings.json
```

Cached lyrics are stored locally under:

```text
%LocalAppData%\SpotifyLyricsOverlay\cache
```

## Analytics

The app does not include telemetry, analytics, tracking, advertising, or crash-report upload functionality.

## Credentials

The app does not require Spotify OAuth, Spotify developer credentials, API keys, tokens, or passwords for the current release.
