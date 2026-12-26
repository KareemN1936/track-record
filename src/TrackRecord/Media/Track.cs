using System.Security.Cryptography;
using System.Text;

namespace TrackRecord.Media;

/// <summary>The song as the player describes it.</summary>
public sealed record Track(string Title, string Artist, string Album, TimeSpan Duration)
{
    /// <summary>Longer items are almost always podcasts, mixes or audiobooks.</summary>
    private static readonly TimeSpan LongestSong = TimeSpan.FromMinutes(20);

    /// <summary>A stable id for files on disk. Hashed so the folder is not a readable listening history.</summary>
    public string Key => CreateKey(Title, Artist, Duration);

    /// <summary>False for adverts and long recordings, so they are never sent to the lyrics service.</summary>
    public bool CanHaveLyrics => Title.Length > 0 && Artist.Length > 0 && Duration < LongestSong && !IsAdvert;

    /// <summary>Only Spotify puts adverts between songs, and gives them any title but no artist.</summary>
    public bool IsFromSpotify { get; init; }

    public bool IsAdvert =>
        Title.Equals("Advertisement", StringComparison.OrdinalIgnoreCase)
        || (Artist.Equals("Spotify", StringComparison.OrdinalIgnoreCase) && Album.Length == 0)
        || (IsFromSpotify && Artist.Length == 0 && Album.Length == 0);

    public bool IsSameSong(Track? other) => other is not null && Title == other.Title && Artist == other.Artist && Album == other.Album;

    private static string CreateKey(string title, string artist, TimeSpan duration)
    {
        var identity = $"{title.Trim()}\n{artist.Trim()}\n{Math.Round(duration.TotalSeconds)}".ToLowerInvariant();
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)).AsSpan(0, 16));
    }
}
