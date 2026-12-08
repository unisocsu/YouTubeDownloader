using System.Windows;
using YouTubeDownloader.ViewModels;

namespace YouTubeDownloader;

/// <summary>
Main window of the YouTube downloader application.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Create view model and bind to window data context
        var viewModel = new MainViewModel();
        DataContext = viewModel;

        // Close application when window closes
        Closed += (_, _) =>
        {
            viewModel.Dispose();
        };
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        // Start yt-dlp check and download in background
        _ = ((MainViewModel)DataContext).EnsureYtDlpAsync();
    }
}
