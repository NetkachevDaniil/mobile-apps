namespace TileMap.Core.Geo;

/// <summary>
/// Прямоугольник на карте: юг, запад, север, восток в градусах.
/// Нужен для предзагрузки области и для проверки «попала ли точка в кадр».
/// </summary>
public readonly record struct GeoBounds(double South, double West, double North, double East)
{
    /// <summary>Границы не перевёрнуты и лежат в пределах Земли.</summary>
    public bool IsValid =>
        double.IsFinite(South) && double.IsFinite(West) &&
        double.IsFinite(North) && double.IsFinite(East) &&
        South < North && West < East &&
        South >= -90 && North <= 90 && West >= -180 && East <= 180;

    /// <summary>Точка внутри прямоугольника.</summary>
    public bool Contains(GeoPoint point) =>
        point.Latitude >= South && point.Latitude <= North &&
        point.Longitude >= West && point.Longitude <= East;

    /// <summary>Строит область вокруг точки с запасом в градусах.</summary>
    public static GeoBounds Around(GeoPoint center, double latitudeSpan, double longitudeSpan)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(latitudeSpan);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(longitudeSpan);

        double south = Math.Max(center.Latitude - latitudeSpan, -TileMath.MaxLatitude);
        double north = Math.Min(center.Latitude + latitudeSpan, TileMath.MaxLatitude);
        double west = TileMath.NormalizeLongitude(center.Longitude - longitudeSpan);
        double east = TileMath.NormalizeLongitude(center.Longitude + longitudeSpan);

        // Если рамка прошла через 180-й меридиан, для простоты растягиваем её на весь мир.
        return west < east
            ? new GeoBounds(south, west, north, east)
            : new GeoBounds(south, -180, north, 180);
    }

    /// <summary>Ширина области в градусах.</summary>
    public double Width => East - West;

    /// <summary>Высота области в градусах.</summary>
    public double Height => North - South;

    /// <summary>Запись для логов и файлов.</summary>
    public override string ToString() =>
        $"S{South:F4} W{West:F4} N{North:F4} E{East:F4}";
}
