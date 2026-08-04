using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SpotifyLyricsOverlay.App.Models;
using SpotifyLyricsOverlay.App.ViewModels;

namespace SpotifyLyricsOverlay.App.Views;

public partial class LyricsOverlayWindow : Window
{
    public LyricsOverlayWindow()
    {
        InitializeComponent();
    }

    private void OnOverlayMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed
            || IsPositionLocked()
            || IsInteractiveInput(e.OriginalSource as DependencyObject))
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

    private void OnWindowKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Escape
            || DataContext is not LyricsOverlayViewModel viewModel
            || !viewModel.HideOverlayCommand.CanExecute(null))
        {
            return;
        }

        viewModel.HideOverlayCommand.Execute(null);
        e.Handled = true;
    }

    private static bool IsInteractiveInput(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is System.Windows.Controls.Button or Thumb)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private bool IsPositionLocked()
    {
        return DataContext is LyricsOverlayViewModel viewModel
            && viewModel.Settings.IsOverlayPositionLocked;
    }
}
