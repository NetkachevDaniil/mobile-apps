using TileMap.Core.Geo;

namespace TileMap.Core.Tiles;

/// <summary>
/// Считает, какие тайлы нужно скачать для прямоугольной области и диапазона уровней.
/// Отдельный класс без сети: объём загрузки можно посчитать и проверить заранее.
/// </summary>
public static class PrefetchPlanner
{
    /// <summary>Тайлы области от младшего уровня к старшему, но не больше лимита.</summary>
    /// <param name="bounds">Границы области.</param>
    /// <param name="minZoom">Первый уровень включительно.</param>
    /// <param name="maxZoom">Последний уровень включительно.</param>
    /// <param name="limit">Предел числа тайлов: при переполнении берутся младшие уровни.</param>
    public static IReadOnlyList<TileIndex> Plan(GeoBounds bounds, int minZoom, int maxZoom, int limit)
    {
        Validate(bounds, minZoom, maxZoom);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        List<TileIndex> tiles = [];
        for (int zoom = minZoom; zoom <= maxZoom; zoom++)
        {
            foreach (TileIndex tile in RegionTiles(bounds, zoom))
            {
                if (tiles.Count >= limit)
                {
                    return tiles;
                }

                tiles.Add(tile);
            }
        }

        return tiles;
    }

    /// <summary>Тайлы, покрывающие область на одном уровне.</summary>
    public static IEnumerable<TileIndex> RegionTiles(GeoBounds bounds, int zoom)
    {
        TileIndex northWest = TileMath.GeoToTile(new GeoPoint(bounds.North, bounds.West), zoom);
        TileIndex southEast = TileMath.GeoToTile(new GeoPoint(bounds.South, bounds.East), zoom);

        int minY = Math.Min(northWest.Y, southEast.Y);
        int maxY = Math.Max(northWest.Y, southEast.Y);

        for (int x = northWest.X; x <= southEast.X; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                yield return new TileIndex(x, y, zoom);
            }
        }
    }

    /// <summary>Сколько тайлов потребуется — чтобы предупредить до начала загрузки.</summary>
    public static int Estimate(GeoBounds bounds, int minZoom, int maxZoom)
    {
        if (!bounds.IsValid || minZoom < 0 || maxZoom > TileMath.MaxZoom || minZoom > maxZoom)
        {
            return 0;
        }

        int total = 0;
        for (int zoom = minZoom; zoom <= maxZoom; zoom++)
        {
            TileIndex northWest = TileMath.GeoToTile(new GeoPoint(bounds.North, bounds.West), zoom);
            TileIndex southEast = TileMath.GeoToTile(new GeoPoint(bounds.South, bounds.East), zoom);
            total += (Math.Abs(southEast.X - northWest.X) + 1) * (Math.Abs(southEast.Y - northWest.Y) + 1);
        }

        return total;
    }

    private static void Validate(GeoBounds bounds, int minZoom, int maxZoom)
    {
        if (!bounds.IsValid)
        {
            throw new ArgumentException($"Область задана неверно: {bounds}.", nameof(bounds));
        }

        if (minZoom < 0 || maxZoom > TileMath.MaxZoom || minZoom > maxZoom)
        {
            throw new ArgumentException($"Диапазон уровней неверен: {minZoom}…{maxZoom}.", nameof(maxZoom));
        }
    }
}
