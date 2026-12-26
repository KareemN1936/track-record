using Windows.System;

namespace TrackRecord.Platform;

/// <summary>Brings the rest of an <c>async</c> method back to the window's thread.</summary>
internal sealed class WindowThreadContext(DispatcherQueue queue) : SynchronizationContext
{
    public override void Post(SendOrPostCallback callback, object? state) =>
        queue.TryEnqueue(() => CrashReport.Guard(() => callback(state)));

    public override void Send(SendOrPostCallback callback, object? state)
    {
        if (!queue.HasThreadAccess)
        {
            throw new NotSupportedException("Waiting for the window's thread could lock the app.");
        }

        callback(state);
    }

    public override SynchronizationContext CreateCopy() => this;
}
