namespace TrackRecord.Study;

/// <summary>A song as it was heard over several sessions.</summary>
/// <param name="Title">Its name, without notes about the release.</param>
/// <param name="Artist">Whose it is, as the player said it.</param>
/// <param name="Hue">Colour of its cover the last time.</param>
/// <param name="Chroma">How colourful that is.</param>
/// <param name="Seconds">How long it was heard in total.</param>
/// <param name="Sessions">In how many sessions.</param>
/// <param name="Last">When it was heard last.</param>
public sealed record HeardSong(string Title, string Artist, double Hue, double Chroma, double Seconds, int Sessions, DateTimeOffset Last)
{
    /// <summary>The same for every spelling of its name.</summary>
    public string Key { get; init; } = SongNames.KeyOf(Title, Artist);

    public StudyTab ToTab() => new(Title, Artist, Hue, Chroma, Seconds);
}

/// <summary>An artist over several sessions, with the colour of the song heard longest.</summary>
public sealed record HeardArtist(string Name, double Seconds, int Sessions, IReadOnlyList<HeardSong> Songs)
{
    public double Hue => Songs[0].Hue;

    public double Chroma => Songs[0].Chroma;

    /// <summary>A name in large letters needs more behind it than one evening.</summary>
    public bool IsCompanion => Seconds >= 30 * 60 && Sessions >= 3;
}

/// <summary>
/// The songs of any number of sessions together. It counts what was heard while studying and nothing else, so it never
/// says "plays" or which music helps: the app knows neither.
/// </summary>
/// <param name="Songs">The ones that come back most often first.</param>
/// <param name="Artists">The ones heard longest first.</param>
public sealed record Soundtrack(IReadOnlyList<HeardSong> Songs, IReadOnlyList<HeardArtist> Artists)
{
    public static Soundtrack Empty { get; } = new([], []);

    /// <summary>Artists with enough time behind them to be named.</summary>
    public HeardArtist? Companion => Artists.FirstOrDefault(static artist => artist.IsCompanion);

    /// <param name="sessions">What to count.</param>
    /// <param name="leftOut">Keys of songs the user does not want to see here, such as a lecture.</param>
    public static Soundtrack Of(IEnumerable<StudySession> sessions, IReadOnlyCollection<string>? leftOut = null)
    {
        // Names are cleaned once for each spelling, not once for each of thousands of tabs.
        var keys = new Dictionary<(string, string), string>();
        var songs = new Dictionary<string, HeardSong>();
        var inSession = new Dictionary<string, StudyTab>();
        foreach (var session in sessions)
        {
            inSession.Clear();
            foreach (var tab in session.Tabs)
            {
                if (tab.IsQuiet)
                {
                    continue;
                }

                if (!keys.TryGetValue((tab.Title, tab.Artist), out var key))
                {
                    key = SongNames.KeyOf(tab.Title, tab.Artist);
                    keys.Add((tab.Title, tab.Artist), key);
                }

                inSession[key] = inSession.TryGetValue(key, out var before) ? before with { Seconds = before.Seconds + tab.Seconds } : tab;
            }

            foreach (var (key, tab) in inSession)
            {
                if (tab.Seconds < StudyTimer.ShortestTab.TotalSeconds || leftOut?.Contains(key) == true)
                {
                    continue;
                }

                songs[key] =
                    !songs.TryGetValue(key, out var song)
                        ? new HeardSong(SongNames.Clean(tab.Title), tab.Artist, tab.Hue, tab.Chroma, tab.Seconds, 1, session.Started)
                        {
                            Key = key,
                        }
                    : session.Started >= song.Last
                        ? song with
                        {
                            Hue = tab.Hue,
                            Chroma = tab.Chroma,
                            Seconds = song.Seconds + tab.Seconds,
                            Sessions = song.Sessions + 1,
                            Last = session.Started,
                        }
                    : song with { Seconds = song.Seconds + tab.Seconds, Sessions = song.Sessions + 1 };
            }
        }

        var ordered = songs
            .Values.OrderByDescending(static song => song.Sessions)
            .ThenByDescending(static song => song.Seconds)
            .ThenByDescending(static song => song.Last)
            .ToList();
        return new Soundtrack(ordered, ArtistsOf(sessions, songs, keys));
    }

    private static List<HeardArtist> ArtistsOf(
        IEnumerable<StudySession> sessions,
        Dictionary<string, HeardSong> songs,
        Dictionary<(string, string), string> keys
    )
    {
        // Several songs of one artist in one session are still one session with that artist.
        var names = songs.ToDictionary(static song => song.Key, static song => SongNames.MainArtist(song.Value.Artist));
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var here = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var session in sessions)
        {
            here.Clear();
            foreach (var tab in session.Tabs)
            {
                if (!tab.IsQuiet && names.TryGetValue(keys[(tab.Title, tab.Artist)], out var name) && name.Length > 0 && here.Add(name))
                {
                    counts[name] = counts.GetValueOrDefault(name) + 1;
                }
            }
        }

        return
        [
            .. songs
                .Where(song => names[song.Key].Length > 0)
                .GroupBy(song => names[song.Key], static song => song.Value, StringComparer.OrdinalIgnoreCase)
                .Select(group => new HeardArtist(
                    group.Key,
                    group.Sum(static song => song.Seconds),
                    counts[group.Key],
                    [.. group.OrderByDescending(static song => song.Seconds)]
                ))
                .OrderByDescending(static artist => artist.Seconds)
                .ThenByDescending(static artist => artist.Sessions),
        ];
    }
}
