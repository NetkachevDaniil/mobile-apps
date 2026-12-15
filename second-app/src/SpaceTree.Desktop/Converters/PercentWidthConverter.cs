using System.Globalization;
using System.Windows.Data;

namespace SpaceTree.Desktop.Converters;

/// <summary>Переводит процент (0..100) в ширину полосы до 100 пикселей.</summary>
public sealed class PercentWidthConverter : IValueConverter
{
    public static PercentWidthConverter Instance { get; } = new();

    public double MaxWidth { get; set; } = 100;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var percent = value switch
        {
            double d => d,
            int i => i,
            _ => 0d
        };

        var maxWidth = parameter is string text &&
                       double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : MaxWidth;

        return Math.Clamp(percent, 0d, 100d) / 100d * maxWidth;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
