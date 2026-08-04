using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using SpotifyLyricsOverlay.App.Helpers;
using SpotifyLyricsOverlay.App.Services;

namespace SpotifyLyricsOverlay.App.ViewModels;

public sealed class LyricsOverlayViewModel : INotifyPropertyChanged
{
    private readonly IOverlayWindowService _overlayWindowService;

    public LyricsOverlayViewModel(IOverlayWindowService overlayWindowService, OverlaySettingsViewModel settings)
    {
        _overlayWindowService = overlayWindowService ?? throw new ArgumentNullException(nameof(overlayWindowService));
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        HideOverlayCommand = new RelayCommand(_ => _overlayWindowService.Hide());
    }

    public string PreviousLine { get; } = "Previous lyric line";

    public string CurrentLine { get; } = "Current lyric line";

    public string NextLine { get; } = "Next lyric line";

    public string TrackTitle { get; } = "Waiting for Spotify";

    public string ArtistName { get; } = "No active artist";

    public OverlaySettingsViewModel Settings { get; }

    public ICommand HideOverlayCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
