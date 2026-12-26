namespace TrackRecord.Study;

/// <summary>
/// The songs of the last hours, for someone who studied and forgot to start a session. They stay in memory, are never
/// written down, and are gone as soon as a session has them.
/// </summary>
public sealed class Lately(TimeProvider time)
{
    public static readonly TimeSpan Longest = TimeSpan.FromHours(3);

    private readonly List<(StudyTab Song, DateTimeOffset From, DateTimeOffset To)> _heard = [];
    private List<(StudyTab Song, DateTimeOffset From, DateTimeOffset To)> _forgotten = [];
    private StudyTab _song = new();
    private DateTimeOffset? _since;

    public void Hear(string title, string artist, bool isPlaying)
    {
        var song = new StudyTab(title, artist);
        if (song.IsSameSong(_song) && isPlaying == _since is not null)
        {
            return;
        }

        Note();
        if (!song.IsSameSong(_song))
        {
            _song = song;
        }

        _since = isPlaying && !song.IsQuiet ? time.GetUtcNow() : null;
    }

    public void Colour(double hue, double chroma)
    {
        _song = _song with { Hue = hue, Chroma = chroma };
        for (var i = 0; i < _heard.Count; i++)
        {
            if (_heard[i].Song.IsSameSong(_song))
            {
                _heard[i] = _heard[i] with { Song = _song };
            }
        }
    }

    public void Forget()
    {
        _forgotten = [.. _heard];
        _heard.Clear();
        _since = _since is null ? null : time.GetUtcNow();
    }

    /// <summary>The session that had the songs was taken back.</summary>
    public void Remember()
    {
        _heard.InsertRange(0, _forgotten);
        _forgotten = [];
    }

    /// <summary>What was heard from this long ago until now, with quiet in between, adding up to exactly this time.</summary>
    public IReadOnlyList<StudyTab> Take(TimeSpan length)
    {
        Note();
        var end = time.GetUtcNow();
        var at = end - length;
        var tabs = new List<StudyTab>();
        foreach (var (song, from, to) in _heard)
        {
            var start = from > at ? from : at;
            if (to <= start)
            {
                continue;
            }

            Quiet(start);
            tabs.Add(song with { Seconds = (to - start).TotalSeconds });
            at = to;
        }

        Quiet(end);
        return StudyTimer.Fold(tabs);

        void Quiet(DateTimeOffset until)
        {
            if (until > at)
            {
                tabs.Add(new StudyTab(Seconds: (until - at).TotalSeconds));
            }
        }
    }

    private void Note()
    {
        var now = time.GetUtcNow();
        if (_since is { } since)
        {
            // The clock was set back, or the PC slept: nobody heard a song for three hours.
            if (now > since && now - since <= Longest)
            {
                _heard.Add((_song, since, now));
            }

            _since = now;
        }

        _heard.RemoveAll(heard => heard.To < now - Longest);
    }
}
