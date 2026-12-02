using TileMap.Core.Tiles;

namespace TileMap.Core.Settings;

/// <summary>Тема оформления приложения.</summary>
public enum AppTheme
{
    /// <summary>Светлая: белые панели, тёмный текст.</summary>
    Light = 0,

    /// <summary>Тёмная: графитовые панели, светлый текст.</summary>
    Dark = 1,
}

/// <summary>
/// Пользовательские настройки: карта, язык, тема, кеш и предзагрузка.
/// Лежат в settings.json рядом с кешем.
/// </summary>
public sealed class AppSettings
{
    /// <summary>Идентификатор выбранной карты.</summary>
    public string SourceId { get; set; } = "osm";

    /// <summary>Широта, на которой открылась карта в прошлый раз.</summary>
    public double StartLatitude { get; set; } = 55.7539;

    /// <summary>Долгота, на которой открылась карта в прошлый раз.</summary>
    public double StartLongitude { get; set; } = 37.6208;

    /// <summary>Уровень, на котором открылась карта в прошлый раз.</summary>
    public double StartZoom { get; set; } = 12;

    /// <summary>Язык интерфейса: "ru" или "en".</summary>
    public string Language { get; set; } = "ru";

    /// <summary>Тема оформления.</summary>
    public AppTheme Theme { get; set; } = AppTheme.Light;

    /// <summary>Показывать сетку тайлов (для отладки кеша).</summary>
    public bool ShowTileGrid { get; set; }

    /// <summary>Показывать координаты курсора.</summary>
    public bool ShowCoordinates { get; set; } = true;

    /// <summary>Сколько дней тайл считается свежим без проверки на сервере.</summary>
    public int CacheMaxAgeDays { get; set; } = 30;

    /// <summary>Предельный размер кеша в мегабайтах.</summary>
    public int CacheLimitMegabytes { get; set; } = 400;

    /// <summary>Работать только с уже скачанными тайлами.</summary>
    public bool OfflineOnly { get; set; }

    /// <summary>Сколько тайлов скачивать одновременно.</summary>
    public int ParallelDownloads { get; set; } = 6;

    /// <summary>Первый уровень предзагрузки области.</summary>
    public int PrefetchMinZoom { get; set; } = 10;

    /// <summary>Последний уровень предзагрузки области.</summary>
    public int PrefetchMaxZoom { get; set; } = 14;

    /// <summary>Список известных карт вместе с ключами.</summary>
    public List<TileSource> Sources { get; set; } = [.. TileSource.CreateDefaults()];

    /// <summary>Находит карту по идентификатору.</summary>
    public TileSource? FindSource(string id) =>
        Sources.Find(source => string.Equals(source.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Возвращает карту для работы. Если выбранная недоступна (нет ключа),
    /// берётся первая настроенная, чтобы приложение не осталось без карты.
    /// </summary>
    public TileSource GetActiveSource()
    {
        TileSource? selected = FindSource(SourceId);
        if (selected is { IsConfigured: true })
        {
            return selected;
        }

        return Sources.Find(source => source.IsConfigured)
            ?? throw new InvalidOperationException("Нет ни одной доступной карты.");
    }

    /// <summary>Собирает настройки кеша для хранилища тайлов.</summary>
    public TileCacheOptions ToCacheOptions(string cacheFolder) => new()
    {
        RootDirectory = cacheFolder,
        MaxAgeDays = CacheMaxAgeDays,
        LimitMegabytes = CacheLimitMegabytes,
        OfflineOnly = OfflineOnly,
        MaxParallelDownloads = ParallelDownloads,
    };

    /// <summary>Идентификаторы карт, которых больше нет в приложении.</summary>
    private static readonly string[] RemovedSourceIds = ["light", "dark"];

    /// <summary>
    /// Приводит список карт к текущей версии приложения: убирает исчезнувшие,
    /// добавляет новые и обновляет описания встроенных, сохраняя ключи.
    /// </summary>
    public void EnsureDefaultSources()
    {
        Sources.RemoveAll(source => RemovedSourceIds.Contains(source.Id, StringComparer.OrdinalIgnoreCase));

        foreach (TileSource template in TileSource.CreateDefaults())
        {
            int index = Sources.FindIndex(source => string.Equals(source.Id, template.Id, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
            {
                Sources.Add(template);
                continue;
            }

            // Настройки хранят адреса и подписи прошлых версий: берём свежие.
            // Ключ пользователя не теряем, а если у него пусто — подставляем
            // ключ из каталога (так 2ГИС работает сразу после обновления).
            string? saved = Sources[index].ApiKey;
            string? key = string.IsNullOrWhiteSpace(saved) ? template.ApiKey : saved;
            Sources[index] = template with { ApiKey = key };
        }

        if (FindSource(SourceId) is null && Sources.Count > 0)
        {
            SourceId = Sources[0].Id;
        }
    }

    /// <summary>Возвращает копию настроек: удобно сохранять состояние на диск.</summary>
    public AppSettings Clone()
    {
        AppSettings copy = (AppSettings)MemberwiseClone();
        copy.Sources = [.. Sources];
        return copy;
    }
}
