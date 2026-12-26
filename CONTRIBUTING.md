# Contributing

Found a bug? [Open an issue](../../issues) and say what you did, what happened and which version of Windows you use.

Want to change something larger? Open an issue first, so nobody works for nothing. The rules the app keeps are in [Architecture](docs/ARCHITECTURE.md): it stays light, kind, safe and legal.

## Build and test

Needs Windows and the .NET 10 SDK.

```powershell
dotnet tool restore
dotnet build TrackRecord.slnx
dotnet test TrackRecord.slnx
dotnet run --project src/TrackRecord -- --data C:\Temp\track-record
```

`--data <folder>` keeps settings, sessions and lyrics in that folder and runs beside an installed copy. Use it for every manual test, so your own sessions are never touched.

## Before a pull request

- `dotnet csharpier format .` puts the code in shape.
- Debug and Release build without warnings, and all tests pass.
- README and docs say what the app does now.
- No build output, settings, sessions or secrets, and no real lyrics or covers.
