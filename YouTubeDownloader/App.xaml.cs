using System.Windows;

namespace YouTubeDownloader;

/// <summary>
/// כיתת היישום הראשית.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // מניעת סגירת היישום כאשר חלון הראשי נסגר באופן לא צפוי
        ShutdownMode = ShutdownMode.OnMainWindowClose;

        // לוודא שספריית ההורדות קיימת
        try
        {
            var appData = System.IO.Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                "YouTubeDownloader");
            System.IO.Directory.CreateDirectory(appData);
        }
        catch
        {
            // התיקייה תיווצר מאוחר יותר בעת הצורך
        }
    }
}
