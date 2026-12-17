using System.Globalization;
using System.Windows.Data;

namespace OemCodeAnalyzer.App.Converters;

/// <summary>Binds a RadioButton to an enum value: IsChecked="{Binding Kind, Converter={StaticResource EnumEquals}, ConverterParameter=SalesOrder}".</summary>
public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not null && parameter is not null &&
        string.Equals(value.ToString(), parameter.ToString(), StringComparison.Ordinal);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true && parameter is not null
            ? Enum.Parse(targetType, parameter.ToString()!)
            : Binding.DoNothing;
}
