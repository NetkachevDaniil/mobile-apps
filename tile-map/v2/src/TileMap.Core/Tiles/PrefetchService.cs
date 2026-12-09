using TileMap.Core.Geo;

namespace TileMap.Core.Tiles;

/// <summary>
/// Предварительная загрузка области в кеш: строит план по
/// <see cref="PrefetchPlanner"/> и скачивает тайлы один за другим,
/// сообщая о ходе работы.
/// </summary>
public sealed class PrefetchService
{
    /// <summary>Сколько тайлов разрешено скачать за одну операцию.</summary>
    public const int TileLimit = 4000;

    private readonly TileStore _store;

    /// <summary>Создаёт службу для указанного хранилища.</summary>
    public PrefetchService(TileStore store)
    {
        _store = store;
    }

    /// <summary>Ход загрузки: сколько готово из скольких.</summary>
    public event EventHandler<PrefetchProgress>? Progress;

    /// <summary>
    /// Скачивает область. Уже лежащие в кеше тайлы не перекачиваются.
    /// </summary>
    /// <param name="bounds">Область.</param>
    /// <param name="minZoom">Первый уровень.</param>
    /// <param name="maxZoom">Последний уровень.</param>
    /// <param name="language">Язык подписей на карте.</param>
    /// <param name="cancellationToken">Отмена.</param>
    /// <returns>Сколько тайлов реально скачано.</returns>
    public async Task<int> DownloadAsync(
        GeoBounds bounds,
        int minZoom,
        int maxZoom,
        string language = "ru",
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TileIndex> plan = PrefetchPlanner.Plan(bounds, minZoom, maxZoom, TileLimit);
        int downloaded = 0;

        for (int index = 0; index < plan.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // План строится в общей сетке, а хранилище работает в сетке поставщика.
            TileIndex tile = _store.Source.ToSourceTile(plan[index]);
            TileLoadResult? result = await _store
                .TryGetTileAsync(tile, language, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (result?.Origin == TileLoadOrigin.Network)
            {
                downloaded++;
            }

            Progress?.Invoke(this, new PrefetchProgress(index + 1, plan.Count));
        }

        return downloaded;
    }
}
