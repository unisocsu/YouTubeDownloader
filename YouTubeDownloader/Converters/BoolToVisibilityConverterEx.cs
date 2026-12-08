using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace YouTubeDownloader.Converters;

/// <summary>
Converts boolean to Visibility with support for 'inverse' parameter to flip visibility.
/// </summary>
public class BoolToVisibilityConverterEx : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool b = value is bool boolVal && boolVal;
        bool inverse = string.Equals(parameter?.ToString(), "inverse", StringComparison.OrdinalIgnoreCase);
        if (inverse) b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
