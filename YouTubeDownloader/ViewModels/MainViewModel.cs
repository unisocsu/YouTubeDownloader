using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using YouTubeDownloader.Commands;
using YouTubeDownloader.Models;
using YouTubeDownloader.Services;

namespace YouTubeDownloader.ViewModels;

/// <summary>
Main view model of the application. Manages shared state across all screens,
the downloads list, persistent history, and download commands.
/// </summary>
public class MainViewModel : ViewModelBase
{
    private readonly YtDlpService _ytDlp;
    private readonly CookieService _cookie;
    private readonly SynchronizationContext _uiContext;
    private readonly CancellationTokenSource _globalCts = new();

    // Path to persistent download history file
    private readonly string _historyFilePath;

    public MainViewModel()
    {
        _ytDlp = new YtDlpService();
        _cookie = new CookieService();
        _uiContext = SynchronizationContext.Current ?? new SynchronizationContext();

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YouTubeDownloader");
        Directory.CreateDirectory(appData);
        _historyFilePath = Path.Combine(appData, "download_history.json");

        // Download quality options
        FormatOptions = new List<FormatOption>
        {
            new("Best quality (up to 1080p)", "bestvideo[height<=1080]+bestaudio/best[height<=1080]/best", false),
            new("Good quality (up to 720p)", "bestvideo[height<=720]+bestaudio/best[height<=720]/best", false),
            new("Best available (best)", "bestvideo+bestaudio/best", false),
            new("Audio only (MP3)", "bestaudio/best", true)
        };
        SelectedFormat = FormatOptions[0];

        // Output file format
        OutputFormats = new List<string> { "MP4", "MKV", "WebM", "MP3 (Audio)" };
        SelectedOutputFormat = OutputFormats[0];

        // Default download path
        DownloadPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "YouTubeDownloader");

        // Commands
        BrowseFolderCommand = new RelayCommand(_ => BrowseFolder());
        ImportCookiesFileCommand = new RelayCommand(_ => ImportCookiesFile());
        ClearCookiesCommand = new RelayCommand(_ => ClearCookies());
        StartDownloadCommand = new RelayCommand(async param => await StartDownloadAsync(param?.ToString() ?? "video"));
        CancelAllCommand = new RelayCommand(_ => CancelAllDownloads(), _ => _ytDlp.ActiveDownloads > 0 || Downloads.Any(d => d.IsCancellable));
        ClearCompletedCommand = new RelayCommand(_ => ClearCompleted(), _ => Downloads.Any(d => d.Status == DownloadStatus.Completed));
        ClearLogCommand = new RelayCommand(_ => LogEntries.Clear());
        OpenDownloadFolderCommand = new RelayCommand(_ => OpenDownloadFolder());
        TestCookiesCommand = new RelayCommand(async _ => await TestCookiesAsync());
        OpenHistoryFolderCommand = new RelayCommand(_ => OpenHistoryFolder());
        ClearHistoryCommand = new RelayCommand(_ => ClearHistory(), _ => DownloadHistory.Count > 0);

        // Load persistent history if it exists
        LoadHistory();
    }

    // ==================== General state ====================

    private string _url = string.Empty;
    public string Url
    {
        get => _url;
        set => SetProperty(ref _url, value);
    }

    /// <summary>
    Multiple URLs, each on a separate line (for bulk download at once).
    /// </summary>
    private string _urls = string.Empty;
    public string Urls
    {
        get => _urls;
        set => SetProperty(ref _urls, value);
    }

    private string _downloadPath;
    public string DownloadPath
    {
        get => _downloadPath;
        set => SetProperty(ref _downloadPath, value);
    }

    private FormatOption _selectedFormat;
    public FormatOption SelectedFormat
    {
        get => _selectedFormat;
        set => SetProperty(ref _selectedFormat, value);
    }

    public List<FormatOption> FormatOptions { get; }

    private bool _audioOnly;
    public bool AudioOnly
    {
        get => _audioOnly;
        set => SetProperty(ref _audioOnly, value);
    }

    private string _selectedOutputFormat;
    public string SelectedOutputFormat
    {
        get => _selectedOutputFormat;
        set => SetProperty(ref _selectedOutputFormat, value);
    }

    public List<string> OutputFormats { get; }

    private int _selectedTabIndex;
    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => SetProperty(ref _selectedTabIndex, value);
    }

    private string _statusMessage = "Ready";
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    public ObservableCollection<DownloadItem> Downloads { get; } = new();
    public ObservableCollection<DownloadItem> DownloadHistory { get; } = new();
    public ObservableCollection<string> LogEntries { get; } = new();

    // ==================== Cookies ====================

    private string _selectedBrowser = string.Empty;
    public string SelectedBrowser
    {
        get => _selectedBrowser;
        set => SetProperty(ref _selectedBrowser, value);
    }

    private bool _useCookieFile;
    public bool UseCookieFile
    {
        get => _useCookieFile;
        set => SetProperty(ref _useCookieFile, value);
    }

    public List<string> AvailableBrowsers { get; } = new();

    public bool CookieFileExists => _cookie.HasCookies;
    public string CookieFilePath => _cookie.CookiesFilePath;

    public string CookieStatusText
    {
        get
        {
            if (_cookie.HasCookies) return "Cookie file loaded and ready";
            if (!string.IsNullOrWhiteSpace(SelectedBrowser)) return $"Browser import: {SelectedBrowser}";
            return "No cookies - some videos may be blocked";
        }
    }

    public ICommand BrowseFolderCommand { get; }
    public ICommand ImportCookiesFileCommand { get; }
    public ICommand ClearCookiesCommand { get; }
    public ICommand StartDownloadCommand { get; }
    public ICommand CancelAllCommand { get; }
    public ICommand ClearCompletedCommand { get; }
    public ICommand ClearLogCommand { get; }
    public ICommand OpenDownloadFolderCommand { get; }
    public ICommand TestCookiesCommand { get; }
    public ICommand OpenHistoryFolderCommand { get; }
    public ICommand ClearHistoryCommand { get; }

    // ==================== Initialization ====================

    public async Task EnsureYtDlpAsync()
    {
        IsBusy = true;
        StatusMessage = "Checking download engine...";
        try
        {
            var ok = await _ytDlp.EnsureYtDlpAsync(new Progress<string>(s =>
            {
                _uiContext.Post(s => StatusMessage = s, null);
            }), _globalCts.Token);

            if (ok)
            {
                StatusMessage = "System ready for download";
                RefreshBrowsers();
            }
            else
            {
                StatusMessage = "Warning: download engine not available - downloads may fail";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Initialization error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RefreshBrowsers()
    {
        AvailableBrowsers.Clear();
        foreach (var b in _cookie.DetectAvailableBrowsers())
            AvailableBrowsers.Add(b);
        OnPropertyChanged(nameof(AvailableBrowsers));
        OnPropertyChanged(nameof(CookieStatusText));
    }

    // ==================== UI Helpers ====================

    private void BrowseFolder()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select target folder for downloads",
            CheckFileExists = false,
            CheckPathExists = true,
            FileName = "Select Folder",
            ValidateNames = false,
            DereferenceLinks = true
        };

        if (dialog.ShowDialog() == true)
        {
            var selected = dialog.FileName;
            var dir = Path.GetDirectoryName(selected);
            if (!string.IsNullOrEmpty(dir))
                DownloadPath = dir;
        }
    }

    private void ImportCookiesFile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select cookies.txt file",
            Filter = "Cookie file|cookies.txt|All files|*.*",
            Multiselect = false
        };
        if (dialog.ShowDialog() == true)
        {
            var (ok, msg) = _cookie.ImportFromFile(dialog.FileName);
            StatusMessage = msg;
            Log(ok ? $"Cookie import succeeded: {msg}" : $"Cookie import failed: {msg}");
            OnPropertyChanged(nameof(CookieFileExists));
            OnPropertyChanged(nameof(CookieStatusText));
            UseCookieFile = ok;
        }
    }

    private void ClearCookies()
    {
        _cookie.Clear();
        UseCookieFile = false;
        StatusMessage = "Cookies cleared";
        Log("Cookie clearing completed");
        OnPropertyChanged(nameof(CookieFileExists));
        OnPropertyChanged(nameof(CookieStatusText));
    }

    private async Task TestCookiesAsync()
    {
        var arg = _cookie.GetYtDlpCookieArg(SelectedBrowser, UseCookieFile);
        if (string.IsNullOrWhiteSpace(arg))
        {
            StatusMessage = "No cookie source selected for testing";
            return;
        }

        StatusMessage = "Checking cookie validity...";
        IsBusy = true;
        try
        {
            var info = await _ytDlp.GetVideoInfoAsync("https://www.youtube.com/watch?v=jNQXAC9IVRw", arg, _globalCts.Token);
            if (info != null)
            {
                StatusMessage = "Cookies are valid and working";
                Log($"Cookie check succeeded - found video: {info.Title}");
            }
            else
            {
                StatusMessage = "Cookie check returned no result";
                Log("Cookie check: no information received");
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Cookie check failed: {ex.Message}";
            Log($"Cookie check error: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OpenDownloadFolder()
    {
        try
        {
            if (!Directory.Exists(DownloadPath)) Directory.CreateDirectory(DownloadPath);
            System.Diagnostics.Process.Start("explorer.exe", DownloadPath);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Cannot open folder: {ex.Message}";
        }
    }

    private void OpenHistoryFolder()
    {
        try
        {
            var dir = Path.GetDirectoryName(_historyFilePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start("explorer.exe", dir);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Cannot open history folder: {ex.Message}";
        }
    }

    // ==================== Persistent download history ====================

    private void LoadHistory()
    {
        try
        {
            if (!File.Exists(_historyFilePath)) return;
            var json = File.ReadAllText(_historyFilePath);
            var items = JsonSerializer.Deserialize<List<DownloadItem>>(json) ?? new List<DownloadItem>();
            foreach (var item in items)
                DownloadHistory.Add(item);
            Log($"Download history loaded ({DownloadHistory.Count} items)");
        }
        catch (Exception ex)
        {
            Log($"Error loading history: {ex.Message}");
        }
    }

    private void SaveHistory()
    {
        try
        {
            var json = JsonSerializer.Serialize(DownloadHistory.ToList(), new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_historyFilePath, json);
        }
        catch (Exception ex)
        {
            Log($"Error saving history: {ex.Message}");
        }
    }

    private void AddToHistory(DownloadItem item)
    {
        // Add a copy to history with current state
        var historyItem = new DownloadItem(item.Id, item.Title, item.Url, _ytDlp, _ => { })
        {
            Format = item.Format,
            Status = item.Status,
            Progress = item.Progress,
            SpeedText = item.SpeedText,
            EtaText = item.EtaText,
            FilePath = item.FilePath,
            ErrorMessage = item.ErrorMessage,
            CreatedAt = item.CreatedAt,
            CompletedAt = item.CompletedAt
        };
        DownloadHistory.Insert(0, historyItem);
        SaveHistory();
    }

    private void ClearHistory()
    {
        DownloadHistory.Clear();
        SaveHistory();
        StatusMessage = "History cleared";
        Log("Download history cleared");
        ClearHistoryCommand.RaiseCanExecuteChanged();
    }

    // ==================== Downloads ====================

    private async Task StartDownloadAsync(string tab)
    {
        // Collect URLs from multi-line Urls field or single Url field
        var urlList = new List<string>();

        if (!string.IsNullOrWhiteSpace(Urls))
        {
            foreach (var line in Urls.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = line.Trim();
                if (trimmed.Length > 0)
                    urlList.Add(trimmed);
            }
        }
        else if (!string.IsNullOrWhiteSpace(Url))
        {
            urlList.Add(Url.Trim());
        }

        if (urlList.Count == 0)
        {
            StatusMessage = "Please enter at least one YouTube URL";
            return;
        }

        if (!_ytDlp.IsYtDlpAvailable)
        {
            StatusMessage = "Download engine not ready yet, please wait";
            return;
        }

        var cookieArg = _cookie.GetYtDlpCookieArg(SelectedBrowser, UseCookieFile);
        var includePlaylist = tab != "video";

        foreach (var singleUrl in urlList)
        {
            var id = Guid.NewGuid().ToString("N")[..8];
            var item = new DownloadItem(id, "Processing...", singleUrl, _ytDlp, d => { })
            {
                Format = SelectedOutputFormat
            };
            Downloads.Insert(0, item);
            Log($"Starting download ({tab}): {singleUrl}");

            try
            {
                item.Status = DownloadStatus.Preparing;

                // If single video - try to fetch real title
                string title = "YouTube video";
                if (tab == "video")
                {
                    var info = await _ytDlp.GetVideoInfoAsync(singleUrl, cookieArg, _globalCts.Token);
                    if (info != null)
                    {
                        title = info.Title;
                        Log($"Found video: {title} ({info.DurationText})");
                    }
                }

                item.Title = title;
                item.Status = DownloadStatus.Downloading;

                var (success, filePath, error) = await _ytDlp.DownloadAsync(
                    singleUrl,
                    DownloadPath,
                    SelectedFormat.FormatSelector,
                    SelectedFormat.AudioOnly || AudioOnly,
                    cookieArg,
                    item,
                    SelectedOutputFormat,
                    includePlaylist,
                    _globalCts.Token);

                item.FilePath = filePath;

                if (success)
                {
                    StatusMessage = "Download completed successfully";
                    Log($"Completed: {item.Title}");
                }
                else
                {
                    StatusMessage = $"Download failed: {error}";
                    Log($"Failed: {item.Title} - {error}");
                }

                // Add to persistent history after each download
                AddToHistory(item);
            }
            catch (OperationCanceledException)
            {
                item.Status = DownloadStatus.Cancelled;
                StatusMessage = "Download cancelled";
                Log($"Cancelled: {item.Title}");
                AddToHistory(item);
            }
            catch (Exception ex)
            {
                item.Status = DownloadStatus.Failed;
                item.ErrorMessage = ex.Message;
                StatusMessage = $"Error: {ex.Message}";
                Log($"Download error: {ex.Message}");
                AddToHistory(item);
            }
        }

        OnPropertyChanged(nameof(Downloads));
    }

    private void CancelAllDownloads()
    {
        _ytDlp.CancelAll();
        foreach (var d in Downloads)
        {
            if (d.IsCancellable) d.Status = DownloadStatus.Cancelled;
        }
        StatusMessage = "Cancelling all active downloads";
        Log("All active downloads cancelled");
        CancelAllCommand.RaiseCanExecuteChanged();
    }

    private void ClearCompleted()
    {
        var completed = Downloads.Where(d => d.Status == DownloadStatus.Completed).ToList();
        foreach (var d in completed) Downloads.Remove(d);
        StatusMessage = $"Cleared {completed.Count} completed items";
        Log($"Cleared {completed.Count} completed items from list");
        ClearCompletedCommand.RaiseCanExecuteChanged();
    }

    private void Log(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        _uiContext.Post(_ => LogEntries.Insert(0, line), null);
    }

    public new void Dispose()
    {
        _globalCts.Cancel();
        _ytDlp.Dispose();
        base.Dispose();
    }
}

/// <summary>
Download quality option shown in the UI selection list.
/// </summary>
public class FormatOption
{
    public FormatOption(string name, string formatSelector, bool audioOnly)
    {
        Name = name;
        FormatSelector = formatSelector;
        AudioOnly = audioOnly;
    }

    public string Name { get; }
    public string FormatSelector { get; }
    public bool AudioOnly { get; }

    public override string ToString() => Name;
}
