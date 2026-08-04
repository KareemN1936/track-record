namespace SpotifyLyricsOverlay.App.Services;

public interface IDiagnosticsService
{
    event EventHandler? DiagnosticsChanged;

    string LatestSeverity { get; }

    string LatestMessage { get; }

    DateTimeOffset? LastUpdatedAt { get; }

    void ReportInfo(string message);

    void ReportWarning(string message);
}
