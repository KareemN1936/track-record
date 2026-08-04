using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace SpotifyLyricsOverlay.App.Helpers;

public sealed class MinimumIntegerToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var minimum = parameter switch
        {
            int intValue => intValue,
            string stringValue when int.TryParse(stringValue, CultureInfo.InvariantCulture, out var parsedValue) => parsedValue,
            _ => 1
        };

        return value is int currentValue && currentValue >= minimum
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
