# SpotifyLyricsOverlay

SpotifyLyricsOverlay is an independent Windows companion application designed to display synchronized lyrics in an always-on-top overlay while Spotify Desktop is playing.

## Current Development Status

The current version only contains the application foundation. It provides a buildable Windows-only WPF shell, a main window, and a minimal view model structure for future development. Spotify detection, lyrics retrieval, synchronization, global shortcuts, system-tray behavior, and the final overlay are not implemented yet.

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
├── src/
│   └── SpotifyLyricsOverlay.App/
│       ├── ViewModels/
│       │   └── MainViewModel.cs
│       ├── Views/
│       │   ├── MainWindow.xaml
│       │   └── MainWindow.xaml.cs
│       ├── App.xaml
│       ├── App.xaml.cs
│       └── SpotifyLyricsOverlay.App.csproj
├── SpotifyLyricsOverlay.sln
├── .editorconfig
├── .gitignore
└── README.md
```

The `Models`, `Services`, and `Helpers` folders are reserved for future stages and will be added when they contain real source files.

## Spotify Affiliation

SpotifyLyricsOverlay is not affiliated with, endorsed by, or sponsored by Spotify AB.
