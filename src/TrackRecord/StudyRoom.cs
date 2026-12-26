using TrackRecord.Interface;
using TrackRecord.Media;
using TrackRecord.Placement;
using TrackRecord.Platform;
using TrackRecord.Rendering;
using TrackRecord.Settings;
using TrackRecord.Study;

namespace TrackRecord;

/// <summary>What the study room needs from the rest of the app.</summary>
internal interface IStudyHost
{
    AppSettings Settings { get; }

    /// <summary>Whether the user wants to see the window right now.</summary>
    bool IsVisible { get; }

    /// <param name="back">Where the way back leads.</param>
    void OpenOptions(Action back);

    void ShowOverlay();

    /// <summary>Called when lyrics should appear or disappear, or the window should make place for a page.</summary>
    void StudyChanged();
}

/// <summary>
/// Runs sessions and breaks: starts them from the desk, shows them in the overlay, keeps them in the study book and
/// opens the page at the end. It sleeps until the next minute, and the music is never touched.
/// </summary>
internal sealed class StudyRoom : IDeskHost, IBookHost, IShareHost, IDisposable
{
    /// <summary>Someone who is typing should not have a page open in the middle of a word.</summary>
    private static readonly TimeSpan TypingPause = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan TimeBeforeTidying = TimeSpan.FromSeconds(4);

    /// <summary>A menu longer than this does not fit on a small screen.</summary>
    private const int MostSongsInMenu = 24;

    /// <summary>What a crash may cost at most. New songs are saved at once, but a mix can last for hours.</summary>
    private static readonly TimeSpan LongestUnsaved = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan LongestTyping = TimeSpan.FromSeconds(30);

    private readonly StudyStore _store;
    private readonly StudyTimer _timer;
    private readonly Lately _lately;
    private readonly TimeProvider _time;
    private readonly GraphicsDevice _device;
    private readonly TextEngine _text;
    private readonly Motion _motion;
    private readonly OverlayWindow _overlay;
    private readonly TrayIcon _tray;
    private readonly PlaybackClock _clock;
    private readonly IStudyHost _host;
    private readonly Alarm _alarm;
    private readonly Alarm _pageAlarm;
    private readonly Alarm _tidyAlarm;

    private DeskWindow? _desk;
    private BookWindow? _book;
    private ShareWindow? _share;
    private PageWindow? _page;
    private long _deskClosed;
    private PixelBox? _deskLeft;
    private PixelBox? _bookLeft;
    private PixelBox? _shareLeft;
    private BookView? _view;
    private Action? _afterShare;
    private Action? _afterPage;

    /// <summary>The session on the page, as it was before the user began to change it.</summary>
    private StudySession? _unchanged;

    /// <summary>Set while the player shows an advert, which is no song and leaves no tab.</summary>
    private bool _isAdvert;
    private (string Title, string Artist) _lastSong = (string.Empty, string.Empty);
    private bool _isPausedByUser;
    private DateTimeOffset _finished;
    private string? _finishedLine;
    private StudyPhase _shown;
    private double _hue;
    private double _chroma;
    private int _savedTabs;
    private TimeSpan _savedTime;

    public StudyRoom(
        string folder,
        TimeProvider time,
        GraphicsDevice device,
        TextEngine text,
        Motion motion,
        OverlayWindow overlay,
        TrayIcon tray,
        PlaybackClock clock,
        IStudyHost host
    )
    {
        _store = new StudyStore(folder, time);
        _timer = new StudyTimer(time);
        _lately = new Lately(time);
        _time = time;
        _device = device;
        _text = text;
        _motion = motion;
        _overlay = overlay;
        _tray = tray;
        _clock = clock;
        _host = host;
        _alarm = new Alarm(Refresh);
        _pageAlarm = new Alarm(OpenPageWhenCalm);
        _tidyAlarm = new Alarm(Tidy);
    }

    public StudyBook Book => _store.Book;

    /// <summary>Where the second copy goes. Two PCs may share their Documents, so the name of this one is part of it.</summary>
    private static string DocumentsCopy =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Track Record",
            $"Study book {Environment.MachineName}.json"
        );

    public void BringBackSongs() => _store.Change(Book with { LeftOut = [] });

    public bool SaveCopy(string path) => _store.SaveCopy(path);

    public int? BringBack(string path) => _store.BringBack(path);

    /// <param name="isOn">Whether a copy goes to Documents after every session.</param>
    /// <param name="isNew">Whether the user has just asked for it.</param>
    /// <returns>Whether it works from now on.</returns>
    public bool CopyToDocuments(bool isOn, bool isNew)
    {
        if (isOn && isNew)
        {
            return _store.StartCopying(DocumentsCopy);
        }

        _store.CopyTo = isOn ? DocumentsCopy : null;
        return true;
    }

    public Palette Palette => _overlay.PanelPalette;

    public bool Sound
    {
        get => Book.Sound;
        set => _store.Change(Book with { Sound = value });
    }

    public bool HasShortcuts => _host.Settings.Shortcuts;

    /// <summary>While working, and while a question or a page is on screen, there are no lyrics.</summary>
    public bool HidesLyrics => _timer.Phase is not (StudyPhase.Off or StudyPhase.Break);

    /// <summary>The page takes the place of the overlay.</summary>
    public bool HasPage => _page is not null;

    public bool IsStudying => _timer.IsStudying;

    /// <summary>From the start of a session until the user leaves it, breaks included.</summary>
    public bool IsRunning => _timer.Phase != StudyPhase.Off;

    /// <summary>The app has never been used for studying, so it should introduce itself.</summary>
    public bool IsNew => _store.IsNew;

    public bool HasDesk => _desk is not null;

    /// <summary>The break is over and the user has not said what comes next.</summary>
    public bool AsksToStart => _timer.Phase == StudyPhase.BreakOver;

    public bool IsPaused => _timer.Phase == StudyPhase.Paused;

    public void Dispose()
    {
        // Quitting ends the session like finishing does: what was done is kept.
        KeepRunning();
        _alarm.Stop();
        _pageAlarm.Stop();
        ClosePanels();
        _tidyAlarm.Stop();
        _page?.Dispose();
    }

    public void Hear(Track? track)
    {
        // Half a minute of advertising belongs to the song before it.
        _isAdvert = track is { IsAdvert: true };
        if (!_isAdvert)
        {
            _lastSong = (track?.Title ?? string.Empty, track?.Artist ?? string.Empty);
        }

        var isPlaying = track is not null && _clock.IsPlaying;
        _timer.Hear(_lastSong.Title, _lastSong.Artist, isPlaying);
        _lately.Hear(_lastSong.Title, _lastSong.Artist, isPlaying);
        Refresh();
    }

    public void SetCover(CoverImage? cover)
    {
        if (_isAdvert)
        {
            return;
        }

        (_hue, _chroma) = Palette.ColourOf(cover);
        KeepCover();
    }

    /// <summary>The next song has the same cover as the one before.</summary>
    public void KeepCover()
    {
        if (_isAdvert)
        {
            return;
        }

        _timer.Colour(_hue, _chroma);
        _lately.Colour(_hue, _chroma);
        _desk?.Refresh();
        _book?.Refresh();
        _share?.Refresh();
        if (_timer.IsStudying)
        {
            Refresh();
        }
    }

    public void OnCommand(Command command)
    {
        switch (command)
        {
            case Command.Study:
                OpenDesk();
                break;
            case Command.Pause:
                PauseOrContinue();
                break;
            case Command.Finish:
                Finish();
                break;
            case Command.StartAgain:
                Start();
                break;
            case Command.NotNow:
                Leave();
                break;
        }
    }

    /// <summary>One shortcut for everything: starts, pauses and continues.</summary>
    public void Toggle()
    {
        if (_timer.IsStudying)
        {
            PauseOrContinue();
        }
        else
        {
            Start();
        }
    }

    public void Start()
    {
        // The desk can be opened during a session, and starting another one must not cost the first.
        KeepRunning();
        ClosePage();
        ClosePanels();
        _savedTabs = 0;
        _savedTime = default;
        _timer.Start(Book.Chosen, Book.FocusMinutes > 0 ? TimeSpan.FromMinutes(Book.FocusMinutes) : null);
        Refresh();
    }

    public void PauseOrContinue()
    {
        if (IsPaused)
        {
            _timer.Resume();
        }
        else
        {
            _isPausedByUser = true;
            _timer.Pause();
        }

        SaveProgress();
        Refresh();
    }

    public void Finish()
    {
        _timer.Finish();
        Refresh();
    }

    public void OpenDesk()
    {
        if (_desk is not null)
        {
            _desk.Close();
            return;
        }

        // Clicking the button while the desk is open closes it first, so this click means "close".
        if (_deskClosed != 0 && _time.GetElapsedTime(_deskClosed) < TimeSpan.FromMilliseconds(250))
        {
            return;
        }

        ShowDesk();
    }

    /// <summary>The desk as the place a way back leads to, whatever is open.</summary>
    private void ShowDesk()
    {
        if (_desk is not null)
        {
            return;
        }

        _store.CatchUp();
        if (_store.IsNew)
        {
            _store.Change(Book);
        }

        _book?.Close();
        _share?.Close();
        _desk = new DeskWindow(_device, _text, _motion, this, new PanelPlace(_overlay.PixelBounds, [], _deskLeft));
        _desk.Closed += () =>
        {
            _deskLeft = _desk.Left;
            _desk = null;
            TidySoon();
            _deskClosed = _time.GetTimestamp();
        };
    }

    void IDeskHost.Change(StudyBook book) => _store.Change(book);

    void IDeskHost.Rename(string subject, string name)
    {
        _store.Change(Book.Rename(subject, name));
        if (
            _timer.Subject.Equals(subject, StringComparison.OrdinalIgnoreCase)
            && Book.Subjects.All(known => !known.Name.Equals(subject, StringComparison.Ordinal))
        )
        {
            _timer.Rename(StudyBook.Clean(name));
            SaveProgress();
            ShowFace();
        }
    }

    void IDeskHost.OpenOptions()
    {
        _desk?.Close();
        _host.OpenOptions(ShowDesk);
    }

    public string? Trouble => _store.Trouble;

    void IDeskHost.OpenSession(StudySession session) => OpenSession(session, ShowDesk);

    void IBookHost.OpenSession(StudySession session) => OpenSession(session, ShowBook);

    void IDeskHost.OpenBook(string? subject, Period? period)
    {
        _view = BookWindow.ViewOf(Book, subject, period);
        ShowBook();
    }

    StudySession? IDeskHost.AddPast(int minutes)
    {
        if (_timer.IsStudying)
        {
            return null;
        }

        var length = TimeSpan.FromMinutes(minutes);
        var session = new StudySession
        {
            Started = _time.GetLocalNow() - length,
            Subject = Book.Chosen,
            IsAdded = true,
            Tabs = [.. _lately.Take(length).Select(static tab => tab with { Seconds = Math.Round(tab.Seconds, 1) })],
        };
        _store.Change(Book.With(session));
        _lately.Forget();
        return session;
    }

    void IDeskHost.TakeBack(StudySession added)
    {
        _store.Change(Book.Without(added));
        _lately.Remember();
    }

    /// <summary>The semester is over. A book with some hours in it deserves a last look.</summary>
    void IDeskHost.PutAway(string subject)
    {
        _store.Change(Book.PutAway(subject));
        var whole = Recap.Of(Book, new Period(Stretch.All, default), subject);
        if (whole.Total.TotalHours >= 5)
        {
            Share(CardsOf(whole), ShowDesk);
        }
    }

    BookView IBookHost.View
    {
        get => _view ??= BookWindow.ViewOf(Book, null);
        set => _view = value;
    }

    void IBookHost.Change(StudyBook book) => _store.Change(book);

    void IBookHost.Share(Recap recap) => Share(CardsOf(recap), ShowBook);

    void IBookHost.CloseBook()
    {
        _book?.Close();
        ShowDesk();
    }

    string IShareHost.Family => _text.FamilyFor(_host.Settings.Typeface);

    public Backdrop Backdrop { get; set; }

    void IShareHost.CloseShare()
    {
        var back = _afterShare;
        _share?.Close();
        back?.Invoke();
    }

    private void ShowBook()
    {
        _desk?.Close();
        _share?.Close();
        _book?.Close();
        _book = new BookWindow(_device, _text, _motion, this, new PanelPlace(_overlay.PixelBounds, [], _bookLeft));
        _book.Closed += () =>
        {
            _bookLeft = _book.Left;
            _book = null;
            TidySoon();
        };
    }

    private static IReadOnlyList<ShareCard> CardsOf(Recap recap) =>
        ShareCard.OfArtist(recap) is { } artist ? [ShareCard.Of(recap), artist] : [ShareCard.Of(recap)];

    /// <param name="cards">What can be shown.</param>
    /// <param name="back">Where the way back leads, or null if what was there before is still open.</param>
    private void Share(IReadOnlyList<ShareCard> cards, Action? back)
    {
        ClosePanels();
        _afterShare = back;
        _share = new ShareWindow(
            _device,
            _text,
            _motion,
            this,
            new PanelPlace(_page?.PixelBounds ?? _overlay.PixelBounds, [], _shareLeft),
            cards
        );
        _share.Closed += () =>
        {
            _shareLeft = _share.Left;
            _share = null;
            TidySoon();
        };
    }

    private void ClosePanels()
    {
        _desk?.Close();
        _book?.Close();
        _share?.Close();
    }

    private void OpenSession(StudySession session, Action back)
    {
        ClosePage();
        ClosePanels();
        _afterPage = back;
        _unchanged = session;
        ShowPage(session, isNew: false);
    }

    /// <summary>Looks at the clock, shows what changed and sleeps until the next change.</summary>
    public void Refresh()
    {
        _timer.Check(_clock is { IsPlaying: true } && _clock.Duration > TimeSpan.Zero ? _clock.Duration - _clock.Position : TimeSpan.Zero);
        var before = _shown;
        _shown = _timer.Phase;
        ShowFace();
        _tray.Describe(Describe());
        if (_timer.IsStudying && (_timer.Tabs.Count != _savedTabs || _timer.Elapsed - _savedTime > LongestUnsaved))
        {
            SaveProgress();
        }

        if (before != _shown)
        {
            switch (_shown)
            {
                case StudyPhase.Done:
                    OnDone(before);
                    break;
                case StudyPhase.BreakOver:
                    OnBreakOver();
                    break;
                case StudyPhase.Paused when !_isPausedByUser:
                    // Only sleep does this. Whoever goes on working would otherwise lose the time without a word.
                    _tray.Notify("Your session is waiting", "It stopped while the PC was asleep. Click here to go on.", GoOn);
                    break;
            }

            _isPausedByUser = false;

            _host.StudyChanged();
        }

        if (_timer.NextChange is { } wait)
        {
            // A moment later than asked, so the minute has certainly passed.
            _alarm.Set(wait + TimeSpan.FromMilliseconds(20));
        }
        else
        {
            _alarm.Stop();
        }
    }

    private void ShowFace() => _overlay.SetStudy(_timer.Phase == StudyPhase.Off ? null : StudyFace.Of(_timer, Book));

    private string Describe()
    {
        var face = StudyFace.Of(_timer, Book);
        return _timer.Phase switch
        {
            StudyPhase.Focus => $"Track Record, {face.Number} {face.LongUnit}",
            StudyPhase.LastSong => "Track Record, last song",
            StudyPhase.Paused => "Track Record, session paused",
            StudyPhase.Break => $"Track Record, break for {face.Number} min",
            _ => "Track Record",
        };
    }

    /// <summary>Saves what was done so far, for when Windows is about to end the app.</summary>
    public void SaveProgress()
    {
        if (!_timer.IsStudying)
        {
            return;
        }

        _savedTabs = _timer.Tabs.Count;
        _savedTime = _timer.Elapsed;
        _store.SaveRunning(_timer.Session);
    }

    private void KeepRunning()
    {
        if (_timer.IsStudying)
        {
            _timer.Finish();
            _finishedLine = PageLine.Of(Book, _timer.Session);
            _store.Keep(Finished);
        }
    }

    private void GoOn()
    {
        _host.ShowOverlay();
        if (IsPaused)
        {
            PauseOrContinue();
        }
    }

    private void OnDone(StudyPhase before)
    {
        _finishedLine = PageLine.Of(Book, _timer.Session);
        _store.Keep(Finished);
        if (_timer.Elapsed < StudyTimer.ShortestSession)
        {
            // A misclick deserves no ceremony.
            _timer.Leave();
            _shown = StudyPhase.Off;
            ShowFace();
            return;
        }

        _lately.Forget();

        // Only a clock that ran out needs to call for attention. Whoever pressed Finish is already looking.
        var ranOut = before == StudyPhase.LastSong || (_timer.Goal is { } goal && _timer.Elapsed >= goal);
        if (ranOut && Book.Sound)
        {
            Chime.Play();
        }

        _finished = _time.GetUtcNow();
        if (_host.IsVisible)
        {
            _pageAlarm.Set(TimeSpan.Zero);
            return;
        }

        var session = _timer.Session;
        _tray.Notify(
            $"{session.Minutes} minutes{(session.Subject.Length > 0 ? " of " + session.Subject : string.Empty)} done",
            "Click here to see your songs and take a break.",
            _host.ShowOverlay
        );
    }

    /// <summary>The session that has just ended, with the sentence that belongs to it.</summary>
    private StudySession Finished => _timer.Session with { Line = _finishedLine };

    /// <summary>The window came back after being hidden. A session may have ended in the meantime.</summary>
    public void OnShown() => OpenPageWhenCalm();

    private void OnBreakOver()
    {
        if (Book.Sound)
        {
            Chime.Play();
        }

        if (!_host.IsVisible)
        {
            _tray.Notify("Your break is over", "Ready when you are. Click here to go on.", _host.ShowOverlay);
        }
    }

    private void OpenPageWhenCalm()
    {
        if (_timer.Phase != StudyPhase.Done || _page is not null || !_host.IsVisible)
        {
            return;
        }

        if (WindowsSettings.IdleTime < TypingPause && _time.GetUtcNow() - _finished < LongestTyping && !_overlay.IsUnderPointer)
        {
            _pageAlarm.Set(TimeSpan.FromSeconds(1));
            return;
        }

        _afterPage = null;
        _unchanged = Finished;
        ShowPage(Finished, isNew: true);
        _host.StudyChanged();
    }

    /// <summary>An earlier part of the session that runs now. The clock still writes on it, so nothing can be put right yet.</summary>
    private bool IsGoingOn(StudySession session) => _timer.IsStudying && session.Started == _timer.Started;

    private bool IsFinished(StudySession session) => _timer.Phase == StudyPhase.Done && session.Started == _timer.Started;

    /// <param name="session">The session to show.</param>
    /// <param name="isNew">Whether it has just ended, so the page opens out of the overlay.</param>
    private void ShowPage(StudySession session, bool isNew)
    {
        IReadOnlyList<PageAction> actions =
            IsFinished(session)
                ?
                [
                    new($"Take a {Book.BreakMinutes}-minute break", TakeBreak, IsMain: true),
                    new("Keep going", KeepGoing),
                    new("Share", () => ShareSession(session)),
                    new("Edit", () => OpenPageMenu(session, null)),
                    new("Done", CloseAndLeave),
                ]
            : IsGoingOn(session) ? [new("Share", () => ShareSession(session)), new("Back", LeavePage)]
            : [new("Share", () => ShareSession(session)), new("Edit", () => OpenPageMenu(session, null)), new("Back", LeavePage)];
        var note = IsFinished(session)
            ? session.Line ?? Book.NoteOn(session)
            : SessionPage.DateOf(session, withTime: true)
                + (
                    session.Line is { } line ? "\n" + line
                    : session.IsAdded ? "\nAdded afterwards."
                    : string.Empty
                );
        _page = new PageWindow(
            _device,
            _text,
            _motion,
            session,
            _host.Settings.Theme,
            _text.FamilyFor(_host.Settings.Typeface),
            _overlay.PixelBounds,
            note,
            PageLine.MarkOf(Book, session),
            isNew,
            actions,
            tab => OpenPageMenu(session, tab)
        );
        _host.StudyChanged();
    }

    private void ShareSession(StudySession session)
    {
        session = Book.Sessions.FirstOrDefault(kept => kept.Started == session.Started) ?? session;

        // Several sessions on one day say more together than the last of them alone.
        var day = Recap.Of(Book, new Period(Stretch.Day, session.Day));
        Share(day.Sessions.Count > 1 ? [ShareCard.Of(session, Book), ShareCard.Of(day)] : [ShareCard.Of(session, Book)], null);
    }

    /// <summary>Everything that can be put right on a session. Nothing here needs a screen of its own.</summary>
    private void OpenPageMenu(StudySession session, StudyTab? tab)
    {
        if (_page is null || IsGoingOn(session))
        {
            return;
        }

        // Its subject may have got another name on the desk since the page was opened.
        session = Book.Sessions.FirstOrDefault(kept => kept.Started == session.Started) ?? session;
        var entries = new List<MenuEntry>();
        if (tab is { IsQuiet: false })
        {
            entries.Add(new($"Take \u201C{TitleOf(tab)}\u201D off this page", () => TakeOff(tab)));
        }
        else if (
            session
                .Tabs.Where(static song => !song.IsQuiet)
                .DistinctBy(static song => (song.Title, song.Artist))
                .Take(MostSongsInMenu)
                .ToList() is
            { Count: > 0 } songs
        )
        {
            entries.Add(new("Take a song off", Children: [.. songs.Select(song => new MenuEntry(TitleOf(song), () => TakeOff(song)))]));
        }

        entries.Add(
            new(
                "Move to",
                Children:
                [
                    .. Book.OnDesk.Select(subject => Move(PopupMenu.Plain(subject.Name), subject.Name)),
                    Move("Anything", string.Empty),
                ]
            )
        );
        int[] steps = [5, 15, 30, 60, 120];
        var shorter = steps.Where(minutes => session.Length - TimeSpan.FromMinutes(minutes) >= StudyTimer.ShortestSession).ToList();
        if (shorter.Count > 0)
        {
            entries.Add(
                new(
                    "Take time off the end",
                    Children:
                    [
                        .. shorter.Select(minutes => new MenuEntry($"{minutes} min", () =>
                            Correct(session with { Tabs = StudyEdits.Shorten(session.Tabs, TimeSpan.FromMinutes(minutes)) })
                        )),
                    ]
                )
            );
        }

        if (
            _unchanged is { } unchanged
            && unchanged.Started == session.Started
            && (unchanged.Subject != session.Subject || !unchanged.Tabs.SequenceEqual(session.Tabs))
        )
        {
            entries.Add(new("Undo the changes", () => Correct(unchanged)));
        }

        entries.Add(MenuEntry.Separator);
        entries.Add(new("Delete", Children: [new($"Delete this session of {session.Minutes} min", () => Delete(session))]));
        PopupMenu.Show(_page.Handle, entries);

        void TakeOff(StudyTab song) => Correct(session with { Tabs = StudyEdits.TakeOff(session.Tabs, song) });

        static string TitleOf(StudyTab song) =>
            PopupMenu.Plain(song.Title.Length > 40 ? song.Title[..40].TrimEnd() + "\u2026" : song.Title);

        MenuEntry Move(string label, string subject) =>
            new(
                label,
                () => Correct(session with { Subject = subject }),
                session.Subject.Equals(subject, StringComparison.OrdinalIgnoreCase)
            );
    }

    /// <summary>Shows and keeps the session the way the user put it right.</summary>
    private void Correct(StudySession session)
    {
        // What the sentence said may not be true any more. "25 hours of Statistics" is not, once it was Art.
        var line = PageLine.Of(Book.Without(session), session);
        session = session with { Line = session.Line is null ? null : line };
        if (IsFinished(session))
        {
            // Going on with it later has to go on from here.
            _finishedLine = session.Line;
            _timer.Rename(session.Subject);
            _timer.Correct(_ => session.Tabs);
        }

        _share?.Close();
        _store.Change(Book.Replace(session));
        ClosePage();
        ShowPage(session, isNew: false);
    }

    private void Delete(StudySession session)
    {
        var isFinished = IsFinished(session);
        _store.Change(Book.Without(session));
        _share?.Close();
        if (isFinished)
        {
            CloseAndLeave();
        }
        else
        {
            LeavePage();
        }
    }

    private void TakeBreak()
    {
        ClosePage();
        _share?.Close();
        _timer.StartBreak(TimeSpan.FromMinutes(Book.BreakMinutes));
        Refresh();
    }

    private void KeepGoing()
    {
        ClosePage();
        _share?.Close();
        _timer.KeepGoing();
        Refresh();
    }

    private void CloseAndLeave()
    {
        ClosePage();
        _share?.Close();
        if (!_timer.IsStudying)
        {
            Leave();
        }
    }

    /// <summary>An old page was opened from the desk or the book. A session that ended in the meantime comes first, though.</summary>
    private void LeavePage()
    {
        var back = _afterPage;
        ClosePage();
        _share?.Close();
        _host.StudyChanged();
        OpenPageWhenCalm();
        if (_page is null)
        {
            back?.Invoke();
        }
    }

    public void SetPageVisible(bool isVisible) => _page?.SetVisible(isVisible);

    /// <summary>The user does not want another session after the break.</summary>
    public void Leave()
    {
        _timer.Leave();
        Refresh();
        _host.StudyChanged();
    }

    private void ClosePage()
    {
        _pageAlarm.Stop();
        if (_page is not null)
        {
            _page.Dispose();
            _page = null;
            TidySoon();
        }
    }

    /// <summary>
    /// Panels are open for seconds and the small window for hours. What the panels needed goes back to Windows once
    /// the last of them has been closed for a moment.
    /// </summary>
    public void TidySoon() => _tidyAlarm.Set(TimeBeforeTidying);

    private void Tidy()
    {
        if (_desk is not null || _book is not null || _share is not null || _page is not null)
        {
            return;
        }

        _device.Tidy();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }
}
