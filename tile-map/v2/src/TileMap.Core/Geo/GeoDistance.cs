using System.Globalization;

namespace TileMap.Core.Geo;

/// <summary>
/// Расстояния по поверхности Земли. Используются для подписи длины маршрута
/// и для масштабной линейки.
/// </summary>
public static class GeoDistance
{
    /// <summary>Расстояние между двумя точками в метрах (формула гаверсинуса).</summary>
    public static double Meters(GeoPoint from, GeoPoint to)
    {
        double latitudeDelta = ToRadians(to.Latitude - from.Latitude);
        double longitudeDelta = ToRadians(to.Longitude - from.Longitude);
        double a = Math.Pow(Math.Sin(latitudeDelta / 2), 2) +
                   (Math.Cos(ToRadians(from.Latitude)) * Math.Cos(ToRadians(to.Latitude)) *
                    Math.Pow(Math.Sin(longitudeDelta / 2), 2));

        return 2 * TileMath.EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>Длина ломаной: сумма всех отрезков.</summary>
    public static double PolylineMeters(IReadOnlyList<GeoPoint> points)
    {
        double total = 0;
        for (int index = 1; index < points.Count; index++)
        {
            total += Meters(points[index - 1], points[index]);
        }

        return total;
    }

    /// <summary>Метры или километры в виде строки: «840 м», «12.4 км».</summary>
    public static string Format(double meters, bool useMetricSuffixes = true)
    {
        if (useMetricSuffixes)
        {
            return meters < 1000
                ? string.Create(CultureInfo.InvariantCulture, $"{meters:F0} м")
                : string.Create(CultureInfo.InvariantCulture, $"{meters / 1000:F1} км");
        }

        return meters < 1000
            ? string.Create(CultureInfo.InvariantCulture, $"{meters:F0} m")
            : string.Create(CultureInfo.InvariantCulture, $"{meters / 1000:F1} km");
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
}
