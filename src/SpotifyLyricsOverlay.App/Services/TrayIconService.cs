using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using SpotifyLyricsOverlay.App.Services.Lyrics;

namespace SpotifyLyricsOverlay.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly IOverlayWindowService _overlayWindowService;
    private readonly ILyricsSynchronizationService _lyricsSynchronizationService;
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _showLyricsMenuItem;
    private readonly ToolStripMenuItem _hideLyricsMenuItem;
    private readonly ToolStripMenuItem _pauseResumeUpdatesMenuItem;
    private bool _isDisposed;

    public TrayIconService(
        IOverlayWindowService overlayWindowService,
        ILyricsSynchronizationService lyricsSynchronizationService)
    {
        _overlayWindowService = overlayWindowService ?? throw new ArgumentNullException(nameof(overlayWindowService));
        _lyricsSynchronizationService = lyricsSynchronizationService ?? throw new ArgumentNullException(nameof(lyricsSynchronizationService));

        _showLyricsMenuItem = new ToolStripMenuItem("Show Lyrics", null, (_, _) => ShowLyricsRequested?.Invoke(this, EventArgs.Empty));
        _hideLyricsMenuItem = new ToolStripMenuItem("Hide Lyrics", null, (_, _) => HideLyricsRequested?.Invoke(this, EventArgs.Empty));
        var openControlWindowMenuItem = new ToolStripMenuItem("Open Control Window", null, (_, _) => OpenControlWindowRequested?.Invoke(this, EventArgs.Empty));
        _pauseResumeUpdatesMenuItem = new ToolStripMenuItem("Pause Overlay Updates", null, (_, _) => ToggleOverlayUpdatesRequested?.Invoke(this, EventArgs.Empty));
        var settingsMenuItem = new ToolStripMenuItem("Settings", null, (_, _) => OpenControlWindowRequested?.Invoke(this, EventArgs.Empty));
        var exitMenuItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.AddRange(
        [
            _showLyricsMenuItem,
            _hideLyricsMenuItem,
            openControlWindowMenuItem,
            _pauseResumeUpdatesMenuItem,
            settingsMenuItem,
            new ToolStripSeparator(),
            exitMenuItem
        ]);
        contextMenu.Opening += (_, _) => RefreshMenuState();

        _notifyIcon = new NotifyIcon
        {
            ContextMenuStrip = contextMenu,
            Icon = SystemIcons.Application,
            Text = "Spotify Lyrics Overlay",
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => OpenControlWindowRequested?.Invoke(this, EventArgs.Empty);
        _overlayWindowService.VisibilityChanged += OnOverlayVisibilityChanged;
        RefreshMenuState();
    }

    public event EventHandler? ShowLyricsRequested;

    public event EventHandler? HideLyricsRequested;

    public event EventHandler? OpenControlWindowRequested;

    public event EventHandler? ToggleOverlayUpdatesRequested;

    public event EventHandler? ExitRequested;

    public void ShowBalloonTip(string title, string message)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.ShowBalloonTip(2500);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _overlayWindowService.VisibilityChanged -= OnOverlayVisibilityChanged;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
    }

    private void OnOverlayVisibilityChanged(object? sender, EventArgs e)
    {
        RefreshMenuState();
    }

    private void RefreshMenuState()
    {
        _showLyricsMenuItem.Enabled = !_overlayWindowService.IsVisible;
        _hideLyricsMenuItem.Enabled = _overlayWindowService.IsVisible;
        _pauseResumeUpdatesMenuItem.Text = _lyricsSynchronizationService.IsPaused
            ? "Resume Overlay Updates"
            : "Pause Overlay Updates";
    }
}
