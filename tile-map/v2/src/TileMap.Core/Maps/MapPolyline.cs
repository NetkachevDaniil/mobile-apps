using TileMap.Core.Geo;

namespace TileMap.Core.Maps;

/// <summary>
/// Ломаная линия: маршрут, измеренный линейкой, или просто нарисованный путь.
/// </summary>
public sealed record MapPolyline : MapFeature
{
    /// <summary>Цвет линии по умолчанию.</summary>
    public const string DefaultStroke = "#1F6FEB";

    /// <summary>Вершины в порядке рисования.</summary>
    public required IReadOnlyList<GeoPoint> Points { get; init; }

    /// <summary>Цвет линии в виде #RRGGBB.</summary>
    public string Stroke { get; init; } = DefaultStroke;

    /// <inheritdoc />
    public override GeoPoint Anchor => Points.Count > 0 ? Points[0] : default;

    /// <inheritdoc />
    public override string KindName => "polyline";

    /// <summary>Длина линии в метрах.</summary>
    public double LengthMeters => GeoDistance.PolylineMeters(Points);

    /// <summary>Точка посередине линии — там подписывается длина.</summary>
    public GeoPoint Middle
    {
        get
        {
            if (Points.Count == 0)
            {
                return default;
            }

            double total = LengthMeters;
            if (total <= 0)
            {
                return Points[0];
            }

            double passed = 0;
            for (int index = 1; index < Points.Count; index++)
            {
                double segment = GeoDistance.Meters(Points[index - 1], Points[index]);
                if (passed + segment >= total / 2)
                {
                    double part = segment <= 0 ? 0 : (total / 2 - passed) / segment;
                    return new GeoPoint(
                        Points[index - 1].Latitude + ((Points[index].Latitude - Points[index - 1].Latitude) * part),
                        Points[index - 1].Longitude + ((Points[index].Longitude - Points[index - 1].Longitude) * part));
                }

                passed += segment;
            }

            return Points[^1];
        }
    }
}
