using System.Globalization;

namespace TileMap.Core.Rendering;

/// <summary>
/// Масштабная линейка: подбирает «круглое» расстояние, которое умещается
/// в отведённую ширину, и считает длину линии в пикселях.
/// Шаги 1, 2, 5 на каждый порядок — как на бумажных картах.
/// </summary>
/// <param name="Meters">Расстояние, которое показывает линейка.</param>
/// <param name="Pixels">Длина линии на экране.</param>
/// <param name="Label">Подпись: «500 м» или «2 км».</param>
public readonly record struct ScaleBar(double Meters, double Pixels, string Label)
{
    private static readonly double[] Steps = [1, 2, 5];

    /// <summary>
    /// Подбирает линейку по масштабу карты.
    /// </summary>
    /// <param name="metersPerPixel">Сколько метров в одном пикселе.</param>
    /// <param name="maxPixels">Какую ширину разрешено занять линейке.</param>
    /// <param name="useMetricSuffixes">Русские подписи (м, км) или английские (m, km).</param>
    public static ScaleBar Compute(double metersPerPixel, double maxPixels, bool useMetricSuffixes = true)
    {
        if (!double.IsFinite(metersPerPixel) || metersPerPixel <= 0 || maxPixels <= 1)
        {
            return new ScaleBar(0, 0, string.Empty);
        }

        double maxMeters = metersPerPixel * maxPixels;
        double meters = NiceValueBelow(maxMeters);

        return new ScaleBar(meters, meters / metersPerPixel, Format(meters, useMetricSuffixes));
    }

    /// <summary>Наибольшее «круглое» число, не превышающее заданное.</summary>
    private static double NiceValueBelow(double value)
    {
        if (value <= 0)
        {
            return 0;
        }

        double power = Math.Pow(10, Math.Floor(Math.Log10(value)));
        double result = power;

        foreach (double step in Steps)
        {
            double candidate = step * power;
            if (candidate <= value)
            {
                result = candidate;
            }
        }

        return result;
    }

    private static string Format(double meters, bool useMetricSuffixes)
    {
        string meterSuffix = useMetricSuffixes ? "м" : "m";
        string kilometerSuffix = useMetricSuffixes ? "км" : "km";

        if (meters < 1)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{meters * 100:F0} {meterSuffix}");
        }

        if (meters < 1000)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{meters:F0} {meterSuffix}");
        }

        double kilometers = meters / 1000;
        string number = kilometers >= 10
            ? kilometers.ToString("F0", CultureInfo.InvariantCulture)
            : kilometers.ToString("0.#", CultureInfo.InvariantCulture);

        return $"{number} {kilometerSuffix}";
    }
}
