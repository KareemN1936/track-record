namespace SpotifyLyricsOverlay.App.Services;

public sealed class DiagnosticsService : IDiagnosticsService
{
    private readonly object _gate = new();
    private string _latestSeverity = "Info";
    private string _latestMessage = "Application diagnostics initialized.";
    private DateTimeOffset? _lastUpdatedAt;

    public event EventHandler? DiagnosticsChanged;

    public string LatestSeverity
    {
        get
        {
            lock (_gate)
            {
                return _latestSeverity;
            }
        }
    }

    public string LatestMessage
    {
        get
        {
            lock (_gate)
            {
                return _latestMessage;
            }
        }
    }

    public DateTimeOffset? LastUpdatedAt
    {
        get
        {
            lock (_gate)
            {
                return _lastUpdatedAt;
            }
        }
    }

    public void ReportInfo(string message)
    {
        Report("Info", message);
    }

    public void ReportWarning(string message)
    {
        Report("Warning", message);
    }

    private void Report(string severity, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(severity);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        lock (_gate)
        {
            _latestSeverity = severity;
            _latestMessage = message;
            _lastUpdatedAt = DateTimeOffset.UtcNow;
        }

        DiagnosticsChanged?.Invoke(this, EventArgs.Empty);
    }
}
