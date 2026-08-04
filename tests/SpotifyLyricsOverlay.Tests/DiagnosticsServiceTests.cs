using SpotifyLyricsOverlay.App.Services;

namespace SpotifyLyricsOverlay.Tests;

public sealed class DiagnosticsServiceTests
{
    [Fact]
    public void ReportInfo_UpdatesSnapshotAndRaisesEvent()
    {
        var service = new DiagnosticsService();
        var eventCount = 0;
        service.DiagnosticsChanged += (_, _) => eventCount++;

        service.ReportInfo("Ready");

        Assert.Equal("Info", service.LatestSeverity);
        Assert.Equal("Ready", service.LatestMessage);
        Assert.NotNull(service.LastUpdatedAt);
        Assert.Equal(1, eventCount);
    }

    [Fact]
    public void ReportWarning_UpdatesSnapshotAndRaisesEvent()
    {
        var service = new DiagnosticsService();
        var eventCount = 0;
        service.DiagnosticsChanged += (_, _) => eventCount++;

        service.ReportWarning("Needs attention");

        Assert.Equal("Warning", service.LatestSeverity);
        Assert.Equal("Needs attention", service.LatestMessage);
        Assert.NotNull(service.LastUpdatedAt);
        Assert.Equal(1, eventCount);
    }
}
