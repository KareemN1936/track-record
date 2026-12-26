using Windows.Win32;

namespace TrackRecord.Platform;

/// <summary>
/// Lets a second start of the app talk to the first. Opening the app again is what people do when they are lost, for
/// example because clicks pass through the overlay or it is hidden, so it always leads to something they can use.
/// </summary>
internal static unsafe class RunningCopy
{
    private static readonly uint Open = PInvoke.RegisterWindowMessage("TrackRecord.Open");

    public static bool IsRequest(uint message) => message == Open;

    public static void AskForWindow()
    {
        var window = PInvoke.FindWindow("TrackRecord", "Track Record");
        if (window.IsNull)
        {
            return;
        }

        // Windows only lets the app the user just started come to the front, so pass that right on.
        uint process;
        _ = PInvoke.GetWindowThreadProcessId(window, &process);
        PInvoke.AllowSetForegroundWindow(process);
        PInvoke.PostMessage(window, Open, 0, 0);
    }
}
