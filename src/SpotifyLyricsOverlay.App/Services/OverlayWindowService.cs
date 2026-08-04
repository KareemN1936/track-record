using System.ComponentModel;
using System.Windows;
using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.Services.Lyrics;
using SpotifyLyricsOverlay.App.Services.Media;
using SpotifyLyricsOverlay.App.ViewModels;
using SpotifyLyricsOverlay.App.Views;

namespace SpotifyLyricsOverlay.App.Services;

public sealed class OverlayWindowService : IOverlayWindowService
{
    private const double MinimumVisibleWidth = 100;
    private const double MinimumVisibleHeight = 80;

    private readonly ISettingsService _settingsService;
    private readonly OverlaySettingsViewModel _settings;
    private readonly IMediaSessionService _mediaSessionService;
    private readonly ILyricsLookupService _lyricsLookupService;
    private readonly ILyricsSynchronizationService _lyricsSynchronizationService;
    private LyricsOverlayWindow? _overlayWindow;
    private LyricsOverlayViewModel? _overlayViewModel;
    private bool _isShuttingDown;
    private bool _isApplyingLayout;

    public OverlayWindowService(
        ISettingsService settingsService,
        OverlaySettingsViewModel settings,
        IMediaSessionService mediaSessionService,
        ILyricsLookupService lyricsLookupService,
        ILyricsSynchronizationService lyricsSynchronizationService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _lyricsLookupService = lyricsLookupService ?? throw new ArgumentNullException(nameof(lyricsLookupService));
        _lyricsSynchronizationService = lyricsSynchronizationService ?? throw new ArgumentNullException(nameof(lyricsSynchronizationService));
        _settings.PropertyChanged += OnSettingsPropertyChanged;
    }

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
            SaveSettings();
            return;
        }

        CaptureWindowLayout();
        _overlayWindow.Hide();
        SaveSettings();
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

    public void ResetLayout()
    {
        _settings.ResetAppearance();
        _settings.ResetLayout();

        if (_overlayWindow is not null)
        {
            ApplySettingsLayout(_overlayWindow, forceCenter: true);
            CaptureWindowLayout();
        }

        SaveSettings();
    }

    public void SaveSettings()
    {
        CaptureWindowLayout();
        _settingsService.Save(_settings.ToModel());
    }

    public void Shutdown()
    {
        _isShuttingDown = true;
        SaveSettings();

        if (_overlayWindow is not null)
        {
            UnsubscribeWindowEvents(_overlayWindow);
            _overlayWindow.Close();
            _overlayWindow = null;
        }

        _overlayViewModel?.Dispose();
        _overlayViewModel = null;
        _settings.PropertyChanged -= OnSettingsPropertyChanged;
        RaiseVisibilityChanged();
    }

    private void EnsureWindow()
    {
        if (_overlayWindow is not null)
        {
            return;
        }

        _isShuttingDown = false;
        _overlayViewModel = new LyricsOverlayViewModel(
            this,
            _settings,
            _mediaSessionService,
            _lyricsLookupService,
            _lyricsSynchronizationService);
        _overlayWindow = new LyricsOverlayWindow
        {
            DataContext = _overlayViewModel
        };

        ApplySettingsLayout(_overlayWindow, forceCenter: false);
        ApplyClickThroughSetting();
        SubscribeWindowEvents(_overlayWindow);
    }

    private void ApplySettingsLayout(LyricsOverlayWindow window, bool forceCenter)
    {
        _isApplyingLayout = true;

        try
        {
            window.Width = _settings.OverlayWidth;
            window.Height = _settings.OverlayHeight;

            if (!forceCenter && TryApplySavedPosition(window))
            {
                return;
            }

            CenterOnPrimaryScreen(window);
        }
        finally
        {
            _isApplyingLayout = false;
        }
    }

    private bool TryApplySavedPosition(Window window)
    {
        if (!_settings.OverlayLeft.HasValue || !_settings.OverlayTop.HasValue)
        {
            return false;
        }

        var left = _settings.OverlayLeft.Value;
        var top = _settings.OverlayTop.Value;
        if (!double.IsFinite(left) || !double.IsFinite(top))
        {
            return false;
        }

        var candidateBounds = new Rect(left, top, window.Width, window.Height);
        if (!HasUsableVirtualDesktopIntersection(candidateBounds))
        {
            return false;
        }

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = left;
        window.Top = top;
        return true;
    }

    private static bool HasUsableVirtualDesktopIntersection(Rect windowBounds)
    {
        var virtualDesktopBounds = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        var visibleBounds = Rect.Intersect(windowBounds, virtualDesktopBounds);
        return !visibleBounds.IsEmpty
            && visibleBounds.Width >= MinimumVisibleWidth
            && visibleBounds.Height >= MinimumVisibleHeight;
    }

    private void CenterOnPrimaryScreen(Window window)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = SystemParameters.WorkArea.Left + ((SystemParameters.WorkArea.Width - window.Width) / 2);
        window.Top = SystemParameters.WorkArea.Top + ((SystemParameters.WorkArea.Height - window.Height) / 2);
        CaptureWindowLayout(window);
    }

    private void CaptureWindowLayout()
    {
        if (_overlayWindow is not null)
        {
            CaptureWindowLayout(_overlayWindow);
        }
    }

    private void CaptureWindowLayout(Window window)
    {
        _settings.OverlayWidth = window.Width;
        _settings.OverlayHeight = window.Height;
        _settings.OverlayLeft = window.Left;
        _settings.OverlayTop = window.Top;
    }

    private void SubscribeWindowEvents(LyricsOverlayWindow window)
    {
        window.Closing += OnOverlayWindowClosing;
        window.Closed += OnOverlayWindowClosed;
        window.LocationChanged += OnOverlayWindowLocationChanged;
        window.SizeChanged += OnOverlayWindowSizeChanged;
    }

    private void UnsubscribeWindowEvents(LyricsOverlayWindow window)
    {
        window.Closing -= OnOverlayWindowClosing;
        window.Closed -= OnOverlayWindowClosed;
        window.LocationChanged -= OnOverlayWindowLocationChanged;
        window.SizeChanged -= OnOverlayWindowSizeChanged;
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
            UnsubscribeWindowEvents(_overlayWindow);
        }

        _overlayWindow = null;
        _overlayViewModel?.Dispose();
        _overlayViewModel = null;
        RaiseVisibilityChanged();
    }

    private void OnOverlayWindowLocationChanged(object? sender, EventArgs e)
    {
        if (_isApplyingLayout || sender is not Window window)
        {
            return;
        }

        CaptureWindowLayout(window);
    }

    private void OnOverlayWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_isApplyingLayout || sender is not Window window)
        {
            return;
        }

        CaptureWindowLayout(window);
    }

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OverlaySettingsViewModel.IsClickThroughEnabled))
        {
            ApplyClickThroughSetting();
            SaveSettings();
        }
        else if (e.PropertyName is nameof(OverlaySettingsViewModel.IsAlwaysOnTop)
            or nameof(OverlaySettingsViewModel.IsOverlayPositionLocked)
            or nameof(OverlaySettingsViewModel.SynchronizationOffsetMilliseconds))
        {
            SaveSettings();
        }
    }

    private void ApplyClickThroughSetting()
    {
        if (_overlayWindow is not null)
        {
            WindowInteropHelpers.SetClickThrough(_overlayWindow, _settings.IsClickThroughEnabled);
        }
    }

    private void RaiseVisibilityChanged()
    {
        VisibilityChanged?.Invoke(this, EventArgs.Empty);
    }
}
