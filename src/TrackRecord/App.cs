using System.Diagnostics;
using TrackRecord.Interface;
using TrackRecord.Learning;
using TrackRecord.Lyrics;
using TrackRecord.Media;
using TrackRecord.Placement;
using TrackRecord.Platform;
using TrackRecord.Rendering;
using TrackRecord.Settings;
using TrackRecord.Study;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace TrackRecord;

/// <summary>Connects the player, the lyrics and the overlay, and decides what is on screen at each moment.</summary>
internal sealed class App : IOptionsHost, IStudyHost, IDisposable
{
    /// <summary>Lines start moving slightly early so they arrive with the voice instead of after it.</summary>
    private static readonly TimeSpan Lead = TimeSpan.FromMilliseconds(180);

    /// <summary>How long a new song introduces itself with its cover, unless singing starts sooner.</summary>
    private static readonly TimeSpan Introduction = TimeSpan.FromSeconds(3.4);

    /// <summary>Skipping through a playlist should not ask the lyrics service about every song passed.</summary>
    private static readonly TimeSpan SkipPause = TimeSpan.FromMilliseconds(450);

    private static readonly TimeSpan RetryPause = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan LongestRetryPause = TimeSpan.FromMinutes(20);

    /// <summary>Switching a browser to fullscreen is not reported by Windows, so this option has to look.</summary>
    private static readonly TimeSpan FullscreenCheck = TimeSpan.FromSeconds(2);

    private const string ProjectPage = "https://github.com/KareemN1936/track-record";
    private const long LargestLyricsFile = 512 * 1024;
    private const int NudgeStep = 100;
    private const int LargestNudge = 10_000;

    private readonly TimeProvider _time = TimeProvider.System;
    private readonly string _folder;
    private readonly SettingsStore _store;
    private readonly LyricsStore _saved;
    private readonly LrcLibClient _client;
    private readonly HttpClient _http;
    private readonly PlaybackClock _clock;
    private readonly MediaService _media;
    private readonly GraphicsDevice _device;
    private readonly TextEngine _text;
    private readonly Motion _motion;
    private readonly OverlayWindow _overlay;
    private readonly TrayIcon _tray;
    private readonly Hotkeys _hotkeys;
    private readonly AsideMover _mover;
    private readonly Alarm _alarm;
    private readonly Alarm _fullscreenAlarm;
    private readonly Alarm _saveAlarm;
    private readonly StudyRoom _study;

    private AppSettings _settings;
    private SongLyrics _lyrics = SongLyrics.None;
    private LyricTimeline _timeline = new([]);
    private SongFix _fix = SongFix.None;
    private Practice _practice = new([]);
    private int _line = -1;
    private CancellationTokenSource? _lookup;
    private DateTimeOffset _introductionEnds;
    private IReadOnlyList<LyricsRecord>? _alternatives;
    private long _shownId;
    private bool _isSearchingAlternatives;
    private OptionsWindow? _options;
    private long _optionsClosed;
    private PixelBox? _optionsLeft;
    private bool _wasVisible = true;
    private bool _isUnderFullscreen;
    private bool _isFirstTrack = true;
    private bool _wantsOverlay = true;
    private bool _showsAnyway;
    private bool _hasExplainedHiding;

    public App(string folder)
    {
        _folder = folder;
        _store = new SettingsStore(folder);
        _settings = _store.Load();
        _saved = new LyricsStore(Path.Combine(folder, "lyrics"), _time);
        _http = CreateHttpClient();
        _client = new LrcLibClient(_http, _time);
        _clock = new PlaybackClock(_time);
        _media = new MediaService(_clock, _time);

        var compositor = new Windows.UI.Composition.Compositor();
        _device = new GraphicsDevice(compositor);
        _text = new TextEngine();
        _motion = new Motion(compositor) { Enabled = WindowsSettings.AnimationsEnabled };
        _overlay = new OverlayWindow(_device, _text, _motion, _clock, _settings);
        _tray = new TrayIcon(_overlay.Handle, ToggleOverlay, CreateMenu);
        _hotkeys = new Hotkeys(_overlay.Handle);
        _mover = new AsideMover(_overlay, _time) { IsAutomatic = _settings.MoveAside };
        _alarm = new Alarm(Refresh);
        _saveAlarm = new Alarm(() => _store.Save(_settings));
        _fullscreenAlarm = new Alarm(CheckFullscreen);
        _study = new StudyRoom(folder, _time, _device, _text, _motion, _overlay, _tray, _clock, this);
        _ = _study.CopyToDocuments(_settings.CopyToDocuments, isNew: false);
        ShareWindow.RemoveOldFiles();

        _overlay.MessageReceived += (message, wide, @long) =>
            OnRunningCopy(message) ?? OnWindowsEnds(message, wide) ?? _tray.Handle(message, @long) ?? _hotkeys.Handle(message, wide);
        _overlay.CommandInvoked += OnCommand;
        _overlay.SeekRequested += Seek;
        _overlay.PlaceChanged += place =>
        {
            _mover.SetHome();
            Change(_settings with { Place = place });
        };
        _overlay.FileDropped += UseFile;
        _overlay.TextScaleChanged += scale => Change((_settings with { TextScale = scale }).Checked());
        _overlay.DisplayChanged += _overlay.RestorePlace;
        _overlay.DisplayChanged += _study.Refresh;
        _overlay.ThemeOfWindowsChanged += () => _motion.Enabled = WindowsSettings.AnimationsEnabled;

        _media.TrackChanged += OnTrackChanged;
        _media.TrackSettled += OnTrackSettled;
        _media.CoverChanged += data =>
        {
            var cover = data is null ? null : CoverImage.Decode(data);
            _overlay.SetCover(cover);
            _study.SetCover(cover);
            _options?.Refresh();
        };
        _media.CoverStayed += _study.KeepCover;
        _media.PlaybackChanged += OnPlaybackChanged;

        UpdateShortcuts();
    }

    public AppSettings Settings => _settings;

    public bool IsVisible => _wantsOverlay && (!_isUnderFullscreen || _showsAnyway);

    public Palette Palette => _overlay.PanelPalette;

    public Shape Shape => _overlay.Shape;

    public int? SongNudge => _lyrics.Kind == LyricsKind.Synced ? _fix.NudgeMilliseconds : null;

    public int? LearningStep => _lyrics.Kind == LyricsKind.Synced ? _fix.HidingStep : null;

    public string? AlternativeLabel
    {
        get
        {
            if (_media.Track is not { CanHaveLyrics: true } || !_media.MayLookUpLyrics)
            {
                return null;
            }

            if (_isSearchingAlternatives)
            {
                return "Looking\u2026";
            }

            return _alternatives switch
            {
                null => "Try another",
                { Count: 0 } => "None found",
                { Count: 1 } => "No others",
                _ => $"{Math.Max(0, IndexOfShown()) + 1} of {_alternatives.Count}, next",
            };
        }
    }

    public bool StartsWithWindows
    {
        get => Autostart.IsEnabled;
        set => Autostart.IsEnabled = value;
    }

    public bool IsStudying => _study.IsStudying;

    public bool IsPaused => _study.IsPaused;

    public bool ShowsOverlay
    {
        get => IsVisible;
        set
        {
            if (value)
            {
                ShowOverlay();
            }
            else
            {
                HideOverlay();
            }
        }
    }

    public bool Sound
    {
        get => _study.Sound;
        set => _study.Sound = value;
    }

    public Palette PreviewPalette(Theme theme) => _overlay.PreviewPalette(theme);

    public async void Start()
    {
        _overlay.SetTrack(null, string.Empty);
        CheckFullscreen();
        UpdateVisibility();
        if (_study.IsNew)
        {
            _study.OpenDesk();
        }

        await _media.StartAsync(_settings.AnyPlayer);
    }

    public void Dispose()
    {
        _options?.Close();
        _study.Dispose();
        _saveAlarm.Stop();
        _fullscreenAlarm.Stop();
        _mover.Dispose();
        _alarm.Stop();
        _lookup?.Cancel();
        _store.Save(_settings);
        _hotkeys.Dispose();
        _tray.Dispose();
        _overlay.Dispose();
        _text.Dispose();
        _device.Dispose();
        _http.Dispose();
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient(new SocketsHttpHandler { PooledConnectionIdleTimeout = TimeSpan.FromSeconds(20) })
        {
            BaseAddress = new Uri("https://lrclib.net/"),
            Timeout = TimeSpan.FromSeconds(20),
            MaxResponseContentBufferSize = 4 * 1024 * 1024,
        };

        // LRCLIB asks every app to say who it is. The project page is the contact; nothing here identifies the user.
        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"TrackRecord/{version} (+{ProjectPage})");
        return client;
    }

    private void OnTrackChanged(Track? track)
    {
        _lookup?.Cancel();
        _lyrics = SongLyrics.None;
        _timeline = new LyricTimeline([]);
        _fix = SongFix.None;
        _practice = new Practice([]);
        _overlay.SetStep(0);
        _alternatives = null;
        _isSearchingAlternatives = false;
        _shownId = 0;

        // Joining a song halfway is not its beginning, so there is nothing to introduce.
        _introductionEnds = _isFirstTrack ? DateTimeOffset.MinValue : _time.GetUtcNow() + Introduction;
        _isFirstTrack = track is null;
        _overlay.SetTrack(track, string.Empty);
        _overlay.SetLyrics(_lyrics, []);
        _study.Hear(track);
        Refresh();
        _options?.Refresh();
    }

    private async void OnTrackSettled(Track track)
    {
        _lookup?.Cancel();
        var lookup = _lookup = new CancellationTokenSource();
        _fix = _store.FixFor(track.Key);
        try
        {
            // Read first: the user may have supplied words for something that is never looked up, such as a long mix.
            var record = _saved.Read(track);
            if (record is null)
            {
                if (!track.CanHaveLyrics || !_media.MayLookUpLyrics)
                {
                    return;
                }

                await Task.Delay(SkipPause, lookup.Token);
                record = await FindAsync(track, lookup.Token);
            }

            if (!lookup.IsCancellationRequested)
            {
                ShowLyrics(record, track);
            }
        }
        catch (OperationCanceledException)
        {
            // Another song started.
        }
    }

    private async Task<LyricsRecord> FindAsync(Track track, CancellationToken cancellation)
    {
        for (var pause = RetryPause; ; pause = pause < LongestRetryPause ? pause * 2 : pause)
        {
            try
            {
                // A choice the user made earlier outlives the saved copy, so find that same entry again.
                var found = await _client.FindAsync(track, includeAlternatives: _fix.LyricsId is not null, cancellation);
                var record = found.FirstOrDefault(entry => entry.Id == _fix.LyricsId) ?? (found.Count > 0 ? found[0] : new LyricsRecord());
                _saved.Write(track, record);
                return record;
            }
            catch (LyricsLookupException exception)
            {
                _overlay.SetNote(exception.Failure == LookupFailure.Busy ? "Lyrics service is busy" : "Can't reach the lyrics service");
                do
                {
                    await Task.Delay(pause, cancellation);
                } while (!_clock.IsPlaying || !_overlay.IsShown);
            }
        }
    }

    private void ShowLyrics(LyricsRecord record, Track track)
    {
        var lyrics = record.ToLyrics();
        _shownId = record.Id;
        _lyrics = lyrics;
        var lines =
            lyrics.Kind == LyricsKind.Plain
                ? EstimatedTimes.Spread(lyrics.Lines, track.Duration)
                : LyricTimeline.WithEnding(lyrics.Lines, track.Duration);
        _timeline = new LyricTimeline(lines);
        _practice = new Practice(lines);
        _overlay.SetNote(
            lyrics.Kind switch
            {
                LyricsKind.None => "No lyrics for this one",
                LyricsKind.Instrumental => "Instrumental",
                LyricsKind.Synced when _fix.IsLearning => DescribeLearning(),
                _ => string.Empty,
            }
        );
        _overlay.SetLyrics(lyrics, lines);
        _overlay.SetStep(LearningStep ?? 0);
        Refresh();
        _options?.Refresh();
    }

    private void OnPlaybackChanged()
    {
        _overlay.PlaybackChanged();
        _study.Hear(_media.Track);
        UpdateVisibility();
        Refresh();
    }

    /// <summary>Shows what belongs to this moment, then sleeps until the next change.</summary>
    private void Refresh()
    {
        if (_study.HidesLyrics)
        {
            _alarm.Stop();
            return;
        }

        var position = _clock.Position + Lead - TimeSpan.FromMilliseconds(_fix.NudgeMilliseconds);
        var moment = _timeline.At(position < TimeSpan.Zero ? TimeSpan.Zero : position);
        var introductionLeft = _introductionEnds - _time.GetUtcNow();
        var isIntroducing = introductionLeft > TimeSpan.Zero && moment.Line < 0;
        var hasWords = _lyrics.Kind is LyricsKind.Synced or LyricsKind.Plain;
        var showCover = !hasWords || (_settings.CoverMoments && (moment.ShowCover || isIntroducing));
        FollowPractice(moment.Line);
        _overlay.Show(moment, position, showCover);

        var wait = _clock.IsPlaying && moment.NextChange is { } next ? next - position : (TimeSpan?)null;
        if (hasWords && isIntroducing && (wait is null || introductionLeft < wait))
        {
            wait = introductionLeft;
        }

        if (_clock.IsPlaying && _overlay.NextReveal is var reveal && reveal < (wait ?? TimeSpan.MaxValue))
        {
            wait = reveal;
        }

        if (wait is { } time && _overlay.IsShown)
        {
            _alarm.Set(time);
        }
        else
        {
            _alarm.Stop();
        }
    }

    /// <summary>
    /// Listening to a whole song while learning it earns the next step. It is saved at the last line but applied when
    /// the song starts again, because words must not disappear while they are being read.
    /// </summary>
    private void FollowPractice(int line)
    {
        var isAgain = _practice.IsDone && line < _line - 1;
        _line = line;
        if (isAgain)
        {
            _practice = new Practice(_timeline.Lines);
            _overlay.SetStep(LearningStep ?? 0);
            _overlay.SetNote(_fix.IsLearning ? DescribeLearning() : string.Empty);
            _options?.Refresh();
        }

        if (_fix.IsLearning && _clock.IsPlaying && _practice.At(line) && _media.Track is { } track)
        {
            var wasLastStep = _fix.Step >= HiddenWords.LastStep;
            _fix = _fix.WithStep(_fix.Step + 1);
            _store.SaveFix(track.Key, _fix);
            _overlay.SetNote(wasLastStep ? "You know this one by heart" : "Next time, a few more words disappear");
        }
    }

    private string DescribeLearning() =>
        _fix.Step switch
        {
            SongFix.Known => "You know this one by heart",
            HiddenWords.LastStep => "Learning by heart, every word hidden",
            _ => $"Learning by heart, {HiddenWords.ShareAt(_fix.Step) * 100:0}% hidden",
        };

    public void ToggleLearning() => Learn(_fix.IsLearning ? 0 : Math.Max(1, _fix.Step));

    /// <summary>Starts, stops or changes how many words are hidden. Stopping remembers how far the user had got.</summary>
    public void Learn(int step)
    {
        if (_media.Track is not { } track || LearningStep is null)
        {
            return;
        }

        _fix = step > 0 ? _fix.WithStep(step) : _fix with { IsLearning = false };
        _store.SaveFix(track.Key, _fix);
        _practice = new Practice(_timeline.Lines);
        _overlay.SetNote(_fix.IsLearning ? DescribeLearning() : string.Empty);
        _overlay.SetStep(LearningStep ?? 0);
        Refresh();
        _options?.Refresh();
    }

    private void OnCommand(Command command)
    {
        switch (command)
        {
            case Command.Previous:
                _media.Previous();
                break;
            case Command.PlayPause:
                _media.TogglePlay();
                break;
            case Command.Next:
                _media.Next();
                break;
            case Command.Options:
                OpenOptions();
                break;
            case Command.Hide:
                _options?.Close();
                HideOverlay();
                break;
            default:
                _study.OnCommand(command);
                break;
        }
    }

    private void Seek(TimeSpan position)
    {
        if (_media.CanSeek)
        {
            _media.Seek(position + TimeSpan.FromMilliseconds(_fix.NudgeMilliseconds));
        }
    }

    public void Nudge(int milliseconds)
    {
        if (_media.Track is not { } track || _lyrics.Kind != LyricsKind.Synced)
        {
            return;
        }

        _fix = _fix with { NudgeMilliseconds = Math.Clamp(_fix.NudgeMilliseconds + milliseconds, -LargestNudge, LargestNudge) };
        _store.SaveFix(track.Key, _fix);
        Refresh();
        _options?.Refresh();
    }

    /// <summary>Shows the next version of this song's lyrics and remembers the choice.</summary>
    public async void TryAnother()
    {
        if (_media.Track is not { CanHaveLyrics: true } track || !_media.MayLookUpLyrics || _isSearchingAlternatives)
        {
            return;
        }

        if (_alternatives is null)
        {
            _isSearchingAlternatives = true;
            _options?.Refresh();
            try
            {
                var found = await _client.FindAsync(track, includeAlternatives: true, _lookup?.Token ?? default);
                _alternatives = [.. found.DistinctBy(static record => record.SyncedLyrics ?? record.PlainLyrics)];
            }
            catch (LyricsLookupException)
            {
                // The button returns to "Try another", which is also what to do next.
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _isSearchingAlternatives = false;
                _options?.Refresh();
            }
        }

        if (_alternatives is not { Count: > 0 } || !track.IsSameSong(_media.Track))
        {
            return;
        }

        var record = _alternatives[(IndexOfShown() + 1) % _alternatives.Count];
        if (record.Id == _shownId)
        {
            return;
        }

        _fix = _fix with { LyricsId = record.Id };
        _store.SaveFix(track.Key, _fix);
        _saved.Write(track, record);
        ShowLyrics(record, track);
    }

    public void ClearSavedLyrics() => _saved.Clear();

    public string Collected
    {
        get
        {
            var sessions = _study.Book.Sessions;
            return sessions.Count == 0
                ? "No sessions yet"
                : $"{(sessions.Count == 1 ? "1 session" : $"{sessions.Count} sessions")}, {StudyFace.Total(StudyBook.Total(sessions))}";
        }
    }

    public int SongsLeftOut => _study.Book.LeftOut.Count;

    public void BringBackSongs() => _study.BringBackSongs();

    public bool SaveCopy(string path) => _study.SaveCopy(path);

    public int? BringBack(string path) => _study.BringBack(path);

    public void OpenDataFolder() => Open(_folder);

    private int IndexOfShown()
    {
        for (var i = 0; i < (_alternatives?.Count ?? 0); i++)
        {
            if (_alternatives![i].Id == _shownId)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Uses a lyrics file the user dropped on the overlay for the song that is playing.</summary>
    private void UseFile(string path)
    {
        if (_media.Track is not { } track)
        {
            return;
        }

        try
        {
            if (new FileInfo(path).Length > LargestLyricsFile)
            {
                return;
            }

            var text = File.ReadAllText(path);
            var isTimed = LrcParser.Parse(text).Count > 0;
            if (!isTimed && !path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _lookup?.Cancel();
            _lookup = new CancellationTokenSource();
            var record = new LyricsRecord
            {
                Id = LyricsRecord.OwnFile,
                Duration = track.Duration.TotalSeconds,
                SyncedLyrics = isTimed ? text : null,
                PlainLyrics = isTimed ? null : text,
            };
            _saved.Write(track, record);
            ShowLyrics(record, track);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Unreadable file: keep what is on screen.
        }
    }

    private void OpenOptions() => OpenOptions(OptionsPage.Look, null);

    /// <summary>The desk has a button for the options, and from there the way back leads to the desk.</summary>
    void IStudyHost.OpenOptions(Action back) => OpenOptions(OptionsPage.Look, back);

    private void OpenOptions(OptionsPage page, Action? back)
    {
        // Clicking the button while the panel is open closes the panel first, so this click means "close".
        if (_options is not null)
        {
            _options.Close();
            return;
        }

        if (_optionsClosed != 0 && _time.GetElapsedTime(_optionsClosed) < TimeSpan.FromMilliseconds(250))
        {
            return;
        }

        _options = new OptionsWindow(_device, _text, _motion, this, OptionsPlace(), page, back);
        _options.Closed += () =>
        {
            _optionsLeft = _options.Left;
            _options = null;
            _optionsClosed = _time.GetTimestamp();
            _study.TidySoon();
        };
    }

    /// <summary>The options can give the overlay another shape, so they stay clear of all of them.</summary>
    private PanelPlace OptionsPlace()
    {
        var overlay = _overlay.PixelBounds;
        var monitor = Monitors.Containing(overlay);
        var place = Placing.FromPixels(overlay, monitor, _overlay.Scale);
        return new PanelPlace(
            overlay,
            [
                .. Enum.GetValues<Shape>()
                    .Select(shape =>
                    {
                        var (width, height) = OverlayLayout.PresetSize(shape);
                        return Placing.ToPixels(place with { Width = width, Height = height }, monitor.Work, _overlay.Scale);
                    }),
            ],
            _optionsLeft
        );
    }

    private void CheckFullscreen()
    {
        if (!_settings.HideInFullscreen || !_wantsOverlay)
        {
            _fullscreenAlarm.Stop();
            _isUnderFullscreen = false;
            return;
        }

        _isUnderFullscreen = ForegroundWatcher.IsFullscreen(Monitors.Containing(_overlay.PixelBounds));
        UpdateVisibility();
        _fullscreenAlarm.Set(FullscreenCheck);
    }

    private void UpdateShortcuts()
    {
        _hotkeys.Clear();
        if (_settings.Shortcuts)
        {
            _hotkeys.Add(VIRTUAL_KEY.VK_L, ToggleOverlay);
            _hotkeys.Add(VIRTUAL_KEY.VK_F, _study.Toggle);
            _hotkeys.Add(VIRTUAL_KEY.VK_K, ToggleClickThrough);
            _hotkeys.Add(VIRTUAL_KEY.VK_H, ToggleLearning);
            _hotkeys.Add(VIRTUAL_KEY.VK_M, _mover.MoveNow);
            _hotkeys.Add(VIRTUAL_KEY.VK_UP, () => Nudge(NudgeStep), repeats: true);
            _hotkeys.Add(VIRTUAL_KEY.VK_DOWN, () => Nudge(-NudgeStep), repeats: true);
        }
    }

    private void ToggleOverlay()
    {
        // Hidden by a rule rather than by the user: they are asking to see it now, not to turn it off.
        if (_wantsOverlay && !IsVisible)
        {
            _showsAnyway = true;
        }
        else
        {
            _wantsOverlay = !_wantsOverlay;
            _showsAnyway = false;
        }

        CheckFullscreen();
        UpdateVisibility();
    }

    /// <summary>The hide button. The app stays by the clock and the music is not touched.</summary>
    private void HideOverlay()
    {
        _wantsOverlay = false;
        _showsAnyway = false;
        CheckFullscreen();
        UpdateVisibility();

        // Once is a help, every time would be a nuisance.
        if (!_hasExplainedHiding)
        {
            _hasExplainedHiding = true;
            var shortcut = _settings.Shortcuts ? ", press Ctrl+Alt+L" : string.Empty;
            _tray.Notify(
                _study.IsStudying ? "Hidden, the clock goes on" : "Window hidden",
                $"To bring the window back, click here{shortcut} or click the Track Record icon by the clock.",
                ShowOverlay
            );
        }
    }

    public void ShowOverlay()
    {
        _wantsOverlay = true;
        _showsAnyway = true;
        CheckFullscreen();
        UpdateVisibility();
    }

    public void ToggleStudying() => _study.Toggle();

    public void FindClearSpot() => _mover.MoveNow();

    private void ToggleClickThrough() => Change(_settings with { ClickThrough = !_settings.ClickThrough });

    /// <summary>The overlay stops answering the mouse, so whoever did this by accident must be told the way back.</summary>
    private void ExplainClickThrough() =>
        _tray.Notify(
            "Clicks now pass through the lyrics",
            $"To undo, click here{(_settings.Shortcuts ? ", press Ctrl+Alt+K" : string.Empty)} or open Track Record again.",
            () => Change(_settings with { ClickThrough = false })
        );

    /// <summary>Windows is shutting down and will not wait for the app to quit by itself.</summary>
    private nint? OnWindowsEnds(uint message, nuint wide)
    {
        if (message != PInvoke.WM_ENDSESSION)
        {
            return null;
        }

        if (wide != 0)
        {
            _study.SaveProgress();
            _store.Save(_settings);
        }

        return 0;
    }

    private nint? OnRunningCopy(uint message)
    {
        if (!RunningCopy.IsRequest(message))
        {
            return null;
        }

        // Someone who hid the window wants it back, not a panel on top of it. Someone whose clicks pass through it
        // needs the switch for that. Everyone else wants to study.
        var wasHidden = !_wantsOverlay;
        ShowOverlay();
        if (_options is null && _settings.ClickThrough)
        {
            OpenOptions(OptionsPage.Shortcuts, null);
        }
        else if (!wasHidden && !_study.HasDesk)
        {
            _study.OpenDesk();
        }

        return 0;
    }

    private void UpdateVisibility()
    {
        _showsAnyway &= _isUnderFullscreen;
        if (IsVisible != _wasVisible)
        {
            // Only when this changes: an old page may be opened from the desk while the overlay stays hidden.
            _wasVisible = IsVisible;
            _study.SetPageVisible(IsVisible);
            _options?.Refresh();
        }

        var shows = IsVisible && !_study.HasPage;
        if (shows == _overlay.IsShown)
        {
            return;
        }

        if (shows)
        {
            _overlay.Show();
            Refresh();
            _study.OnShown();
        }
        else
        {
            _overlay.Hide();
            _alarm.Stop();
        }
    }

    public void StudyChanged()
    {
        _media.Follow(_settings.AnyPlayer, _study.IsRunning);
        UpdateVisibility();
        Refresh();
        _options?.Refresh();
    }

    public void Resize(Shape shape)
    {
        var (width, height) = OverlayLayout.PresetSize(shape);
        var monitor = Monitors.Containing(_overlay.PixelBounds);
        var place = Placing.FromPixels(_overlay.PixelBounds, monitor, _overlay.Scale);
        Change(_settings with { Place = place with { Width = width, Height = height } });
        _options?.MakeRoom(OptionsPlace());
    }

    public void Change(AppSettings settings)
    {
        if (settings == _settings)
        {
            return;
        }

        var old = _settings;
        _settings = settings;
        _overlay.Apply(settings);
        _media.Follow(settings.AnyPlayer, _study.IsRunning);
        if (!old.ClickThrough && settings.ClickThrough)
        {
            ExplainClickThrough();
        }

        if (old.Shortcuts != settings.Shortcuts)
        {
            UpdateShortcuts();
        }

        if (old.CopyToDocuments != settings.CopyToDocuments && !_study.CopyToDocuments(settings.CopyToDocuments, isNew: true))
        {
            _settings = settings = settings with { CopyToDocuments = false };
        }

        _mover.IsAutomatic = settings.MoveAside;
        CheckFullscreen();
        UpdateVisibility();
        Refresh();
        _options?.Refresh();

        // Sliders and dragging change settings many times a second; one write at the end is enough.
        _saveAlarm.Set(TimeSpan.FromSeconds(1));
    }

    private static void Open(string target)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Nothing on this PC opens it.
        }
    }

    private static readonly int[] OpacityChoices = [100, 80, 60, 40, 20];

    private string Keys(string key) => _settings.Shortcuts ? "\tCtrl+Alt+" + key : string.Empty;

    private IReadOnlyList<MenuEntry> CreateStudyMenu() =>
        _study.IsStudying
            ?
            [
                new((_study.IsPaused ? "Continue the session" : "Pause the session") + Keys("F"), _study.PauseOrContinue),
                new("Finish the session", _study.Finish),
            ]
            :
            [
                new("Start studying" + Keys("F"), _study.Start),
                .. _study.AsksToStart ? [new MenuEntry("Not now", _study.Leave)] : Array.Empty<MenuEntry>(),
                new("Open the desk\u2026", _study.OpenDesk),
            ];

    private IReadOnlyList<MenuEntry> CreateMenu() =>
        [
            .. CreateStudyMenu(),
            MenuEntry.Separator,
            new("Show the window" + Keys("L"), ToggleOverlay, _wantsOverlay),
            new("Find a clear spot" + Keys("M"), _mover.MoveNow),
            new("Let clicks through" + Keys("K"), ToggleClickThrough, _settings.ClickThrough),
            new("Learn this song by heart" + Keys("H"), ToggleLearning, _fix.IsLearning),
            new(
                "Opacity",
                Children:
                [
                    .. OpacityChoices.Select(percent => new MenuEntry(
                        $"{percent}%",
                        () => Change(_settings with { Opacity = percent / 100.0 }),
                        Math.Abs((_settings.Opacity * 100) - percent) < 1
                    )),
                ]
            ),
            new(
                "Shape",
                Children:
                [
                    .. Enum.GetValues<Shape>()
                        .Select(shape => new MenuEntry(shape.ToString(), () => Resize(shape), _overlay.Shape == shape)),
                ]
            ),
            MenuEntry.Separator,
            new("Options\u2026", OpenOptions),
            new("Project page", () => Open(ProjectPage)),
            new("Quit", () => PInvoke.PostQuitMessage(0)),
        ];
}
