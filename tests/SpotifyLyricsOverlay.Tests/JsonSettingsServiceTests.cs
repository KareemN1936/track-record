using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services;

namespace SpotifyLyricsOverlay.Tests;

public sealed class JsonSettingsServiceTests : IDisposable
{
    private readonly string _settingsDirectory = Path.Combine(Path.GetTempPath(), $"SpotifyLyricsOverlay.Settings.Tests.{Guid.NewGuid():N}");
    private readonly string _settingsPath;

    public JsonSettingsServiceTests()
    {
        _settingsPath = Path.Combine(_settingsDirectory, "settings.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_settingsDirectory))
        {
            Directory.Delete(_settingsDirectory, recursive: true);
        }
    }

    [Fact]
    public void Load_ReturnsDefaultsWhenFileDoesNotExist()
    {
        var service = new JsonSettingsService(_settingsPath);

        var settings = service.Load();

        Assert.Equal(AppSettings.DefaultOverlayOpacity, settings.OverlayOpacity);
        Assert.Equal(AppSettings.DefaultOverlayWidth, settings.OverlayWidth);
        Assert.Null(settings.OverlayLeft);
        Assert.Null(settings.OverlayTop);
    }

    [Fact]
    public void Load_ReturnsDefaultsForMalformedJson()
    {
        Directory.CreateDirectory(_settingsDirectory);
        File.WriteAllText(_settingsPath, "{ malformed json");
        var service = new JsonSettingsService(_settingsPath);

        var settings = service.Load();

        Assert.Equal(AppSettings.DefaultOverlayOpacity, settings.OverlayOpacity);
        Assert.Equal(AppSettings.DefaultCurrentLyricFontSize, settings.CurrentLyricFontSize);
    }

    [Fact]
    public void Load_ClampsOutOfRangeValues()
    {
        Directory.CreateDirectory(_settingsDirectory);
        File.WriteAllText(_settingsPath, """
            {
              "OverlayOpacity": 9,
              "CurrentLyricFontSize": -4,
              "OverlayWidth": 9999,
              "OverlayHeight": 1,
              "VisibleLyricLines": 99,
              "SynchronizationOffsetMilliseconds": -9999,
              "OverlayLeft": 42,
              "OverlayTop": 84
            }
            """);
        var service = new JsonSettingsService(_settingsPath);

        var settings = service.Load();

        Assert.Equal(AppSettings.MaxOverlayOpacity, settings.OverlayOpacity);
        Assert.Equal(AppSettings.MinCurrentLyricFontSize, settings.CurrentLyricFontSize);
        Assert.Equal(AppSettings.MaxOverlayWidth, settings.OverlayWidth);
        Assert.Equal(AppSettings.MinOverlayHeight, settings.OverlayHeight);
        Assert.Equal(AppSettings.MaxVisibleLyricLines, settings.VisibleLyricLines);
        Assert.Equal(AppSettings.MinSynchronizationOffsetMilliseconds, settings.SynchronizationOffsetMilliseconds);
        Assert.Equal(42, settings.OverlayLeft);
        Assert.Equal(84, settings.OverlayTop);
    }

    [Fact]
    public void Save_WritesValidatedSettings()
    {
        var service = new JsonSettingsService(_settingsPath);
        var settings = new AppSettings
        {
            OverlayOpacity = double.NaN,
            CurrentLyricFontSize = 120,
            OverlayWidth = 100,
            OverlayHeight = 2000,
            OverlayLeft = double.PositiveInfinity,
            OverlayTop = 50
        };

        service.Save(settings);
        var savedSettings = service.Load();

        Assert.Equal(AppSettings.DefaultOverlayOpacity, savedSettings.OverlayOpacity);
        Assert.Equal(AppSettings.MaxCurrentLyricFontSize, savedSettings.CurrentLyricFontSize);
        Assert.Equal(AppSettings.MinOverlayWidth, savedSettings.OverlayWidth);
        Assert.Equal(AppSettings.MaxOverlayHeight, savedSettings.OverlayHeight);
        Assert.Null(savedSettings.OverlayLeft);
        Assert.Null(savedSettings.OverlayTop);
    }
}
