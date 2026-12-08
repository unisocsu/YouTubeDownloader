using System;
using System.Globalization;
using System.Windows.Data;

namespace YouTubeDownloader.Converters;

/// <summary>
Inverts a boolean: true becomes false and vice versa. Useful for buttons that need to be disabled under load.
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
