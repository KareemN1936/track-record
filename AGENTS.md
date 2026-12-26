# Agent guide

Track Record is a study timer for Windows that runs on the user's own music. Read [Architecture](docs/ARCHITECTURE.md) before changing code; its rules are not suggestions. *Learn by heart* stays as it is for now.

## Commands

```powershell
dotnet tool restore
dotnet csharpier format .
dotnet build TrackRecord.slnx -c Debug
dotnet test TrackRecord.slnx -c Release
dotnet publish src/TrackRecord -p:PublishProfile=Portable
```

Start the app with `--data <folder>` for every manual test, so nobody's real sessions are touched.

## Git

- Work on feature branches. Nothing goes directly into `main`, and published history is never rewritten.
- Commit only after format, build, tests and `git diff --check` pass.
- Never commit `bin`, `obj`, `artifacts`, settings, sessions, saved lyrics, secrets or credentials.

## Done means

- Debug and Release build with 0 warnings and 0 errors.
- All tests pass.
- What changed was tried in the running app.
- README and docs match what the app does.
