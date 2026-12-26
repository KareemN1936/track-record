using Windows.Win32;
using Windows.Win32.Globalization;

namespace TrackRecord.Platform;

/// <summary>
/// Text work done by Windows. The app runs without .NET's own language data to save memory, and in that mode
/// <see cref="string.Normalize()"/> quietly does nothing.
/// </summary>
internal static unsafe class WindowsText
{
    /// <summary>Splits letters from their accents, so "é" becomes "e" and a separate mark.</summary>
    public static string Decompose(string text)
    {
        if (text.Length == 0 || System.Text.Ascii.IsValid(text))
        {
            return text;
        }

        fixed (char* source = text)
        {
            var room = PInvoke.NormalizeString(NORM_FORM.NormalizationD, source, text.Length, null, 0);
            if (room <= 0)
            {
                return text;
            }

            var result = new char[room];
            fixed (char* target = result)
            {
                var length = PInvoke.NormalizeString(NORM_FORM.NormalizationD, source, text.Length, target, room);
                return length > 0 ? new string(target, 0, length) : text;
            }
        }
    }
}
