using System.ComponentModel;
using SpotifyLyricsOverlay.App.ViewModels;
using SpotifyLyricsOverlay.App.Views;

namespace SpotifyLyricsOverlay.App.Services;

public sealed class OverlayWindowService : IOverlayWindowService
{
    private LyricsOverlayWindow? _overlayWindow;
    private LyricsOverlayViewModel? _overlayViewModel;
    private bool _isShuttingDown;

    public event EventHandler? VisibilityChanged;

    public bool IsVisible => _overlayWindow?.IsVisible == true;

    public void Show()
    {
        EnsureWindow();

        if (_overlayWindow is null)
        {
            return;
        }

        if (!IsVisible)
        {
            _overlayWindow.Show();
            RaiseVisibilityChanged();
        }

        _overlayWindow.Activate();
    }

    public void Hide()
    {
        if (_overlayWindow is null || !IsVisible)
        {
            return;
        }

        _overlayWindow.Hide();
        RaiseVisibilityChanged();
    }

    public void Toggle()
    {
        if (IsVisible)
        {
            Hide();
            return;
        }

        Show();
    }

    public void Shutdown()
    {
        _isShuttingDown = true;

        if (_overlayWindow is not null)
        {
            _overlayWindow.Closing -= OnOverlayWindowClosing;
            _overlayWindow.Closed -= OnOverlayWindowClosed;
            _overlayWindow.Close();
            _overlayWindow = null;
        }

        _overlayViewModel = null;
        RaiseVisibilityChanged();
    }

    private void EnsureWindow()
    {
        if (_overlayWindow is not null)
        {
            return;
        }

        _isShuttingDown = false;
        _overlayViewModel = new LyricsOverlayViewModel(this);
        _overlayWindow = new LyricsOverlayWindow
        {
            DataContext = _overlayViewModel
        };

        _overlayWindow.Closing += OnOverlayWindowClosing;
        _overlayWindow.Closed += OnOverlayWindowClosed;
    }

    private void OnOverlayWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_isShuttingDown)
        {
            return;
        }

        e.Cancel = true;
        Hide();
    }

    private void OnOverlayWindowClosed(object? sender, EventArgs e)
    {
        if (_overlayWindow is not null)
        {
            _overlayWindow.Closing -= OnOverlayWindowClosing;
            _overlayWindow.Closed -= OnOverlayWindowClosed;
        }

        _overlayWindow = null;
        _overlayViewModel = null;
        RaiseVisibilityChanged();
    }

    private void RaiseVisibilityChanged()
    {
        VisibilityChanged?.Invoke(this, EventArgs.Empty);
    }
}
