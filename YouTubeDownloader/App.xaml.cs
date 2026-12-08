using System.Windows;

namespace YouTubeDownloader;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        try
        {
            var appData = System.IO.Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                "YouTubeDownloader");
            System.IO.Directory.CreateDirectory(appData);
        }
        catch { }
    }
}
