using TrackRecord.Platform;
using TrackRecord.Rendering;
using Windows.System;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrackRecord;

internal static class Program
{
    /// <summary>Uses another folder instead of the user's own, so that trying something out never touches real sessions.</summary>
    private const string DataOption = "--data";

    [STAThread]
    private static unsafe void Main(string[] args)
    {
        var other = args is [DataOption, var given] ? Path.GetFullPath(given) : null;

        // A second copy would draw a second overlay on top of the first.
        using var single = new Mutex(true, @"Local\TrackRecord" + other?.Replace('\\', '/'), out var isFirst);
        if (!isFirst)
        {
            RunningCopy.AskForWindow();
            return;
        }

        var folder = other ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Track Record");
        CrashReport.Folder = folder;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception exception)
            {
                CrashReport.Write(exception);
            }
        };

        var queue = CompositionInterop.CreateDispatcherQueue();
        SynchronizationContext.SetSynchronizationContext(new WindowThreadContext(DispatcherQueue.GetForCurrentThread()));
        using (var app = new App(folder))
        {
            app.Start();
            MSG message;
            while (PInvoke.GetMessage(&message, default, 0, 0) > 0)
            {
                PInvoke.TranslateMessage(&message);
                PInvoke.DispatchMessage(&message);
            }
        }

        GC.KeepAlive(queue);
    }
}
