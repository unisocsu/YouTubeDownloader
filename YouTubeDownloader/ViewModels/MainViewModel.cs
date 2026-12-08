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
_ מודל הצמה הראשי של התוכנה. מנהל את המצב המשותף לכל המסכים,
_ את רשימת ההורדות, את ההיסטוריה הקבועה ואת הפקודות לביצוע הורדות.
/// </summary>
public class MainViewModel : ViewModelBase
{
    private readonly YtDlpService _ytDlp;
    private readonly CookieService _cookie;
    private readonly SynchronizationContext _uiContext;
    private readonly CancellationTokenSource _globalCts = new();

    // נתיב לקובץ היסטוריית ההורדות הקבועה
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

        // אפשרויות איכות הורדה
        FormatOptions = new List<FormatOption>
        {
            new("הטוב ביותר (עד 1080p)", "bestvideo[height<=1080]+bestaudio/best[height<=1080]/best", false),
            new("טוב (עד 720p)", "bestvideo[height<=720]+bestaudio/best[height<=720]/best", false),
            new("מיטבי זמין (best)", "bestvideo+bestaudio/best", false),
            new("שמע בלבד (MP3)", "bestaudio/best", true)
        };
        SelectedFormat = FormatOptions[0];

        // פורמט קובץ פלט
        OutputFormats = new List<string> { "MP4", "MKV", "WebM", "MP3 (שמע)" };
        SelectedOutputFormat = OutputFormats[0];

        // נתיב ברירת מחדל להורדות
        DownloadPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "YouTubeDownloader");

        // פקודות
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

        // טעינת היסטוריה קבועה אם קיימת
        LoadHistory();
    }

    // ==================== מצב כללי ====================

    private string _url = string.Empty;
    public string Url
    {
        get => _url;
        set => SetProperty(ref _url, value);
    }

    /// <summary>
    _ מספר קישורים, כל אחד בשורה נפרדת (להורדה מרובה בבת אחת).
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

    private string _statusMessage = "מוכן";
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

    // ==================== קוקיז ====================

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
            if (_cookie.HasCookies) return "קובץ קוקיז נטען ומוכן לשימוש";
            if (!string.IsNullOrWhiteSpace(SelectedBrowser)) return $"ייבוא מדפדפן: {SelectedBrowser}";
            return "אין קוקיז – ייתכן שחלק מהסרטונים יחסומים";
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

    // ==================== אתחול ראשוני ====================

    public async Task EnsureYtDlpAsync()
    {
        IsBusy = true;
        StatusMessage = "מוודא את מנוע ההורדה...";
        try
        {
            var ok = await _ytDlp.EnsureYtDlpAsync(new Progress<string>(s =>
            {
                _uiContext.Post(_ => StatusMessage = s, null);
            }), _globalCts.Token);

            if (ok)
            {
                StatusMessage = "המערכת מוכנה להורדה";
                RefreshBrowsers();
            }
            else
            {
                StatusMessage = "אזהרה: מנוע ההורדה לא זמין – הורדות עשויות להיכשל";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"שגיאה באתחול: {ex.Message}";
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

    // ==================== עזרי ממשק ====================

    private void BrowseFolder()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "בחר תיקיית יעד להורדות",
            CheckFileExists = false,
            CheckPathExists = true,
            FileName = "בחירת תיקייה",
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
            Title = "בחר קובץ cookies.txt",
            Filter = "קובץ קוקיז|cookies.txt|כל הקבצים|*.*",
            Multiselect = false
        };
        if (dialog.ShowDialog() == true)
        {
            var (ok, msg) = _cookie.ImportFromFile(dialog.FileName);
            StatusMessage = msg;
            Log(ok ? $"ייבוא קוקיז הצליח: {msg}" : $"ייבוא קוקיז נכשל: {msg}");
            OnPropertyChanged(nameof(CookieFileExists));
            OnPropertyChanged(nameof(CookieStatusText));
            UseCookieFile = ok;
        }
    }

    private void ClearCookies()
    {
        _cookie.Clear();
        UseCookieFile = false;
        StatusMessage = "הקוקיז נוקו";
        Log("ניקוי קוקיז בוצע");
        OnPropertyChanged(nameof(CookieFileExists));
        OnPropertyChanged(nameof(CookieStatusText));
    }

    private async Task TestCookiesAsync()
    {
        var arg = _cookie.GetYtDlpCookieArg(SelectedBrowser, UseCookieFile);
        if (string.IsNullOrWhiteSpace(arg))
        {
            StatusMessage = "לא נבחר מקור קוקיז לבדיקה";
            return;
        }

        StatusMessage = "בודק את תקפות הקוקיז...";
        IsBusy = true;
        try
        {
            var info = await _ytDlp.GetVideoInfoAsync("https://www.youtube.com/watch?v=jNQXAC9IVRw", arg, _globalCts.Token);
            if (info != null)
            {
                StatusMessage = "הקוקיז תקינים ועובדים";
                Log($"בדיקת קוקיז הצליחה – אותר הסרטון: {info.Title}");
            }
            else
            {
                StatusMessage = "בדיקת הקוקיז לא החזירה תוצאה";
                Log("בדיקת קוקיז: לא התקבל מידע");
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"בדיקת קוקיז נכשלה: {ex.Message}";
            Log($"שגיאת בדיקת קוקיז: {ex.Message}");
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
            StatusMessage = $"לא ניתן לפתוח את התיקייה: {ex.Message}";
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
            StatusMessage = $"לא ניתן לפתוח את תיקיית ההיסטוריה: {ex.Message}";
        }
    }

    // ==================== היסטוריית הורדות קבועה ====================

    private void LoadHistory()
    {
        try
        {
            if (!File.Exists(_historyFilePath)) return;
            var json = File.ReadAllText(_historyFilePath);
            var items = JsonSerializer.Deserialize<List<DownloadItem>>(json) ?? new List<DownloadItem>();
            foreach (var item in items)
                DownloadHistory.Add(item);
            Log($"נטען היסטוריית הורדות ({DownloadHistory.Count} פריטים)");
        }
        catch (Exception ex)
        {
            Log($"שגיאה בטעינת היסטוריה: {ex.Message}");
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
            Log($"שגיאה בשמירת היסטוריה: {ex.Message}");
        }
    }

    private void AddToHistory(DownloadItem item)
    {
        // הוספת העת להיסטוריה עם מצב נוכחי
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
        StatusMessage = "ההיסטוריה נוקתה";
        Log("היסטוריית ההורדות נוקתה");
        ClearHistoryCommand.RaiseCanExecuteChanged();
    }

    // ==================== הורדות ====================

    private async Task StartDownloadAsync(string tab)
    {
        // איסוף קישורים משדה ה-Urls הרב-שורתי או משדה ה-Url הבודד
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
            StatusMessage = "אנא הזן קישור יוטיוב אחד לפחות";
            return;
        }

        if (!_ytDlp.IsYtDlpAvailable)
        {
            StatusMessage = "מנוע ההורדה עדיין לא מוכן, אנא המתן";
            return;
        }

        var cookieArg = _cookie.GetYtDlpCookieArg(SelectedBrowser, UseCookieFile);
        var includePlaylist = tab != "video";

        foreach (var singleUrl in urlList)
        {
            var id = Guid.NewGuid().ToString("N")[..8];
            var item = new DownloadItem(id, "מעבד...", singleUrl, _ytDlp, d => { })
            {
                Format = SelectedOutputFormat
            };
            Downloads.Insert(0, item);
            Log($"מתחיל הורדה ({tab}): {singleUrl}");

            try
            {
                item.Status = DownloadStatus.Preparing;

                // אם זה וידאו בודד – ננסה לאחזר כותרת אמיתית
                string title = "סרטון יוטיוב";
                if (tab == "video")
                {
                    var info = await _ytDlp.GetVideoInfoAsync(singleUrl, cookieArg, _globalCts.Token);
                    if (info != null)
                    {
                        title = info.Title;
                        Log($"אותר סרטון: {title} ({info.DurationText})");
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
                    StatusMessage = "ההורדה הסתיימה בהצלחה";
                    Log($"הושלם: {item.Title}");
                }
                else
                {
                    StatusMessage = $"ההורדה נכשלה: {error}";
                    Log($"נכשל: {item.Title} — {error}");
                }

                // הוספה להיסטוריה הקבועה בסיום כל הורדה
                AddToHistory(item);
            }
            catch (OperationCanceledException)
            {
                item.Status = DownloadStatus.Cancelled;
                StatusMessage = "ההורדה בוטלה";
                Log($"בוטל: {item.Title}");
                AddToHistory(item);
            }
            catch (Exception ex)
            {
                item.Status = DownloadStatus.Failed;
                item.ErrorMessage = ex.Message;
                StatusMessage = $"שגיאה: {ex.Message}";
                Log($"שגיאה בהורדה: {ex.Message}");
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
        StatusMessage = "ביטול כל ההורדות הפעילות";
        Log("בוטלו כל ההורדות הפעילות");
        CancelAllCommand.RaiseCanExecuteChanged();
    }

    private void ClearCompleted()
    {
        var completed = Downloads.Where(d => d.Status == DownloadStatus.Completed).ToList();
        foreach (var d in completed) Downloads.Remove(d);
        StatusMessage = $"נוקו {completed.Count} פריטים שהושלמו";
        Log($"נוקו {completed.Count} פריטים שהושלמו מהרשימה");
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
_ אפשרות איכות להורדה שמוצגת ברשימה הנבחרת בממשק.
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
