using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace OemCodeAnalyzer.App.Converters;

/// <summary>Null, empty string or empty collection -> Collapsed (or Visible when <see cref="Invert"/> is set).</summary>
public sealed class NullOrEmptyToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isEmpty = value switch
        {
            null => true,
            string s => string.IsNullOrWhiteSpace(s),
            ICollection c => c.Count == 0,
            _ => false,
        };

        return isEmpty ^ Invert ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
