using System.Text.Json.Serialization;

namespace TrackRecord.Lyrics;

/// <summary>One entry as LRCLIB returns it, also used as the format of saved files.</summary>
public sealed record LyricsRecord
{
    /// <summary>Marks lyrics from a file the user supplied.</summary>
    public const long OwnFile = -1;

    public long Id { get; init; }

    public string? TrackName { get; init; }

    public string? ArtistName { get; init; }

    public double Duration { get; init; }

    public bool Instrumental { get; init; }

    public string? PlainLyrics { get; init; }

    public string? SyncedLyrics { get; init; }

    [JsonIgnore]
    public bool HasContent => Instrumental || !string.IsNullOrWhiteSpace(SyncedLyrics) || !string.IsNullOrWhiteSpace(PlainLyrics);

    public SongLyrics ToLyrics() => SongLyrics.Create(SyncedLyrics, PlainLyrics, Instrumental);
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
)]
[JsonSerializable(typeof(LyricsRecord))]
[JsonSerializable(typeof(LyricsRecord[]))]
internal sealed partial class LyricsJson : JsonSerializerContext;
