# Architecture

One program, one thread, no framework. Windows are plain Win32, content is painted once with Direct2D, and `Windows.UI.Composition` moves it. The app then sleeps until something changes.

## Where things are

| Folder in `src/TrackRecord` | What it does |
| --- | --- |
| `App.cs` | Connects everything and decides what is on screen |
| `StudyRoom.cs` | Runs sessions and breaks |
| `Study` | The timer, the book of sessions, their storage, what can be said about them (`Recap`, `Soundtrack`, `PageLine`, `ShareCard`) and the measurements of a page. No Windows code, so all of it is tested |
| `Media` | Reads the player through Windows |
| `Lyrics` | Finds, parses, times and saves lyrics |
| `Learning` | Chooses which words to hide, when each returns, and notices a full listen |
| `Interface` | The overlay, the desk, the open book, the finished page, sharing and the options |
| `Rendering` | Colours, text and pictures |
| `Placement` | Monitors, and moving out of the way |
| `Platform` | The Windows plumbing: hotkeys, tray, clipboard, dialogs |
| `Settings` | Options, and safe reading and writing of files |

`tests/TrackRecord.Tests` holds the tests, `site` the landing page and `brand` the logo.

## Light

- No WPF, WinForms or web view.
- Nothing animates endlessly, and nothing polls while idle. Timers run only while something visible needs them.
- A session sleeps until its next minute. Animations are short and end.
- Budget: 0% CPU while paused, under 0.5% of one core while playing.
- Callbacks from Windows go through `CrashReport.Guard`.

## Kind

- Never pause, skip or change the music. Never throw away time someone studied. No streaks, no loss, no nagging.
- Nothing overlaps at any window size, and the window never moves to the middle of the screen by itself. `PlacementTests` checks both.
- In the small window the time and its buttons are at the top, the song and its buttons at the bottom. What gives way to a button stands in the same place, so nothing moves under the pointer.
- Panels never open on top of the overlay, nor on top of what it becomes in another shape (`Placing.Beside`). Every panel shows a way back.
- Panels are light while the user is free, and pages are dark while they work.
- Only objects such as paper, tabs and books have a texture (`Interface/Stationery.cs`). Words and numbers stay flat, because they are there to be read.
- Say only what is true. A song was "heard while studying", never "played most", and no song "helps you focus". Hours can be reached, never lost.
- A hidden subject or song must not come back in another sentence, the file name or the text (`ShareCard.Without`).

## Safe

- `pages.json` is only ever replaced by a complete new file. A file that could not be read is never written over.
- What cannot be saved goes to `pages.waiting.json`, and only then is `session.json` removed.
- Bringing back a copy adds; what is already here wins.
- A study day begins at 04:00 (`StudyDay`). A session belongs to the day it began, in the time zone it began in.

## Legal

- No Spotify API, login, tokens, logo or green. Never modify or automate the Spotify app.
- No real lyrics or covers in the repository, tests, logs or screenshots. Invent them.
- Show covers whole and sharp, with nothing drawn on top. Keep them in memory only.
- LRCLIB: identify the app, send one request at a time, obey `Retry-After`.
- Pictures of the screen stay in memory and are wiped at once.

## The landing page

`site/index.html` is one file: no libraries, no outside requests. Its colours and measures copy the app.
