using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Services;

namespace SpotifyLyricsOverlay.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IOverlayWindowService _overlayWindowService;

    public MainViewModel(IOverlayWindowService overlayWindowService, OverlaySettingsViewModel overlaySettings)
    {
        _overlayWindowService = overlayWindowService ?? throw new ArgumentNullException(nameof(overlayWindowService));
        OverlaySettings = overlaySettings ?? throw new ArgumentNullException(nameof(overlaySettings));
        _overlayWindowService.VisibilityChanged += OnOverlayVisibilityChanged;
        ToggleOverlayCommand = new RelayCommand(_ => ToggleOverlay());
        ResetOverlayLayoutCommand = new RelayCommand(_ => _overlayWindowService.ResetLayout());
    }

    public string ApplicationName { get; } = "Spotify Lyrics Overlay";

    public string StatusMessage { get; } = "Application initialized successfully.";

    public ICommand ToggleOverlayCommand { get; }

    public ICommand ResetOverlayLayoutCommand { get; }

    public OverlaySettingsViewModel OverlaySettings { get; }

    public string OverlayButtonText => _overlayWindowService.IsVisible ? "Hide Lyrics" : "Show Lyrics";

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Dispose()
    {
        _overlayWindowService.VisibilityChanged -= OnOverlayVisibilityChanged;
    }

    private void ToggleOverlay()
    {
        _overlayWindowService.Toggle();
        OnPropertyChanged(nameof(OverlayButtonText));
    }

    private void OnOverlayVisibilityChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(OverlayButtonText));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
