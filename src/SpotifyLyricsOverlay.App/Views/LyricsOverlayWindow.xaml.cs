using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SpotifyLyricsOverlay.App.Models;

namespace SpotifyLyricsOverlay.App.Views;

public partial class LyricsOverlayWindow : Window
{
    public LyricsOverlayWindow()
    {
        InitializeComponent();
    }

    private void OnOverlayMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || IsInteractiveInput(e.OriginalSource as DependencyObject))
        {
            return;
        }

        DragMove();
    }

    private void OnResizeThumbDragDelta(object sender, DragDeltaEventArgs e)
    {
        Width = AppSettings.ClampFinite(
            Width + e.HorizontalChange,
            AppSettings.MinOverlayWidth,
            AppSettings.MaxOverlayWidth,
            AppSettings.DefaultOverlayWidth);

        Height = AppSettings.ClampFinite(
            Height + e.VerticalChange,
            AppSettings.MinOverlayHeight,
            AppSettings.MaxOverlayHeight,
            AppSettings.DefaultOverlayHeight);
    }

    private static bool IsInteractiveInput(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Button or Thumb)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }
}
