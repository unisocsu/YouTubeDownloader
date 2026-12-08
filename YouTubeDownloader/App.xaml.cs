using System.Windows;

namespace YouTubeDownloader;

/// <summary>
Main application class.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Prevent the application from closing when the main window closes unexpectedly
        ShutdownMode = ShutdownMode.OnMainWindowClose;

        // Ensure the downloads directory exists
        try
        {
            var appData = System.IO.Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                "YouTubeDownloader");
            System.IO.Directory.CreateDirectory(appData);
        }
        catch
        {
            // The directory will be created later when needed
        }
    }
}
