using System.Globalization;
using System.Windows.Data;

namespace SpaceTree.Desktop.Converters;

/// <summary>Инвертирует булево значение для привязок IsEnabled/Visibility.</summary>
public sealed class InverseBooleanConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not true;
}
