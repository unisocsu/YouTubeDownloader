using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using YouTubeDownloader.Models;

namespace YouTubeDownloader.Services;

/// <summary>
_ עוטף את כלי השורת פקודה yt-dlp:
_ הורדה אוטומטית של הקובץ הרצה בפעם הראשונה,
_ אחזור מידע על וידאו,
_ רשימת פריטים בפלייליסט/ערוץ,
_ ביצוע הורדה עם דיווח התקדמות בזמן אמת.
/// </summary>
public class YtDlpService : IDisposable
{
    private static readonly Regex PercentRegex = new(@"\[download\]\s*(?<pct>\d+(?:\.\d+)?)%", RegexOptions.Compiled);
    private static readonly Regex SpeedRegex = new(@"at\s+(?<speed>[\d.,]+(?:\s*(?:KiB|MiB|GiB|B))?/s)", RegexOptions.Compiled);
    private static readonly Regex EtaRegex = new(@"ETA\s+(?<eta>\S+)", RegexOptions.Compiled);

    private readonly string _appDataDir;
    private readonly string _ytDlpPath;
    private readonly List<Process> _activeProcesses = new();
    private readonly object _lock = new();

    public YtDlpService()
    {
        _appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YouTubeDownloader");
        Directory.CreateDirectory(_appDataDir);
        _ytDlpPath = Path.Combine(_appDataDir, "yt-dlp.exe");
    }

    public string YtDlpPath => _ytDlpPath;
    public bool IsYtDlpAvailable => File.Exists(_ytDlpPath);
    public int ActiveDownloads => _activeProcesses.Count;

    /// <summary>
    _ מוריד את yt-dlp.exe מגיטהאב אם הוא עדיין לא קיים באופן מקומי.
    /// </summary>
    public async Task<bool> EnsureYtDlpAsync(IProgress<string>? status = null, CancellationToken ct = default)
    {
        try
        {
            if (File.Exists(_ytDlpPath)) return true;

            status?.Report("מוריד את מנוע ההורדה yt-dlp בפעם הראשונה...");
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("YouTubeDownloader", "1.0"));

            const string releaseUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
            using var response = await client.GetAsync(releaseUrl, ct);
            response.EnsureSuccessStatusCode();

            using var fs = File.Create(_ytDlpPath);
            await response.Content.CopyToAsync(fs, 81920, ct);

            status?.Report("המנוע yt-dlp הורד בהצלחה.");
            return true;
        }
        catch (Exception ex)
        {
            status?.Report($"שגיאה בהורדת המנוע: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    _ מריץ את yt-dlp ומחזיר את הפלט הסטנדרטי כמחרוזת.
    /// </summary>
    private async Task<string> RunAndCaptureAsync(IEnumerable<string> arguments, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _ytDlpPath,
            Arguments = string.Join(" ", arguments),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8
        };

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("לא ניתן להריץ את yt-dlp");
        var output = await process.StandardOutput.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        return output;
    }

    /// <summary>
    _ מאחזר מידע על וידאו בודד בפורמט JSON דרך --dump-json.
    /// </summary>
    public async Task<VideoInfo?> GetVideoInfoAsync(string url, string? cookieArg = null, CancellationToken ct = default)
    {
        var args = new List<string> { "--dump-json", "--no-playlist" };
        AddCookieArgs(args, cookieArg);
        args.Add(url);

        var json = await RunAndCaptureAsync(args, ct);
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            return JsonSerializer.Deserialize<VideoInfo>(json);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    _ מחזיר רשימת פריטים (מצב שטוח) מפלייליסט או ערוץ דרך --flat-playlist.
    /// </summary>
    public async Task<List<PlaylistEntry>> ListPlaylistAsync(string url, string? cookieArg = null, CancellationToken ct = default)
    {
        var args = new List<string> { "--dump-json", "--flat-playlist", "--no-warnings" };
        AddCookieArgs(args, cookieArg);
        args.Add(url);

        var json = await RunAndCaptureAsync(args, ct);
        var entries = new List<PlaylistEntry>();

        if (string.IsNullOrWhiteSpace(json)) return entries;

        using var reader = new StringReader(json);
        string? line;
        while ((line = await reader.ReadLineAsync(ct)) != null)
        {
            line = line.Trim();
            if (line.Length == 0) continue;
            try
            {
                var entry = JsonSerializer.Deserialize<PlaylistEntry>(line);
                if (entry != null) entries.Add(entry);
            }
            catch
            {
                // שורות לא תקינות מתעלמות
            }
        }

        return entries;
    }

    /// <summary>
    _ מבצע הורדה של וידאו/פלייליסט עם דיווח התקדמות לפריט.
    /// </summary>
    public async Task<(bool Success, string FilePath, string Error)> DownloadAsync(
        string url,
        string outputDir,
        string formatSelector,
        bool audioOnly,
        string? cookieArg,
        DownloadItem item,
        string outputFormat = "MP4",
        bool includePlaylist = false,
        CancellationToken ct = default)
    {
        Directory.CreateDirectory(outputDir);

        var args = new List<string>();
        if (!includePlaylist)
            args.Add("--no-playlist");

        args.AddRange(new[]
        {
            "-f", formatSelector,
            "--output", Path.Combine(outputDir, "%(title)s.%(ext)s"),
            "--new-line",
            "--progress"
        });

        if (!audioOnly)
        {
            var mergeFormat = outputFormat switch
            {
                "MKV" => "mkv",
                "WebM" => "webm",
                _ => "mp4"
            };
            args.AddRange(new[] { "--merge-output-format", mergeFormat });
        }

        if (audioOnly)
        {
            args.AddRange(new[]
            {
                "--extract-audio",
                "--audio-format", "mp3",
                "--audio-quality", "0"
            });
        }

        AddCookieArgs(args, cookieArg);
        args.Add(url);

        var psi = new ProcessStartInfo
        {
            FileName = _ytDlpPath,
            Arguments = string.Join(" ", args),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8
        };

        Process? process;
        lock (_lock)
        {
            if (_activeProcesses.Count >= 5)
                return (false, string.Empty, "הגעת למגבלת ההורדות המקבילות (5).");
            process = Process.Start(psi);
            if (process == null) return (false, string.Empty, "לא ניתן להפעיל את yt-dlp");
            _activeProcesses.Add(process);
        }

        item.Status = DownloadStatus.Downloading;
        string filePath = string.Empty;
        string error = string.Empty;
        bool success = false;

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var stderrReader = process.StandardError;

            while (!cts.Token.IsCancellationRequested && !process.HasExited)
            {
                string? line = await stderrReader.ReadLineAsync(cts.Token);
                if (line == null) break;

                ParseProgressLine(line, item);

                if (line.Contains("[ffmpeg]") || line.Contains("has already been downloaded"))
                {
                    // ננסה לאתר את הנתיב הסופי בהודעת מיזוג/העברה
                }
            }

            await process.WaitForExitAsync(cts.Token);

            if (cts.Token.IsCancellationRequested)
            {
                try { process.Kill(); } catch { }
                item.Status = DownloadStatus.Cancelled;
                return (false, filePath, "ההורדה בוטלה");
            }

            success = process.ExitCode == 0;
            if (!success)
            {
                error = await process.StandardError.ReadToEndAsync(cts.Token);
                if (string.IsNullOrWhiteSpace(error)) error = $"היישום סיים עם קוד שגיאה {process.ExitCode}";
                item.Status = DownloadStatus.Failed;
                item.ErrorMessage = error;
            }
            else
            {
                item.Status = DownloadStatus.Completed;
                item.Progress = 100;
            }
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(); } catch { }
            item.Status = DownloadStatus.Cancelled;
            return (false, filePath, "ההורדה בוטלה");
        }
        catch (Exception ex)
        {
            item.Status = DownloadStatus.Failed;
            item.ErrorMessage = ex.Message;
            return (false, filePath, ex.Message);
        }
        finally
        {
            lock (_lock)
            {
                _activeProcesses.Remove(process);
            }
            process.Dispose();
        }

        return (success, filePath, error);
    }

    public void CancelAll()
    {
        lock (_lock)
        {
            foreach (var p in _activeProcesses)
            {
                try { if (!p.HasExited) p.Kill(); } catch { }
            }
            _activeProcesses.Clear();
        }
    }

    private void AddCookieArgs(List<string> args, string? cookieArg)
    {
        if (string.IsNullOrWhiteSpace(cookieArg)) return;
        if (cookieArg.StartsWith("browser:", StringComparison.OrdinalIgnoreCase))
        {
            var browser = cookieArg.Substring("browser:".Length).Trim();
            args.Add("--cookies-from-browser");
            args.Add(browser);
        }
        else
        {
            args.Add("--cookies");
            args.Add(cookieArg);
        }
    }

    private void ParseProgressLine(string line, DownloadItem item)
    {
        var m = PercentRegex.Match(line);
        if (m.Success && double.TryParse(m.Groups["pct"].Value, out var pct))
            item.Progress = (int)Math.Round(pct);

        var sm = SpeedRegex.Match(line);
        if (sm.Success)
            item.SpeedText = sm.Groups["speed"].Value;

        var em = EtaRegex.Match(line);
        if (em.Success)
            item.EtaText = em.Groups["eta"].Value;
    }

    public void Dispose()
    {
        CancelAll();
        GC.SuppressFinalize(this);
    }
}
