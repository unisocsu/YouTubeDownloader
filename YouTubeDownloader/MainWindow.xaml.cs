using System.Windows;
using YouTubeDownloader.ViewModels;

namespace YouTubeDownloader;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var viewModel = new MainViewModel();
        DataContext = viewModel;
        Closed += (_, _) =>
        {
            viewModel.Dispose();
        };
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _ = ((MainViewModel)DataContext).EnsureYtDlpAsync();
    }
}
