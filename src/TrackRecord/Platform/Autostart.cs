using Microsoft.Win32;

namespace TrackRecord.Platform;

/// <summary>The per-user "start with Windows" entry, the one Task Manager lists and can switch off.</summary>
internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string EntryName = "Track Record";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(EntryName) is string command && command.Equals(Command, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                if (value)
                {
                    key.SetValue(EntryName, Command);
                }
                else
                {
                    key.DeleteValue(EntryName, throwOnMissingValue: false);
                }
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                // Some workplaces forbid this. The switch in the options then simply stays as it was.
            }
        }
    }
}
