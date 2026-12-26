namespace TrackRecord.Study;

public enum StudyPhase
{
    /// <summary>Not studying: the app shows lyrics.</summary>
    Off,
    Focus,
    Paused,

    /// <summary>The time is up and the song that is playing may finish.</summary>
    LastSong,

    /// <summary>The session is over and waits for the user to choose what comes next.</summary>
    Done,
    Break,

    /// <summary>The break is over. Work only starts again when the user says so.</summary>
    BreakOver,
}

/// <summary>
/// Runs a study session next to the music. Only counts time and notes which songs were heard; it never stops, skips or
/// changes the music. A session is never lost: ending early keeps what was done.
/// </summary>
public sealed class StudyTimer(TimeProvider time)
{
    /// <summary>A song skipped sooner leaves no tab of its own; its seconds go to the one before.</summary>
    public static readonly TimeSpan ShortestTab = TimeSpan.FromSeconds(30);

    /// <summary>Anything shorter was a misclick rather than studying.</summary>
    public static readonly TimeSpan ShortestSession = TimeSpan.FromMinutes(1);

    /// <summary>The last song may finish unless it goes on for longer than this.</summary>
    public static readonly TimeSpan LongestLastSong = TimeSpan.FromMinutes(6);

    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);

    /// <summary>The app looks at least once a minute, so a longer gap means that the PC was asleep.</summary>
    private static readonly TimeSpan Asleep = TimeSpan.FromMinutes(3);

    private readonly List<StudyTab> _heard = [];
    private StudyTab _song = new();
    private bool _isPlaying;
    private long _since;
    private TimeSpan _songLeft;
    private long _lastSongSince;
    private long _breakStarted;

    public StudyPhase Phase { get; private set; }

    public string Subject { get; private set; } = string.Empty;

    public DateTimeOffset Started { get; private set; }

    /// <summary>Length asked for, or null to count up.</summary>
    public TimeSpan? Goal { get; private set; }

    /// <summary>True while a session exists, running or not.</summary>
    public bool IsStudying => Phase is StudyPhase.Focus or StudyPhase.Paused or StudyPhase.LastSong;

    public TimeSpan Elapsed => TimeSpan.FromSeconds(_heard.Sum(static tab => tab.Seconds)) + Running;

    public TimeSpan BreakLeft
    {
        get
        {
            var left = Phase == StudyPhase.Break ? BreakLength - time.GetElapsedTime(_breakStarted) : TimeSpan.Zero;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    public TimeSpan BreakLength { get; private set; }

    /// <summary>What remains of the goal, or null when counting up.</summary>
    public TimeSpan? Left =>
        Goal - Elapsed is { } left
            ? left > TimeSpan.Zero
                ? left
                : TimeSpan.Zero
            : null;

    /// <summary>
    /// The songs so far. Skipped ones and short silences are folded into their neighbours, except for the song that is on
    /// now: its tab appears at once.
    /// </summary>
    public IReadOnlyList<StudyTab> Tabs => Fold(Heard, keepsLast: IsStudying);

    private IReadOnlyList<StudyTab> Heard => [.. _heard, Current with { Seconds = Running.TotalSeconds }];

    /// <summary>Time until something visible changes, or null if nothing will by itself.</summary>
    public TimeSpan? NextChange
    {
        get
        {
            switch (Phase)
            {
                case StudyPhase.Focus:
                    var left = Goal - Elapsed;
                    var minute = NextMinute(left ?? Elapsed, countsDown: left is not null);
                    return left is { } until && until < minute ? until : minute;
                case StudyPhase.LastSong:
                    return SongLeft < LongestWait ? SongLeft : LongestWait;
                case StudyPhase.Break:
                    return NextMinute(BreakLeft, countsDown: true);
                default:
                    return null;
            }
        }
    }

    private TimeSpan SongLeft => _songLeft - time.GetElapsedTime(_lastSongSince) is var left && left > TimeSpan.Zero ? left : TimeSpan.Zero;

    private TimeSpan SinceLastLook => Phase is StudyPhase.Focus or StudyPhase.LastSong ? time.GetElapsedTime(_since) : TimeSpan.Zero;

    /// <summary>What to add to the list. Nobody studied while the PC slept.</summary>
    private TimeSpan Running => SinceLastLook is var running && running <= Asleep ? running : TimeSpan.Zero;

    private StudyTab Current => _isPlaying ? _song : new StudyTab();

    public void Start(string subject, TimeSpan? goal)
    {
        _heard.Clear();
        Subject = subject;
        Goal = goal > TimeSpan.Zero ? goal : null;
        Started = time.GetLocalNow();
        Run();
    }

    /// <summary>Goes on after the end. Once the goal has been reached, there is only counting up.</summary>
    public void KeepGoing()
    {
        if (Phase == StudyPhase.Done)
        {
            Goal = Elapsed < Goal ? Goal : null;
            Run();
        }
    }

    public void Pause()
    {
        if (Phase is StudyPhase.Focus or StudyPhase.LastSong)
        {
            LeaveOutSleep();
            Note();
            Phase = StudyPhase.Paused;
        }
    }

    public void Resume()
    {
        if (Phase == StudyPhase.Paused)
        {
            Run();
        }
    }

    /// <summary>Takes the song that is on now, whether or not a session is running.</summary>
    public void Hear(string title, string artist, bool isPlaying)
    {
        var song = new StudyTab(title, artist);
        if (song.IsSameSong(_song) && isPlaying == _isPlaying)
        {
            return;
        }

        LeaveOutSleep();
        Note();
        if (!song.IsSameSong(_song))
        {
            _song = song;
        }

        _isPlaying = isPlaying;
        if (Phase == StudyPhase.LastSong)
        {
            Finish();
        }
    }

    /// <summary>The cover, and with it the colour, arrives a moment after the song.</summary>
    public void Colour(double hue, double chroma)
    {
        _song = _song with { Hue = hue, Chroma = chroma };
        for (var i = 0; i < _heard.Count; i++)
        {
            if (!_song.IsQuiet && _heard[i].IsSameSong(_song))
            {
                _heard[i] = _heard[i] with { Hue = hue, Chroma = chroma };
            }
        }
    }

    /// <summary>Notices when a time is up.</summary>
    /// <param name="songLeft">What remains of the song that is playing.</param>
    public void Check(TimeSpan songLeft)
    {
        LeaveOutSleep();
        switch (Phase)
        {
            case StudyPhase.Focus:
                Note();
                if (Goal is { } goal && Elapsed >= goal)
                {
                    if (_isPlaying && songLeft > TimeSpan.FromSeconds(2) && songLeft <= LongestLastSong)
                    {
                        Phase = StudyPhase.LastSong;
                        _songLeft = songLeft;
                        _lastSongSince = time.GetTimestamp();
                    }
                    else
                    {
                        Finish();
                    }
                }

                break;
            case StudyPhase.LastSong when SongLeft <= TimeSpan.Zero:
                Finish();
                break;
            case StudyPhase.LastSong:
                Note();
                break;
            case StudyPhase.Break when BreakLeft <= TimeSpan.Zero:
                Phase = StudyPhase.BreakOver;
                break;
        }
    }

    /// <summary>Ends the session and keeps it, however short it was.</summary>
    public void Finish()
    {
        if (IsStudying)
        {
            LeaveOutSleep();
            Note();
            Phase = StudyPhase.Done;
        }
    }

    /// <summary>The user put something right on the page of the session that has just ended.</summary>
    public void Correct(Func<IReadOnlyList<StudyTab>, IReadOnlyList<StudyTab>> change)
    {
        var corrected = change([.. _heard]);
        _heard.Clear();
        _heard.AddRange(corrected);
    }

    /// <summary>The user gave the subject another name while studying it.</summary>
    public void Rename(string subject) => Subject = subject;

    public void StartBreak(TimeSpan length)
    {
        Phase = StudyPhase.Break;
        BreakLength = length;
        _breakStarted = time.GetTimestamp();
    }

    public void Leave() => Phase = StudyPhase.Off;

    /// <summary>The session as it stands, ready to be saved.</summary>
    public StudySession Session =>
        new()
        {
            Started = Started,
            Subject = Subject,
            Tabs = [.. Fold(Heard).Select(static tab => tab with { Seconds = Math.Round(tab.Seconds, 1) })],
        };

    /// <summary>Joins what belongs together, keeping the total time exactly the same.</summary>
    /// <param name="heard">Every stretch in the order it was heard.</param>
    /// <param name="keepsLast">Gives the last stretch a tab of its own, however short it still is.</param>
    public static IReadOnlyList<StudyTab> Fold(IReadOnlyList<StudyTab> heard, bool keepsLast = false)
    {
        var tabs = new List<StudyTab>();
        var spare = 0.0;
        for (var i = 0; i < heard.Count; i++)
        {
            var tab = heard[i];
            if (tab.Seconds <= 0)
            {
                continue;
            }

            if (tabs.Count > 0 && tabs[^1].IsSameSong(tab))
            {
                tabs[^1] = tabs[^1] with { Seconds = tabs[^1].Seconds + tab.Seconds, Hue = tab.Hue, Chroma = tab.Chroma };
            }
            else if (tab.Seconds < ShortestTab.TotalSeconds && !(keepsLast && i == heard.Count - 1) && !ContinuesLater(heard, i))
            {
                if (tabs.Count > 0)
                {
                    tabs[^1] = tabs[^1] with { Seconds = tabs[^1].Seconds + tab.Seconds };
                }
                else
                {
                    spare += tab.Seconds;
                }
            }
            else
            {
                tabs.Add(tab with { Seconds = tab.Seconds + spare });
                spare = 0;
            }
        }

        if (spare > 0)
        {
            tabs.Add(heard.Last(static tab => tab.Seconds > 0) with { Seconds = spare });
        }

        return tabs;
    }

    /// <summary>A song paused early and then heard on is one song, not two scraps.</summary>
    private static bool ContinuesLater(IReadOnlyList<StudyTab> heard, int index)
    {
        var total = heard[index].Seconds;
        for (var i = index + 1; i < heard.Count; i++)
        {
            if (heard[i].IsSameSong(heard[index]))
            {
                total += heard[i].Seconds;
            }
            else if (heard[i].Seconds >= ShortestTab.TotalSeconds)
            {
                break;
            }
        }

        return total >= ShortestTab.TotalSeconds;
    }

    private static TimeSpan NextMinute(TimeSpan value, bool countsDown)
    {
        var into = TimeSpan.FromTicks(value.Ticks % TimeSpan.TicksPerMinute);
        var wait = countsDown ? into : TimeSpan.FromMinutes(1) - into;
        return wait > TimeSpan.Zero ? wait : TimeSpan.FromMinutes(1);
    }

    private void Run()
    {
        Phase = StudyPhase.Focus;
        _since = time.GetTimestamp();
    }

    /// <summary>
    /// After sleeping, keeps what was done before and waits for the user. Whatever happens first after waking, be it a
    /// song, a click or the clock, asks this before it goes on.
    /// </summary>
    private void LeaveOutSleep()
    {
        if (SinceLastLook > Asleep)
        {
            _since = time.GetTimestamp();
            Phase = StudyPhase.Paused;
        }
    }

    /// <summary>Moves the time since the last look into the list.</summary>
    private void Note()
    {
        if (Phase is not (StudyPhase.Focus or StudyPhase.LastSong))
        {
            return;
        }

        var seconds = Running.TotalSeconds;
        _since = time.GetTimestamp();
        var current = Current;
        if (_heard.Count > 0 && _heard[^1].IsSameSong(current))
        {
            _heard[^1] = _heard[^1] with { Seconds = _heard[^1].Seconds + seconds };
        }
        else if (seconds > 0)
        {
            _heard.Add(current with { Seconds = seconds });
        }
    }
}
