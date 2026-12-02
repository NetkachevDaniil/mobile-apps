namespace TileMap.Core.Tiles;

/// <summary>Откуда взялась картинка тайла.</summary>
public enum TileLoadOrigin
{
    /// <summary>Готовая копия из локального кеша.</summary>
    Cache,

    /// <summary>Скачано из сети.</summary>
    Network,

    /// <summary>Сервер подтвердил, что копия не изменилась (ответ 304).</summary>
    NotModified,

    /// <summary>Сеть не ответила, показана старая копия.</summary>
    StaleCache,
}
