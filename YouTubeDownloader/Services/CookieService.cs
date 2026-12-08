using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace YouTubeDownloader.Services;

/// <summary>
Handles cookie import from Netscape format files or installed browsers.
yt-dlp supports this format and can extract cookies from Chrome, Edge, and Firefox.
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
    Imports cookies.txt file with basic NetScape format validation.
    /// </summary>
    public (bool Success, string Message) ImportFromFile(string sourceFilePath)
    {
        if (!File.Exists(sourceFilePath))
            return (false, "The specified file was not found.");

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
                return (false, "No valid NetScape cookie records found in the file.");

            File.Copy(sourceFilePath, _cookiesFilePath, overwrite: true);
            return (true, $"File imported successfully ({validLines} cookie records).");
        }
        catch (Exception ex)
        {
            return (false, $"Error importing file: {ex.Message}");
        }
    }

    /// <summary>
    Deletes the stored cookie file.
    /// </summary>
    public void Clear()
    {
        try
        {
            if (File.Exists(_cookiesFilePath)) File.Delete(_cookiesFilePath);
        }
        catch { /* Ignore deletion error */ }
    }

    /// <summary>
    Returns a list of browsers that yt-dlp can extract cookies from and are installed on the system.
    /// </summary>
    public List<string> DetectAvailableBrowsers()
    {
        var result = new List<string>();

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
    Generates the string to pass to yt-dlp for importing from browser.
    /// Returns empty if no browser or file is selected.
    /// </summary>
    public string GetYtDlpCookieArg(string? selectedBrowser, bool useCookieFile)
    {
        if (useCookieFile && HasCookies) return _cookiesFilePath;
        if (!string.IsNullOrWhiteSpace(selectedBrowser)) return $"browser:{selectedBrowser.Trim()}";
        return string.Empty;
    }

    /// <summary>
    Checks if a string looks like a valid cookies.txt file.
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
