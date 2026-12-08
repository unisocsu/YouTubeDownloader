using System;
using System.Text.Json.Serialization;

namespace YouTubeDownloader.Models;

/// <summary>
/// מידע על וידאו בודד שמחזיר yt-dlp בפורמט JSON.
/// </summary>
public class VideoInfo
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("uploader")]
    public string? Uploader { get; set; }

    [JsonPropertyName("uploader_id")]
    public string? UploaderId { get; set; }

    [JsonPropertyName("channel")]
    public string? Channel { get; set; }

    [JsonPropertyName("channel_id")]
    public string? ChannelId { get; set; }

    [JsonPropertyName("duration")]
    public double? Duration { get; set; }

    [JsonPropertyName("view_count")]
    public long? ViewCount { get; set; }

    [JsonPropertyName("extractor")]
    public string? Extractor { get; set; }

    [JsonPropertyName("webpage_url")]
    public string? WebpageUrl { get; set; }

    public string DurationText
    {
        get
        {
            if (!Duration.HasValue) return "לא ידוע";
            var ts = TimeSpan.FromSeconds(Duration.Value);
            return ts.ToString(ts.Hours > 0 ? @"h\:mm\:ss" : @"m\:ss");
        }
    }
}

/// <summary>
/// פריט ברשימת הורדה של פלייליסט או ערוץ (מצב שטוח --flat-playlist).
/// </summary>
public class PlaylistEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("playlist")]
    public string? Playlist { get; set; }

    [JsonPropertyName("playlist_title")]
    public string? PlaylistTitle { get; set; }

    [JsonPropertyName("uploader")]
    public string? Uploader { get; set; }
}
