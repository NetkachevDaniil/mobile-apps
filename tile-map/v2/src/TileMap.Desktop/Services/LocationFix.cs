using TileMap.Core.Geo;

namespace TileMap.Desktop.Services;

/// <summary>
/// Результат поиска местоположения: координата и то, насколько ей можно верить.
/// </summary>
/// <param name="Point">Найденная координата.</param>
/// <param name="IsExact">
/// Координату дала служба геолокации Windows (точность — десятки метров).
/// <c>false</c> — координата определена по IP, то есть известен только город.
/// </param>
public sealed record LocationFix(GeoPoint Point, bool IsExact);
