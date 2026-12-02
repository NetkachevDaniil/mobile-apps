using TileMap.Core.Geo;
using TileMap.Core.Tiles;

namespace TileMap.Desktop.Services;

/// <summary>
/// Замер одного тайла: что на нём оказалось. Нужен, чтобы сессия решила,
/// до какого уровня можно приближаться в этом месте.
/// </summary>
public sealed class TileDetailEventArgs : EventArgs
{
    /// <summary>Готовит данные замера.</summary>
    /// <param name="tile">Адрес тайла.</param>
    /// <param name="detail">Что на нём нарисовано.</param>
    public TileDetailEventArgs(TileIndex tile, TileDetail detail)
    {
        Tile = tile;
        Detail = detail;
    }

    /// <summary>Адрес проверенного тайла.</summary>
    public TileIndex Tile { get; }

    /// <summary>Что оказалось на тайле.</summary>
    public TileDetail Detail { get; }
}
