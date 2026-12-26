namespace TrackRecord.Platform;

/// <summary>Leaves a short local note after a crash. Nothing is sent anywhere, and no song names are written.</summary>
internal static class CrashReport
{
    public static string? Folder { get; set; }

    /// <summary>
    /// Runs code that Windows calls directly. An exception must not cross into Windows, so it is reported and the app
    /// ends cleanly instead of continuing half broken.
    /// </summary>
    public static void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            Write(exception);
            Environment.Exit(1);
        }
    }

    public static void Write(Exception exception)
    {
        if (Folder is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(
                Path.Combine(Folder, "last-crash.txt"),
                $"{DateTimeOffset.Now:u} Track Record {typeof(CrashReport).Assembly.GetName().Version}{Environment.NewLine}{exception}"
            );
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            // There is nowhere left to report to.
        }
    }
}
