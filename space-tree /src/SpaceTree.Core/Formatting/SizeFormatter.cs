using System.Globalization;

namespace SpaceTree.Core.Formatting;

/// <summary>Форматирование размеров в человекочитаемый вид (Б, КБ, МБ, ГБ, ТБ).</summary>
public static class SizeFormatter
{
    private static readonly string[] Units = ["Б", "КБ", "МБ", "ГБ", "ТБ", "ПБ"];
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("ru-RU");

    public static string Format(long bytes)
    {
        if (bytes < 0)
        {
            bytes = 0;
        }

        if (bytes < 1024)
        {
            return $"{bytes} Б";
        }

        double value = bytes;
        var unit = 0;

        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var format = value >= 100 ? "0" : value >= 10 ? "0.#" : "0.##";
        return $"{value.ToString(format, Culture)} {Units[unit]}";
    }

    public static string Format(long bytes, long totalBytes)
    {
        if (totalBytes <= 0)
        {
            return Format(bytes);
        }

        var percent = Math.Clamp(bytes * 100d / totalBytes, 0d, 100d);
        return $"{Format(bytes)} ({percent:0.#}%)";
    }

    public static string FormatExact(long bytes) =>
        $"{bytes.ToString("N0", Culture)} Б";

    /// <summary>Не выдаёт ненулевую долю за ноль и различает неизвестное основание.</summary>
    public static string FormatPercent(double percent, bool denominatorKnown = true)
    {
        if (!denominatorKnown || !double.IsFinite(percent) || percent < 0) return "—";
        if (percent > 0 && percent < 0.01) return "<0,01%";
        return percent.ToString("0.##", Culture) + "%";
    }

    public static double ToMegabytes(long bytes) => bytes / 1024d / 1024d;

    public static long FromMegabytes(double megabytes) => (long)(megabytes * 1024 * 1024);
}
