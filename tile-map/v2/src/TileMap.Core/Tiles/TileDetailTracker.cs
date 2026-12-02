using TileMap.Core.Geo;

namespace TileMap.Core.Tiles;

/// <summary>
/// Помнит, что оказалось на уже загруженных тайлах, и решает, до какого
/// уровня имеет смысл приближать карту. У 2ГИС за пределами подробной карты
/// сервер отдаёт тайл, залитый одним цветом: приближаться там бессмысленно,
/// и вместо пустых квадратов зум останавливается на последнем живом уровне.
/// </summary>
/// <remarks>
/// Решение принимается отдельно для каждого участка размером с тайл
/// <see cref="AnchorZoom"/>-го уровня. Поэтому пустая тайга не запрещает
/// приближаться в городе: у них разные участки.
/// </remarks>
public sealed class TileDetailTracker
{
    /// <summary>Уровень, по которому разложены участки: тайл этого уровня — примерно 40 км.</summary>
    public const int AnchorZoom = 10;

    /// <summary>Сколько тайлов уровня нужно посмотреть, чтобы ему доверять.</summary>
    public const int MinimumSamples = 3;

    /// <summary>Какая доля пустых тайлов на уровне означает «здесь только обзор».</summary>
    public const double EmptyShareToLock = 0.6;

    /// <summary>Сколько тайлов помним: дальше забываем всё и считаем заново.</summary>
    private const int MaxTiles = 4096;

    private readonly Dictionary<TileIndex, TileDetail> _tiles = [];
    private readonly Dictionary<TileIndex, Dictionary<int, LevelCount>> _levels = [];
    private readonly Dictionary<TileIndex, int> _limits = [];

    /// <summary>Сколько тайлов уже проверено.</summary>
    public int KnownTiles => _tiles.Count;

    /// <summary>Запоминает, что оказалось на тайле.</summary>
    /// <param name="tile">Адрес тайла.</param>
    /// <param name="detail">Что на нём нарисовано.</param>
    public void Observe(TileIndex tile, TileDetail detail)
    {
        if (detail == TileDetail.Unknown)
        {
            return;
        }

        if (_tiles.Count >= MaxTiles && !_tiles.ContainsKey(tile))
        {
            // Память не должна расти бесконечно: старые замеры просто пропадут.
            Reset();
        }

        _tiles[tile] = detail;

        TileIndex anchor = Anchor(tile);
        if (!_levels.TryGetValue(anchor, out Dictionary<int, LevelCount>? byZoom))
        {
            byZoom = [];
            _levels[anchor] = byZoom;
        }

        LevelCount count = byZoom.GetValueOrDefault(tile.Zoom);
        count.Samples++;
        if (detail == TileDetail.Empty)
        {
            count.Empty++;
        }

        byZoom[tile.Zoom] = count;
        Recompute(anchor);
    }

    /// <summary>Что известно про тайл; <see cref="TileDetail.Unknown"/>, если его ещё не смотрели.</summary>
    /// <param name="tile">Адрес тайла.</param>
    public TileDetail DetailOf(TileIndex tile) =>
        _tiles.GetValueOrDefault(tile, TileDetail.Unknown);

    /// <summary>
    /// До какого уровня можно приближаться в этой точке.
    /// <c>null</c> — ограничения нет, работает обычный предел карты.
    /// </summary>
    /// <param name="point">Точка на карте.</param>
    public int? MaxZoomFor(GeoPoint point) =>
        _limits.TryGetValue(TileMath.GeoToTile(point, AnchorZoom), out int limit) ? limit : null;

    /// <summary>Забывает всё: вызывается при смене карты.</summary>
    public void Reset()
    {
        _tiles.Clear();
        _levels.Clear();
        _limits.Clear();
    }

    /// <summary>Пересчитывает предел для участка по накопленным замерам.</summary>
    private void Recompute(TileIndex anchor)
    {
        if (!_levels.TryGetValue(anchor, out Dictionary<int, LevelCount>? byZoom))
        {
            return;
        }

        int? lowestEmpty = null;
        foreach ((int zoom, LevelCount count) in byZoom)
        {
            if (count.Samples < MinimumSamples)
            {
                continue;
            }

            if (count.Empty / (double)count.Samples < EmptyShareToLock)
            {
                continue;
            }

            if (lowestEmpty is null || zoom < lowestEmpty)
            {
                lowestEmpty = zoom;
            }
        }

        if (lowestEmpty is not { } emptyZoom || emptyZoom - 1 < TileDetailMeter.MinZoom)
        {
            // Либо карта подробная, либо уже самый обзорный уровень:
            // запрещать приближение тут не за что.
            _limits.Remove(anchor);
            return;
        }

        _limits[anchor] = emptyZoom - 1;
    }

    /// <summary>Тайл <see cref="AnchorZoom"/>-го уровня, в который попадает проверяемый.</summary>
    private static TileIndex Anchor(TileIndex tile) =>
        tile.Zoom == AnchorZoom
            ? tile
            : new TileIndex(
                tile.X >> Math.Max(0, tile.Zoom - AnchorZoom),
                tile.Y >> Math.Max(0, tile.Zoom - AnchorZoom),
                AnchorZoom);

    /// <summary>Счётчики одного уровня: сколько всего посмотрели и сколько пустых.</summary>
    private struct LevelCount
    {
        /// <summary>Сколько тайлов уровня проверено.</summary>
        public int Samples;

        /// <summary>Сколько из них залито одним цветом.</summary>
        public int Empty;
    }
}
