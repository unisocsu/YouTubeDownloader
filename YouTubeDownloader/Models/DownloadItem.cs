using System;
using System.Windows.Input;
using YouTubeDownloader.Services;

namespace YouTubeDownloader.Models;

/// <summary>
/// סטטוס אפשרי של פריט הורדה.
/// </summary>
public enum DownloadStatus
{
    Queued,      // ממתין בתור
    Preparing,   // מכין את ההורדה (איתור מידע)
    Downloading, // מוריד כעת
    Completed,   // הושלם בהצלחה
    Failed,      // נכשל
    Cancelled    // בוטל על ידי המשתמש
}

/// <summary>
/// פריט אחד ברשימת ההורדות הפעילות או בהיסטוריה.
/// </summary>
public class DownloadItem : ViewModelBase
{
    private readonly YtDlpService _ytDlp;
    private readonly Action<DownloadItem> _onCancelRequested;

    public DownloadItem(string id, string title, string url, YtDlpService ytDlp, Action<DownloadItem> onCancelRequested)
    {
        Id = id;
        Title = title;
        Url = url;
        _ytDlp = ytDlp;
        _onCancelRequested = onCancelRequested;
    }

    public string Id { get; }
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;

    public string Format { get; set; } = "MP4";

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime? CompletedAt { get; set; }

    private DownloadStatus _status = DownloadStatus.Queued;
    public DownloadStatus Status
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(IsCancellable));
                if (value == DownloadStatus.Completed)
                    CompletedAt = DateTime.Now;
            }
        }
    }

    private int _progress;
    public int Progress
    {
        get => _progress;
        set => SetProperty(ref _progress, value);
    }

    private string _speedText = string.Empty;
    public string SpeedText
    {
        get => _speedText;
        set => SetProperty(ref _speedText, value);
    }

    private string _etaText = string.Empty;
    public string EtaText
    {
        get => _etaText;
        set => SetProperty(ref _etaText, value);
    }

    private string _filePath = string.Empty;
    public string FilePath
    {
        get => _filePath;
        set => SetProperty(ref _filePath, value);
    }

    private string _errorMessage = string.Empty;
    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    public bool IsCancellable => Status is DownloadStatus.Downloading or DownloadStatus.Preparing;

    public string StatusText => Status switch
    {
        DownloadStatus.Queued => "ממתין",
        DownloadStatus.Preparing => "מכין...",
        DownloadStatus.Downloading => "מוריד",
        DownloadStatus.Completed => "הושלם",
        DownloadStatus.Failed => "נכשל",
        DownloadStatus.Cancelled => "בוטל",
        _ => "לא ידוע"
    };

    public ICommand CancelCommand => new RelayCommand(_ =>
    {
        Status = DownloadStatus.Cancelled;
        _onCancelRequested?.Invoke(this);
    }, _ => IsCancellable);
}
