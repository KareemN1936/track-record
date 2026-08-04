# SpotifyLyricsOverlay

SpotifyLyricsOverlay is an independent Windows companion application designed to display synchronized lyrics in an always-on-top overlay while Spotify Desktop is playing.

## Current Development Status

The current version contains the application foundation and a functional placeholder overlay. It provides a main control window, a reusable always-on-top lyrics overlay, overlay dragging, bottom-right resizing, adjustable opacity, adjustable current lyric font size, persistent overlay position, persistent overlay size, persistent appearance settings, safe fallback for invalid settings, and a reset-layout control. Spotify detection, real lyrics, playback synchronization, global shortcuts, system-tray behavior, and the final polished overlay are not implemented yet.

Settings are stored for the current Windows user under the local application-data folder:

```text
%LocalAppData%\SpotifyLyricsOverlay\settings.json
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

## Prerequisites

- Windows 10 version 2004 or later.
- .NET 10 SDK with Windows Desktop runtime support.
- Visual Studio or another editor that supports SDK-style .NET projects and .NET 10.

## Build Instructions

```powershell
dotnet restore
dotnet build SpotifyLyricsOverlay.sln --configuration Debug
```

## Run Instructions

```powershell
dotnet run --project src/SpotifyLyricsOverlay.App/SpotifyLyricsOverlay.App.csproj
```

## Current Project Structure

```text
SpotifyLyricsOverlay/
|-- src/
|   `-- SpotifyLyricsOverlay.App/
|       |-- Helpers/
|       |   `-- RelayCommand.cs
|       |-- Models/
|       |   `-- AppSettings.cs
|       |-- Services/
|       |   |-- IOverlayWindowService.cs
|       |   |-- ISettingsService.cs
|       |   |-- JsonSettingsService.cs
|       |   `-- OverlayWindowService.cs
|       |-- ViewModels/
|       |   |-- LyricsOverlayViewModel.cs
|       |   |-- MainViewModel.cs
|       |   `-- OverlaySettingsViewModel.cs
|       |-- Views/
|       |   |-- LyricsOverlayWindow.xaml
|       |   |-- LyricsOverlayWindow.xaml.cs
|       |   |-- MainWindow.xaml
|       |   `-- MainWindow.xaml.cs
|       |-- App.xaml
|       |-- App.xaml.cs
|       `-- SpotifyLyricsOverlay.App.csproj
|-- SpotifyLyricsOverlay.sln
|-- .editorconfig
|-- .gitignore
`-- README.md
```

## Spotify Affiliation

SpotifyLyricsOverlay is not affiliated with, endorsed by, or sponsored by Spotify AB.
