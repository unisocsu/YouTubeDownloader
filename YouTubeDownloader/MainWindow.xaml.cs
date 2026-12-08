using System.Windows;
using YouTubeDownloader.ViewModels;

namespace YouTubeDownloader;

/// <summary>
/// חלון הראשי של תוכנת ההורדה מיוטיוב.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // יצירת מודל הצמה וקישורו למסגרת הנתונים של החלון
        var viewModel = new MainViewModel();
        DataContext = viewModel;

        // סגירת היישום בסגירת החלון
        Closed += (_, _) =>
        {
            viewModel.Dispose();
        };
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        // התחלת בדיקה והורדה של yt-dlp ברקע
        _ = ((MainViewModel)DataContext).EnsureYtDlpAsync();
    }
}
