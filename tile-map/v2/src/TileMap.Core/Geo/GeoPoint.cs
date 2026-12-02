using System.Globalization;

namespace TileMap.Core.Geo;

/// <summary>
/// Точка на земной поверхности в градусах (WGS-84).
/// Запись неизменяемая: удобно хранить в списках и передавать между слоями.
/// </summary>
/// <param name="Latitude">Широта: от -90 до 90.</param>
/// <param name="Longitude">Долгота: от -180 до 180.</param>
public readonly record struct GeoPoint(double Latitude, double Longitude)
{
    /// <summary>Признак того, что координата в допустимых пределах.</summary>
    public bool IsValid =>
        double.IsFinite(Latitude) && double.IsFinite(Longitude) &&
        Latitude is >= -90 and <= 90 &&
        Longitude is >= -180 and <= 180;

    /// <summary>Сдвигает точку на заданное число градусов.</summary>
    public GeoPoint Offset(double latitudeDegrees, double longitudeDegrees) =>
        new(Latitude + latitudeDegrees, TileMath.NormalizeLongitude(Longitude + longitudeDegrees));

    /// <summary>Координата в виде «55.753900, 37.620800» — для файлов и отладки.</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Latitude:F6}, {Longitude:F6}");

    /// <summary>Координата для человека: «55.7539° N 37.6208° E».</summary>
    public string ToDisplayString()
    {
        string northSouth = Latitude >= 0 ? "N" : "S";
        string eastWest = Longitude >= 0 ? "E" : "W";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{Math.Abs(Latitude):F4}° {northSouth}, {Math.Abs(Longitude):F4}° {eastWest}");
    }
}
