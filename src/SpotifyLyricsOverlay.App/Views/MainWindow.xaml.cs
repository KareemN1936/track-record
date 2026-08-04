using System.Windows;
using SpotifyLyricsOverlay.App.ViewModels;

namespace SpotifyLyricsOverlay.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}
