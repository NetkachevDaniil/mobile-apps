using TileMap.Core.Geo;

namespace TileMap.Core.Tiles;

/// <summary>
/// Результат получения тайла: сами байты картинки и сведения о том,
/// откуда они взялись. Байты, а не картинка: библиотека не зависит
/// от графической платформы и одинаково работает в WPF и в консоли.
/// </summary>
/// <param name="Tile">Адрес тайла.</param>
/// <param name="Bytes">Содержимое файла изображения.</param>
/// <param name="Origin">Источник данных.</param>
/// <param name="StoredAt">Когда копия была получена.</param>
public sealed record TileLoadResult(
    TileIndex Tile,
    byte[] Bytes,
    TileLoadOrigin Origin,
    DateTimeOffset StoredAt)
{
    /// <summary>Данные пришли из локального кеша и не потребовали сети.</summary>
    public bool FromCache => Origin is TileLoadOrigin.Cache or TileLoadOrigin.NotModified or TileLoadOrigin.StaleCache;
}
