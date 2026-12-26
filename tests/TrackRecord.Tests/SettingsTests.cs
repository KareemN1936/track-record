using TrackRecord.Settings;

namespace TrackRecord.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "track-record-tests-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _store;

    public SettingsTests()
    {
        Directory.CreateDirectory(_folder);
        _store = new SettingsStore(_folder);
    }

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void ReturnsEverythingItSaved()
    {
        var settings = new AppSettings
        {
            Theme = Theme.Paper,
            Typeface = Typeface.Editorial,
            TextScale = 1.3,
            Backing = 0.4,
            Opacity = 0.55,
            ClickThrough = true,
            CoverMoments = false,
            Place = new WindowPlace(@"\\.\DISPLAY2", 0.25, 1, 340, 460),
        };
        _store.Save(settings);

        Assert.Equal(settings, new SettingsStore(_folder).Load());
    }

    [Fact]
    public void MissingValuesGetTheirDefaults()
    {
        File.WriteAllText(FilePath, """{ "theme": "ink" }""");

        Assert.Equal(AppSettings.Default with { Theme = Theme.Ink }, _store.Load());
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ broken")]
    [InlineData("[1,2]")]
    [InlineData("""{ "theme": "no such theme" }""")]
    public void DamagedFileMeansDefaults(string content)
    {
        File.WriteAllText(FilePath, content);

        Assert.Equal(AppSettings.Default, _store.Load());
    }

    [Fact]
    public void DamagedFileIsKeptAside()
    {
        File.WriteAllText(FilePath, "{ broken");
        _store.Load();
        _store.Save(AppSettings.Default);

        Assert.Equal("{ broken", File.ReadAllText(FilePath + ".damaged"));
    }

    [Fact]
    public void AFileInUseIsNotReplacedByDefaults()
    {
        _store.Save(AppSettings.Default with { TextScale = 1.5 });
        var store = new SettingsStore(Path.GetDirectoryName(FilePath)!);
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(AppSettings.Default, store.Load());
        }

        store.Save(AppSettings.Default);
        Assert.Equal(1.5, _store.Load().TextScale);
    }

    [Fact]
    public void ImpossibleValuesAreCorrected()
    {
        File.WriteAllText(
            FilePath,
            """{ "textScale": 900, "backing": -4, "theme": 77, "place": { "monitor": null, "x": 9, "y": -9, "width": 300, "height": 0 } }"""
        );
        var settings = _store.Load();

        Assert.Equal(AppSettings.LargestText, settings.TextScale);
        Assert.Equal(0, settings.Backing);
        Assert.Equal(Theme.Cover, settings.Theme);
        Assert.Null(settings.Place);
    }

    [Theory]
    [InlineData("0", AppSettings.LeastOpacity)]
    [InlineData("-3", AppSettings.LeastOpacity)]
    [InlineData("0.6", 0.6)]
    [InlineData("7", 1)]
    public void TheWindowNeverBecomesTooFaintToFind(string written, double expected)
    {
        File.WriteAllText(FilePath, $$"""{ "opacity": {{written}} }""");

        Assert.Equal(expected, _store.Load().Opacity);
    }

    [Fact]
    public void SettingsFromBeforeTheOpacityExistedStaySolid()
    {
        File.WriteAllText(FilePath, """{ "backing": 0.5 }""");

        Assert.Equal(1, _store.Load().Opacity);
    }

    [Fact]
    public void KeepsFixesPerSongAndForgetsEmptyOnes()
    {
        _store.SaveFix("a", new SongFix(300));
        _store.SaveFix("b", new SongFix(0, 42));
        _store.SaveFix("a", SongFix.None);
        var again = new SettingsStore(_folder);

        Assert.Equal(SongFix.None, again.FixFor("a"));
        Assert.Equal(42, again.FixFor("b").LyricsId);
    }
}
