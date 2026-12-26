using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace TrackRecord.Settings;

/// <summary>One file with settings or records. A damaged file means defaults, never a crash, and is kept aside.</summary>
internal sealed class JsonFile<T>(string path, JsonTypeInfo<T> type)
    where T : class
{
    private const int MostAttempts = 4;

    /// <summary>The file exists but could not be opened, so what it holds is still unknown.</summary>
    public bool IsUnreadable { get; private set; }

    /// <summary>The file was there, but not in one piece. It has been kept aside.</summary>
    public bool IsDamaged { get; private set; }

    /// <summary>Reads without touching the file, whatever is in it.</summary>
    public T? Peek()
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(path), type);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    public T? Read()
    {
        IsUnreadable = false;
        for (var attempt = 0; attempt < MostAttempts; attempt++)
        {
            try
            {
                return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllBytes(path), type) : null;
            }
            catch (JsonException)
            {
                IsDamaged = true;
                KeepAside();
                return null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Usually a backup or virus scanner that is done a moment later.
                Thread.Sleep(50);
            }
        }

        IsUnreadable = true;
        return null;
    }

    /// <returns>Whether the value is safely on the disk.</returns>
    public bool Write(T value)
    {
        if (IsUnreadable)
        {
            // Saving would replace a file that is probably fine with defaults.
            return false;
        }

        var temporary = path + ".tmp";
        for (var attempt = 0; attempt < MostAttempts; attempt++)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);

                // Write, make sure it reached the disk, then rename: losing power halfway leaves the old file or the new one.
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write))
                {
                    JsonSerializer.Serialize(stream, value, type);
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporary, path, overwrite: true);
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(50);
            }
        }

        // The app keeps working with the values in memory.
        return false;
    }

    public void Delete()
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It will be replaced or removed next time.
        }
    }

    private void KeepAside()
    {
        try
        {
            // An earlier one may be the better of the two.
            var aside = path + ".damaged";
            for (var number = 2; File.Exists(aside) && number < 10; number++)
            {
                aside = $"{path}.damaged{number}";
            }

            File.Move(path, aside, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It will be replaced by the next save.
        }
    }
}
