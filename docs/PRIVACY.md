# Privacy

Track Record has no account, analytics, advertising or automatic crash reporting.

## What leaves your PC

When a new song plays in Spotify and its lyrics are not saved yet, its title, artist, album and length are sent to [LRCLIB](https://lrclib.net) over HTTPS. As with any website, LRCLIB also sees your IP address. The request names the app and its version, not you. What you hear in a browser or another player is never sent, unless you switch on **Lyrics for any music app**. Adverts, podcasts and recordings over 20 minutes are not sent.

## What stays on your PC

Your study sessions are never sent anywhere. In `%LocalAppData%\Track Record`:

| File | Contents |
| --- | --- |
| `settings.json` | Your options and where the window sits |
| `pages.json` | Your subjects and finished sessions: when each began, and the title, artist, colour and time of every song in it |
| `desk.json` | Your subjects and what you chose last: the book, the minutes, the sound |
| `copies\` | `pages.json` as it was on the last seven days you used it |
| `session.json` | The session that is running, so that a crash does not lose it. Gone when the session ends |
| `songs.json` | Timing corrections, lyrics choices and how far you have learned a song, under scrambled song ids |
| `lyrics\` | Lyrics of up to 200 recent songs, under scrambled ids, for 30 days. Files you dropped on the window stay until you clear them |
| `last-crash.txt` | Only after a crash: a technical note, never sent |

**Options → Lyrics → Clear saved lyrics** empties the lyrics folder. Deleting the whole folder removes everything. If you switched on "Start with Windows", switch it off before deleting the app.

If something else holds `pages.json`, everything waits in `pages.waiting.json` next to it until it is free. A file that cannot be read is kept as `.damaged`.

**Outside that folder** Track Record only writes when you ask for it:

- **Options → Backup → Also keep one in Documents** puts a copy in `Documents\Track Record` after every session. If Windows backs up your Documents to OneDrive, the copy goes there too.
- **Share → Save** puts a picture in `Pictures\Track Record`.
- **Share → Send to…** and dragging a picture out put it in the temporary folder of Windows, because the other app has to read it from somewhere. The next start of Track Record removes it once it is an hour old.

A shared picture shows the time, the date, the subject and the song titles, but no covers. You see it before it goes anywhere, and what you hide is left out of the file name and the text as well.

The songs of the last three hours are kept in memory, so that time you forgot to start can still have its songs. They are never written down unless you add that time. Covers are kept in memory only.

## Looking at the screen

"Find a clear spot" and the optional "Move out of the way by itself" need to know where your screen is empty. Track Record takes one picture, reduces it in memory to a coarse map of "something here, nothing there", and wipes it at once. It is never saved, sent or read for its content. The hotkey looks once. The automatic option looks again after you switch or move a window, drop the overlay, or change what is on screen, at most every couple of seconds and only while you use the PC. If you use neither, it never looks.
