using Windows.System;

namespace TrackRecord.Platform;

/// <summary>Calls back once, on the window's thread. Setting it again replaces the earlier time.</summary>
internal sealed class Alarm
{
    private static readonly TimeSpan Shortest = TimeSpan.FromMilliseconds(5);

    private readonly DispatcherQueueTimer _timer;

    public Alarm(Action ring)
    {
        _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => CrashReport.Guard(ring);
    }

    public void Set(TimeSpan after)
    {
        _timer.Stop();
        _timer.Interval = after < Shortest ? Shortest : after;
        _timer.Start();
    }

    public void Stop() => _timer.Stop();
}
