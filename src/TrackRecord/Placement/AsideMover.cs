using TrackRecord.Interface;
using TrackRecord.Platform;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace TrackRecord.Placement;

/// <summary>
/// Moves the overlay out of the way. While automatic, it looks after the user switches or moves a window, drops the
/// overlay somewhere, or changes what is on screen, for example by scrolling. It never moves while pointed at.
/// </summary>
internal sealed class AsideMover : IDisposable
{
    /// <summary>Lets a new window finish opening, and the user finish dragging, before judging what is covered.</summary>
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(700);

    /// <summary>Between two moves, so it never seems restless.</summary>
    private static readonly TimeSpan RestTime = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Windows does not report scrolling in other apps, so this option has to look. It only does so after the user
    /// touched the mouse or keyboard, and costs nothing while the PC is left alone.
    /// </summary>
    private static readonly TimeSpan WatchTime = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan GlideTime = TimeSpan.FromMilliseconds(420);
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(8);

    /// <summary>Share of the screen that must look different before it is worth judging again.</summary>
    private const double NoticeableChange = 0.02;

    private const int ShakeDistance = 9;

    private readonly OverlayWindow _overlay;
    private readonly TimeProvider _time;
    private readonly Alarm _settled;
    private readonly Alarm _watch;
    private readonly Alarm _frame;

    private ForegroundWatcher? _watcher;
    private DateTimeOffset _restsUntil;
    private PixelBox? _home;
    private DetailMap? _seen;
    private uint _lastInput;
    private long _glideStarted;
    private PixelBox _from;
    private PixelBox _to;
    private bool _isShaking;
    private bool _isLooking;

    public AsideMover(OverlayWindow overlay, TimeProvider time)
    {
        _overlay = overlay;
        _time = time;
        _settled = new Alarm(MoveIfCovering);
        _watch = new Alarm(LookForChanges);
        _frame = new Alarm(Glide);
    }

    public bool IsAutomatic
    {
        get => _watcher is not null;
        set
        {
            if (value == IsAutomatic)
            {
                return;
            }

            _watcher?.Dispose();
            _watcher = value ? new ForegroundWatcher(() => _settled.Set(SettleTime)) : null;
            _settled.Stop();
            _watch.Stop();
            _seen = null;
            if (value)
            {
                _settled.Set(SettleTime);
                _watch.Set(WatchTime);
            }
        }
    }

    /// <summary>The user put the overlay somewhere. It stays close to there, but still not on top of something.</summary>
    public void SetHome()
    {
        _frame.Stop();
        _home = _overlay.PixelBounds;
        _restsUntil = default;
        if (IsAutomatic)
        {
            _settled.Set(SettleTime);
        }
    }

    /// <summary>Moves to the calmest place now, because the user asked. Shakes its head if there is none.</summary>
    public async void MoveNow() => await MoveAsync(wasAsked: true);

    public void Dispose()
    {
        _watcher?.Dispose();
        _settled.Stop();
        _watch.Stop();
        _frame.Stop();
    }

    private void LookForChanges()
    {
        _watch.Set(WatchTime);
        var input = LastInput();
        if (input == _lastInput || !_overlay.IsShown || _overlay.IsBusy)
        {
            return;
        }

        _lastInput = input;
        var bounds = _overlay.PixelBounds;
        var map = ScreenDetail.ReadVisible(Monitors.Containing(bounds).Work);
        if (map is not null && (_seen is null || Difference(_seen, map) > NoticeableChange))
        {
            _seen = map;
            _settled.Set(TimeSpan.Zero);
        }
    }

    private static unsafe uint LastInput()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)sizeof(LASTINPUTINFO) };
        return PInvoke.GetLastInputInfo(&info) ? info.dwTime : 0;
    }

    private static double Difference(DetailMap old, DetailMap now)
    {
        if (old.Detail.Length != now.Detail.Length)
        {
            return 1;
        }

        var changed = 0;
        for (var i = 0; i < now.Detail.Length; i++)
        {
            changed += old.Detail[i] != now.Detail[i] ? 1 : 0;
        }

        return (double)changed / now.Detail.Length;
    }

    private async void MoveIfCovering()
    {
        if (!_overlay.IsShown)
        {
            return;
        }

        var rest = _restsUntil - _time.GetUtcNow();
        if (_overlay.IsBusy || rest > TimeSpan.Zero)
        {
            // Not now, but not forgotten: the pointer will leave, and the pause will end.
            _settled.Set(rest > SettleTime ? rest : SettleTime);
            return;
        }

        await MoveAsync(wasAsked: false);
    }

    private async Task MoveAsync(bool wasAsked)
    {
        if (_isLooking)
        {
            return;
        }

        _isLooking = true;
        try
        {
            var current = _overlay.PixelBounds;
            _home ??= current;
            var monitor = Monitors.Containing(current);
            if (!wasAsked && ForegroundWatcher.IsFullscreen(monitor))
            {
                return;
            }

            if (
                await ScreenDetail.ReadAsync(_overlay.Handle, monitor.Work) is not { } map
                || _overlay.PixelBounds != current
                || (!wasAsked && _overlay.IsBusy)
            )
            {
                return;
            }

            var place = ClearSpot.Find(map, monitor.Work, current, _home.Value, Pointer(), wasAsked);
            if (place is null && !wasAsked)
            {
                return;
            }

            _restsUntil = _time.GetUtcNow() + RestTime;
            _isShaking = place is null;
            (_from, _to) = (current, place ?? current);
            _glideStarted = _time.GetTimestamp();
            Glide();
        }
        finally
        {
            _isLooking = false;
        }
    }

    private static unsafe (int X, int Y) Pointer()
    {
        System.Drawing.Point point;
        PInvoke.GetCursorPos(&point);
        return (point.X, point.Y);
    }

    private void Glide()
    {
        if (_overlay.IsDragging)
        {
            return;
        }

        var part = WindowsSettings.AnimationsEnabled ? Math.Min(1, _time.GetElapsedTime(_glideStarted) / GlideTime) : 1;
        var eased = 1 - Math.Pow(1 - part, 4);
        var shake = _isShaking ? Math.Sin(part * Math.Tau * 2) * (1 - part) * ShakeDistance * _overlay.Scale : 0;
        _overlay.Move(
            (int)Math.Round(_from.X + ((_to.X - _from.X) * eased) + shake),
            (int)Math.Round(_from.Y + ((_to.Y - _from.Y) * eased)),
            _to.Width,
            _to.Height
        );
        if (part < 1)
        {
            _frame.Set(Frame);
        }
    }
}
