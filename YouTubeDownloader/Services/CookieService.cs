using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace YouTubeDownloader.Services;

/// <summary>
_ מטפל בייבוא קוקיז מקובץ מסוג Netscape (cookies.txt) או מדפדפן מותקן.
_ yt-dlp תומך ישירות בפורמט זה ובמשיכת קוקיז מכרום, אדג' ופיירפוקס.
/// </summary>
public class CookieService
{
    private readonly string _appDataDir;
    private readonly string _cookiesFilePath;

    public CookieService()
    {
        _appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YouTubeDownloader");
        Directory.CreateDirectory(_appDataDir);
        _cookiesFilePath = Path.Combine(_appDataDir, "cookies.txt");
    }

    public string CookiesFilePath => _cookiesFilePath;
    public bool HasCookies => File.Exists(_cookiesFilePath) && new FileInfo(_cookiesFilePath).Length > 0;

    /// <summary>
    _ מייבא קובץ cookies.txt לאחר ולידציה בסיסית של פורמט NetScape.
    /// </summary>
    public (bool Success, string Message) ImportFromFile(string sourceFilePath)
    {
        if (!File.Exists(sourceFilePath))
            return (false, "הקובץ שצוין לא נמצא.");

        try
        {
            var lines = File.ReadAllLines(sourceFilePath);
            int validLines = 0;
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("#") || trimmed.Length == 0) continue;
                var parts = trimmed.Split('\t');
                if (parts.Length >= 7) validLines++;
            }

            if (validLines == 0)
                return (false, "לא נמצאו שורות קוקיז תקינות בפורמט NetScape בקובץ.");

            File.Copy(sourceFilePath, _cookiesFilePath, overwrite: true);
            return (true, $"הקובץ יובא בהצלחה ({validLines} רשומות קוקיז).");
        }
        catch (Exception ex)
        {
            return (false, $"שגיאה בייבוא הקובץ: {ex.Message}");
        }
    }

    /// <summary>
    _ מוחק את קובץ הקוקיז המאוחסן.
    /// </summary>
    public void Clear()
    {
        try
        {
            if (File.Exists(_cookiesFilePath)) File.Delete(_cookiesFilePath);
        }
        catch { /* נשתוק בשגיאת מחיקה */ }
    }

    /// <summary>
    _ מחזיר רשימת דפדפנים ש־yt-dlp יכול לשלוף מהם קוקיז ואשר מותקנים במערכת.
    /// </summary>
    public List<string> DetectAvailableBrowsers()
    {
        var result = new List<string>();

        // בדיקת קיום פרופיל של הדפדפן בתיקיית המשתמש המקומית והנדידה
        var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        var checks = new Dictionary<string, string[]>
        {
            { "chrome", new[]
            {
                Path.Combine(localApp, @"Google\Chrome\User Data"),
                Path.Combine(localApp, @"Chromium\User Data")
            }},
            { "edge", new[]
            {
                Path.Combine(localApp, @"Microsoft\Edge\User Data"),
                Path.Combine(localApp, @"Microsoft\Edge Dev\User Data"),
                Path.Combine(localApp, @"Microsoft\Edge Beta\User Data")
            }},
            { "firefox", new[]
            {
                Path.Combine(roaming, @"Mozilla\Firefox\Profiles"),
                Path.Combine(localApp, @"Mozilla\Firefox\Profiles")
            }}
        };

        foreach (var (browser, paths) in checks)
        {
            foreach (var p in paths)
            {
                if (Directory.Exists(p))
                {
                    result.Add(browser);
                    break;
                }
            }
        }

        return result;
    }

    /// <summary>
    _ מייצר את המחרוזת שיש להעביר ל־yt-dlp עבור ייבוא מדפדפן.
    /// מותיר ריק אם לא נבחר דפדפן או קובץ.
    /// </summary>
    public string GetYtDlpCookieArg(string? selectedBrowser, bool useCookieFile)
    {
        if (useCookieFile && HasCookies) return _cookiesFilePath;
        if (!string.IsNullOrWhiteSpace(selectedBrowser)) return $"browser:{selectedBrowser.Trim()}";
        return string.Empty;
    }

    /// <summary>
    _ בודק האם מחרוזת נראית כקובץ cookies.txt תקין (ולידציה קלה).
    /// </summary>
    public static bool LooksLikeCookieFile(string path)
    {
        if (!File.Exists(path)) return false;
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                var t = line.Trim();
                if (t.Length == 0 || t.StartsWith("#")) continue;
                var parts = t.Split('\t');
                if (parts.Length >= 7) return true;
            }
        }
        catch { return false; }
        return false;
    }
}
