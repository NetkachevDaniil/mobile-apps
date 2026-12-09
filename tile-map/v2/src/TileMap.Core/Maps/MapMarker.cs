using TileMap.Core.Geo;

namespace TileMap.Core.Maps;

/// <summary>Одиночная точка на карте.</summary>
public sealed record MapMarker : MapFeature
{
    /// <summary>Координата метки.</summary>
    public required GeoPoint Location { get; init; }

    /// <inheritdoc />
    public override GeoPoint Anchor => Location;

    /// <summary>
    /// Это метка «Вы здесь»: она рисуется особым значком, а не обычной булавкой.
    /// </summary>
    public bool IsUserLocation { get; init; }

    /// <inheritdoc />
    public override string KindName => "marker";

    /// <summary>Переносит метку в другую точку, сохраняя номер и название.</summary>
    public MapMarker MoveTo(GeoPoint location) => this with { Location = location };
}
