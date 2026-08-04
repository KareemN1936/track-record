namespace SpotifyLyricsOverlay.App.Services;

public interface IOverlayWindowService
{
    event EventHandler? VisibilityChanged;

    bool IsVisible { get; }

    void Show();

    void Hide();

    void Toggle();

    void ResetLayout();

    void SaveSettings();

    void Shutdown();
}
