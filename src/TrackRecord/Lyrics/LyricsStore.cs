using System.Text.Json;
using System.Text.RegularExpressions;
using TrackRecord.Media;

namespace TrackRecord.Lyrics;

/// <summary>
/// Keeps recently used lyrics on this PC so a repeated song needs no network. Small and temporary by design:
/// old files expire and only the most recent songs are kept.
/// </summary>
public sealed partial class LyricsStore(string folder, TimeProvider time)
{
    public const int MostSongs = 200;

    /// <summary>Files the user supplied are theirs, so they never expire by themselves.</summary>
    private const string OwnEnding = ".own.json";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    /// <summary>LRCLIB grows daily, so "not found" is only trusted briefly.</summary>
    private static readonly TimeSpan NotFoundLifetime = TimeSpan.FromDays(1);

    /// <returns>Null if nothing usable is saved. A record without content means "looked up, not found".</returns>
    public LyricsRecord? Read(Track track)
    {
        var own = OwnPathFor(track);
        try
        {
            var isOwn = File.Exists(own);
            var path = isOwn ? own : PathFor(track);
            if (!isOwn && !File.Exists(path))
            {
                return null;
            }

            var record = JsonSerializer.Deserialize(File.ReadAllBytes(path), LyricsJson.Default.LyricsRecord);
            var age = time.GetUtcNow() - File.GetLastWriteTimeUtc(path);
            return record is not null && (isOwn || age < (record.HasContent ? Lifetime : NotFoundLifetime)) ? record : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public void Write(Track track, LyricsRecord record)
    {
        var path = record.Id == LyricsRecord.OwnFile ? OwnPathFor(track) : PathFor(track);
        var temporary = path + ".tmp";
        try
        {
            Directory.CreateDirectory(folder);

            // The file name already identifies the song; leaving names out keeps the folder unreadable as history.
            var saved = record with
            {
                TrackName = null,
                ArtistName = null,
                SyncedLyrics = record.SyncedLyrics is { } text ? NameTag().Replace(text, string.Empty) : null,
            };
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(saved, LyricsJson.Default.LyricsRecord));
            File.Move(temporary, path, overwrite: true);
            if (record.Id != LyricsRecord.OwnFile)
            {
                File.Delete(OwnPathFor(track));
            }

            RemoveOldest();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Saving is only a convenience; the lyrics are already on screen.
        }
    }

    public void Clear()
    {
        try
        {
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*.json"))
            {
                file.Delete();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Nothing saved, or a file is in use and will expire by itself.
        }
    }

    private void RemoveOldest()
    {
        var files = new DirectoryInfo(folder)
            .GetFiles("*.json")
            .Where(static file => !file.Name.EndsWith(OwnEnding, StringComparison.Ordinal))
            .ToArray();
        if (files.Length <= MostSongs)
        {
            return;
        }

        foreach (var file in files.OrderByDescending(static file => file.LastWriteTimeUtc).Skip(MostSongs))
        {
            file.Delete();
        }
    }

    /// <summary>Lines such as <c>[ar:name]</c>. The offset changes the timing, so it stays.</summary>
    [GeneratedRegex(
        @"^[ \t\uFEFF]*\[(?!offset:)[a-z#]+:[^\]\r\n]*\][ \t]*\r?\n?",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant
    )]
    private static partial Regex NameTag();

    private string OwnPathFor(Track track) => Path.Combine(folder, track.Key + OwnEnding);

    private string PathFor(Track track) => Path.Combine(folder, track.Key + ".json");
}
