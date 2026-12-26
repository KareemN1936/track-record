<h1><picture><source media="(prefers-color-scheme: dark)" srcset="brand/logo/track-record-logo-on-dark.svg"><img src="brand/logo/track-record-logo.svg" alt="Track Record" width="380"></picture></h1>

**Every song you study to leaves a mark.**

Track Record is a study timer for Windows that runs on your own music. Start a session, play something, and every song you hear adds a coloured tab to the page. The colour comes from its cover, the length from how long it played. When the time is up, the page opens and shows what your hour sounded like.

![A finished session opening](docs/images/session.gif)

No two sessions look the same, and all of them stay on your desk, in one book per subject.

![The desk with four subjects](docs/images/desk.png)

*The songs, names and artwork in these pictures are invented.*

## What makes it different

- **It never stops your music.** Many study apps silence your player or make you use theirs. This one listens to what you already play.
- **It never cuts off a song.** When the time runs out in the middle of one, you get to hear the end.
- **It never punishes you.** Nothing dies, no streak breaks. Pause it, end early, go over time: what you did counts. So does studying in silence.
- **It costs next to nothing.** See [the numbers](#performance).
- **Free and open source, with no account, no ads and no tracking.** Your sessions stay on your PC.

## Use it

Needs Windows 10 (2004) or later, 64-bit. A session hears any player that shows up in the Windows volume flyout: Spotify, YouTube in a browser, Apple Music and most others.

1. [Download `TrackRecord.exe`](../../releases/latest) and start it. There is nothing to install. The desk opens.
2. Name a subject, choose how long, and press **Start**.
3. Play something. Or don't.

The small window stays at the edge of your screen and counts the minutes.

![Four shapes of the small window during a session](docs/images/window.png)

**In the way?** Click it with the right button and choose **Opacity**, or use the slider under **Options → Look**. The window becomes as faint as you like, and turns solid when you point at it.

To get back to the desk later, point at that window and choose **Study**, click the icon by the clock with the right button, or start `TrackRecord.exe` again.

| During a session | |
| --- | --- |
| **Pause**, or `Ctrl+Alt+F` | Pause and continue. Outside a session it starts one with the last subject |
| **Finish** | Open the page now; what you did counts |
| **–**, or `Ctrl+Alt+L` | Hide the window; the session goes on |
| Drag an edge | Turn the window into a line, a card, a column or a stage |

Focus for 25, 50 or 90 minutes, or choose **∞** and stop when you like. Any other length: turn the mouse wheel over the number. Breaks are 5, 10 or 15 minutes.

**Forgot the timer?** The line below Start adds the time up to now, with the songs you just heard.

## Look back

Books grow. Every hour adds paper, and 5, 10, 25, 50 and 100 hours leave a seal on the cover. Click the large book to open it.

![An open book with a calendar, the hours of a month and the songs heard most](docs/images/book.png)

- On the left, every session is a small piece on its day. An evening that goes on after midnight belongs to the day it began.
- On the right are the hours of a day, a week, a month or all of it, and the songs that were there in most sessions.
- **Edit** on a page moves a session to another subject, takes time off the end, takes a song off or deletes it. What you change can be undone while the page is open.
- When a semester is over, click its book with the right button and choose **Put away**. Nothing in it is lost.

## Show it to someone

![Pictures of a session, a month and an artist](docs/images/share.png)

**Share** on a page or in a book makes a picture. Copy it into a chat, drag it there, or send it through Windows. You see it first, and you can hide the subject or the name of any song. **Copy as text** gives you one line and a row of coloured squares instead.

## Keep it safe

Your sessions are on this PC only. Track Record keeps the last seven days it was used as copies next to them. **Options → Backup** saves everything to one file, brings one back, or keeps a fresh copy in Documents.

## Between sessions it shows lyrics

![Four shapes of the lyrics window](docs/images/lyrics.png)

Outside a session, and during breaks, the same window floats the synced lyrics of what you play in Spotify. For other players, switch on **Options → Lyrics → Lyrics for any music app**. While you study they stay away, because words in your ears are enough.

| Do this | To |
| --- | --- |
| Drag the window or its edges | Move it, change its shape |
| Click a line | Jump to it in the song |
| Scroll | Look ahead or back; it returns by itself |
| `Ctrl` + scroll | Make the words larger or smaller |
| Drop an `.lrc` or `.txt` file on it | Use your own lyrics for this song |
| `Ctrl+Alt+M` | Find a clear spot along the edges of the screen |
| `Ctrl+Alt+K` | Let clicks pass through; it fades under the pointer |
| `Ctrl+Alt+↑` / `↓` | Show this song's lines later or sooner |
| `Ctrl+Alt+H` | Learn this song by heart: some words hide until they are sung |

Everything a shortcut does is also a switch or a button under **Options → Shortcuts**. The desk and the options can be dragged by any empty part.

**Can't click the window, or can't find it?** Start `TrackRecord.exe` again. That brings a hidden window back, and opens the page with the switch if you let clicks pass through.

Wrong lyrics? **Options → Lyrics → Try another** goes through the other versions and remembers your choice. If `Ctrl+Alt` types letters on your keyboard, the shortcuts can be switched off.

## Performance

Measured on a 2018 laptop (Core i5-8265U, Windows 11):

| | Processor | Memory |
| --- | --- | --- |
| Studying | about 0.1% of one core | 30 MB |
| Showing lyrics | about 0.1% of one core | 20 MB |

Memory is the private working set, the figure Task Manager shows. It rises to about 35 MB for a while when a new cover arrives. Opening many books and pages one after the other can take it to 80 MB; a few seconds after the last one closes it is back at 30 MB.

Windows itself moves everything on screen, so the app sleeps from one minute, or one lyric line, to the next.

## Good to know

- It cannot block your phone or your browser. It makes sitting down nicer; it does not lock anything.
- A song counts from 30 seconds on. Shorter ones join the song before.
- If the PC sleeps during a session, the session waits for you, paused.
- Lyrics come from [LRCLIB](https://lrclib.net), a free community library. Some songs are missing or slightly off.
- Exclusive fullscreen games cover every overlay, this one too. Borderless works.
- The tray menu works with screen readers. The windows are drawn by hand and do not yet.
- Windows may warn about an unknown publisher, because the app is not code-signed. Compare the checksum on the release page, or build it yourself.

## Privacy

Sessions never leave your PC. To find lyrics, the title, artist, album and length of a song go to LRCLIB. [Details](docs/PRIVACY.md).

## Build

Needs the .NET 10 SDK.

```powershell
dotnet test TrackRecord.slnx -c Release
dotnet publish src/TrackRecord -p:PublishProfile=Portable
```

The app appears in `artifacts/track-record`. [Architecture](docs/ARCHITECTURE.md) explains how the code is organised, [Contributing](CONTRIBUTING.md) how to help.

## License

[MIT](LICENSE). What the app is built with is listed in [third-party notices](THIRD-PARTY-NOTICES.md).

## Legal

Independent, unofficial project. Not affiliated with, endorsed by or sponsored by Spotify AB. Spotify is a trademark of Spotify AB. Lyrics and cover art belong to their respective owners. Track Record reads what Windows itself reports about the playing song; it does not use the Spotify API and does not change the Spotify app.

If you own rights to something shown through this project and want to reach us, open an issue.
