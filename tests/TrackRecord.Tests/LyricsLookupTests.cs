using System.Net;
using System.Text;
using System.Text.Json;
using TrackRecord.Lyrics;
using TrackRecord.Media;

namespace TrackRecord.Tests;

public sealed class TrackTests
{
    [Fact]
    public void KeyFollowsTheLengthThatArrivesLater()
    {
        var early = new Track("Song", "Artist", "Album", TimeSpan.Zero);
        var settled = early with { Duration = TimeSpan.FromSeconds(200) };

        Assert.Equal(new Track("Song", "Artist", "Album", TimeSpan.FromSeconds(200)).Key, settled.Key);
        Assert.NotEqual(early.Key, settled.Key);
        Assert.NotEqual(settled.Key, (settled with { Duration = TimeSpan.FromSeconds(260) }).Key);
    }

    [Theory]
    [InlineData("Song", "Artist", "Album", 200, true)]
    [InlineData("Advertisement", "Brand", "", 30, false)]
    [InlineData("Try Premium", "Spotify", "", 30, false)]
    [InlineData("Episode 12", "Podcast", "Show", 3600, false)]
    [InlineData("Song", "", "", 200, false)]
    public void OnlySongsAreLookedUp(string title, string artist, string album, int seconds, bool expected) =>
        Assert.Equal(expected, new Track(title, artist, album, TimeSpan.FromSeconds(seconds)).CanHaveLyrics);
}

public sealed class SongMatcherTests
{
    [Theory]
    [InlineData("Song (feat. Someone)", "Song")]
    [InlineData("Song [ft. A & B] (Remastered 2011)", "Song")]
    [InlineData("Song - Radio Edit", "Song")]
    [InlineData("Song - 2009 Remaster", "Song")]
    [InlineData("Song feat. Someone", "Song")]
    [InlineData("Song (Live at Nowhere)", "Song")]
    [InlineData("Alive", "Alive")]
    [InlineData("Song (Part 2)", "Song (Part 2)")]
    [InlineData("Up - Down", "Up - Down")]
    [InlineData("(Live)", "(Live)")]
    public void CleansTitles(string title, string expected) => Assert.Equal(expected, SongMatcher.CleanTitle(title));

    [Theory]
    [InlineData("First, Second", "First")]
    [InlineData("First feat. Second", "First")]
    [InlineData("Salt & Pepper", "Salt & Pepper")]
    public void FindsMainArtist(string artist, string expected) => Assert.Equal(expected, SongMatcher.MainArtist(artist));

    [Fact]
    public void PrefersTheSameRecording()
    {
        var track = new Track("Blue Hour", "The Testers", "One", TimeSpan.FromSeconds(200));
        var ranked = SongMatcher.Rank(
            track,
            [
                Record(1, "Blue Hour", "The Testers", 260),
                Record(2, "Blue Hour", "The Testers", 204),
                Record(3, "Blue Hour", "The Testers", 200),
                Record(4, "Blue Hour", "Another Band Entirely", 200),
                Record(5, "Red Morning", "The Testers", 200),
                Record(6, "blue hour (remastered)", "Testers", 201),
            ]
        );

        Assert.Equal(3, ranked[0].Id);
        Assert.Equal([2, 3, 6], ranked.Select(static record => record.Id).Order());
    }

    [Theory]
    [InlineData("Beyoncé", "beyonce", 1)]
    [InlineData("Für", "Fur", 1)]
    [InlineData("한글", "한글", 1)]
    [InlineData("مرحبا", "مرحبا", 1)]
    [InlineData("!!!", "!!!", 1)]
    [InlineData("abc", "xyz", 0)]
    [InlineData("", "abc", 0)]
    public void ComparesNames(string left, string right, double expected) => Assert.Equal(expected, SongMatcher.Similarity(left, right));

    internal static LyricsRecord Record(long id, string title, string artist, double seconds) =>
        new()
        {
            Id = id,
            TrackName = title,
            ArtistName = artist,
            Duration = seconds,
            SyncedLyrics = $"[00:01.00]line {id}",
        };
}

public sealed class LrcLibClientTests
{
    private static readonly Track Song = new("Blue Hour", "The Testers", "One", TimeSpan.FromSeconds(200));

    private readonly ManualTime _time = new();
    private readonly FakeServer _server = new();
    private readonly LrcLibClient _client;

    public LrcLibClientTests() =>
        _client = new LrcLibClient(new HttpClient(_server) { BaseAddress = new Uri("https://lyrics.test/") }, _time);

    [Fact]
    public async Task ExactMatchNeedsOneRequest()
    {
        _server.Answer("api/get", HttpStatusCode.OK, SongMatcherTests.Record(9, "Blue Hour", "The Testers", 200));

        Assert.Equal(9, Assert.Single(await _client.FindAsync(Song, false, default)).Id);
        Assert.Single(_server.Requests);
    }

    [Fact]
    public async Task SearchesWhenThereIsNoExactMatchAndLeavesGaps()
    {
        _server.Answer("api/search", HttpStatusCode.OK, new[] { SongMatcherTests.Record(5, "Blue Hour", "The Testers", 201) });

        Assert.Equal(5, Assert.Single(await _client.FindAsync(Song, false, default)).Id);
        Assert.Equal(2, _server.Requests.Count);
        Assert.Contains(_time.Waits, static wait => wait >= TimeSpan.FromMilliseconds(200));
    }

    [Fact]
    public async Task UnknownSongGivesAnEmptyList() => Assert.Empty(await _client.FindAsync(Song, false, default));

    [Fact]
    public async Task StaysAwayForAsLongAsTheServerAsks()
    {
        _server.RetryAfter = TimeSpan.FromSeconds(90);
        _server.Answer("api/get", HttpStatusCode.TooManyRequests, string.Empty);

        Assert.Equal(LookupFailure.Busy, (await Fails()).Failure);
        Assert.Single(_server.Requests);
        _time.Advance(TimeSpan.FromSeconds(85));
        Assert.Equal(LookupFailure.Busy, (await Fails()).Failure);
        Assert.Single(_server.Requests);

        _time.Advance(TimeSpan.FromSeconds(10));
        _server.Answer("api/get", HttpStatusCode.OK, SongMatcherTests.Record(9, "Blue Hour", "The Testers", 200));
        Assert.Single(await _client.FindAsync(Song, false, default));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.ProxyAuthenticationRequired)]
    public async Task RefusalIsNotReportedAsMissingLyrics(HttpStatusCode code)
    {
        _server.Answer("api/get", code, string.Empty);

        Assert.Equal(LookupFailure.Offline, (await Fails()).Failure);
    }

    [Fact]
    public async Task BrokenAnswerIsReportedAsAFailure()
    {
        _server.Answer("api/get", HttpStatusCode.OK, "<html>");

        Assert.Equal(LookupFailure.Offline, (await Fails()).Failure);
    }

    private Task<LyricsLookupException> Fails() => Assert.ThrowsAsync<LyricsLookupException>(() => _client.FindAsync(Song, false, default));

    private sealed class FakeServer : HttpMessageHandler
    {
        private readonly Dictionary<string, (HttpStatusCode Code, string Body)> _answers = [];

        public List<string> Requests { get; } = [];

        public TimeSpan? RetryAfter { get; set; }

        public void Answer(string path, HttpStatusCode code, object body) =>
            _answers[path] = (code, body as string ?? JsonSerializer.Serialize(body, JsonSerializerOptions.Web));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.PathAndQuery);
            var (code, body) = _answers.GetValueOrDefault(request.RequestUri.AbsolutePath.Trim('/'), (HttpStatusCode.NotFound, "{}"));
            var response = new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            if (RetryAfter is { } wait && code == HttpStatusCode.TooManyRequests)
            {
                response.Headers.RetryAfter = new(wait);
            }

            return Task.FromResult(response);
        }
    }
}

public sealed class LyricsStoreTests : IDisposable
{
    private static readonly Track Song = new("Secret Title", "Secret Artist", "One", TimeSpan.FromSeconds(200));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "track-record-tests-" + Guid.NewGuid().ToString("N"));
    private readonly LyricsStore _store;

    public LyricsStoreTests() => _store = new LyricsStore(_folder, TimeProvider.System);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void ReturnsSavedLyricsWithoutWritingNamesToDisk()
    {
        var record = SongMatcherTests.Record(3, Song.Title, Song.Artist, 200) with
        {
            SyncedLyrics = "[ti:Secret Title]\r\n[ar: Secret Artist]\n[offset:+250]\n[00:01.00]line 3\n[00:02.00][Chorus: all]",
        };
        _store.Write(Song, record);

        Assert.Equal("[offset:+250]\n[00:01.00]line 3\n[00:02.00][Chorus: all]", _store.Read(Song)!.SyncedLyrics);
        var file = Assert.Single(Directory.GetFiles(_folder));
        Assert.DoesNotContain("Secret", file + File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact]
    public void NotFoundIsRememberedForADayOnly()
    {
        _store.Write(Song, new LyricsRecord());
        Assert.False(_store.Read(Song)!.HasContent);

        File.SetLastWriteTimeUtc(Directory.GetFiles(_folder)[0], DateTime.UtcNow.AddHours(-25));
        Assert.Null(_store.Read(Song));
    }

    [Fact]
    public void OldAndDamagedFilesAreIgnored()
    {
        _store.Write(Song, SongMatcherTests.Record(3, "a", "b", 200));
        var file = Directory.GetFiles(_folder)[0];
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-31));
        Assert.Null(_store.Read(Song));

        File.WriteAllText(file, "{ broken");
        Assert.Null(_store.Read(Song));
    }

    [Fact]
    public void OwnFilesDoNotExpireUntilAnotherVersionIsChosen()
    {
        _store.Write(Song, SongMatcherTests.Record(LyricsRecord.OwnFile, "a", "b", 200));
        File.SetLastWriteTimeUtc(Directory.GetFiles(_folder)[0], DateTime.UtcNow.AddDays(-400));
        Assert.Equal(LyricsRecord.OwnFile, _store.Read(Song)!.Id);

        _store.Write(Song, SongMatcherTests.Record(3, "a", "b", 200));
        Assert.Equal(3, _store.Read(Song)!.Id);

        _store.Clear();
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public void KeepsOnlyTheMostRecentSongs()
    {
        for (var i = 0; i < LyricsStore.MostSongs + 5; i++)
        {
            _store.Write(Song with { Title = "t" + i }, SongMatcherTests.Record(i, "a", "b", 200));
        }

        Assert.Equal(LyricsStore.MostSongs, Directory.GetFiles(_folder).Length);
        Assert.NotNull(_store.Read(Song with { Title = "t" + (LyricsStore.MostSongs + 4) }));
    }
}
