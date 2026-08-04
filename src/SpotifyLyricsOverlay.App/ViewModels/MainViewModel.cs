using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SpotifyLyricsOverlay.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    public string ApplicationName { get; } = "Spotify Lyrics Overlay";

    public string StatusMessage { get; } = "Application initialized successfully.";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
