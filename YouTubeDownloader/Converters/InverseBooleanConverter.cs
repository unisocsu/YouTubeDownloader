using System;
using System.Globalization;
using System.Windows.Data;

namespace YouTubeDownloader.Converters;

/// <summary>
_ ממיר הפוך לבוליאני: אמת הופך לשקר ולהפך. שימושי לכפתורים שצריכים להיות מושבתים בעת עומס.
/// </summary>
public class InverseBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b) return !b;
        return value;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b) return !b;
        return value;
    }
}
