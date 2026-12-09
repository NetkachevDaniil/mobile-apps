using System.Security.Cryptography;
using System.Text;
using TileMap.Core.Geo;

namespace TileMap.Core.Tiles;

/// <summary>
/// Описание поставщика тайлов: шаблон адреса, подпись об авторстве и условия.
/// Поставщик — это просто данные, поэтому переключение между картами
/// не требует отдельного кода для каждой из них.
/// </summary>
public sealed record TileSource
{
    /// <summary>Короткий идентификатор: попадает в настройки и в папку кеша.</summary>
    public required string Id { get; init; }

    /// <summary>Название для списка карт в интерфейсе.</summary>
    public required string Name { get; init; }

    /// <summary>
    /// Шаблон адреса тайла. Поддерживаются метки:
    /// {z}, {x}, {y}, {s} (поддомен из <see cref="Subdomains"/>),
    /// {key} (ключ API) и {lang} (язык подписей на карте).
    /// </summary>
    public required string UrlTemplate { get; init; }

    /// <summary>Подпись об авторстве — её обязательно показывать поверх карты.</summary>
    public required string Attribution { get; init; }

    /// <summary>
    /// Второй слой поверх основного: у гибрида это прозрачные подписи и дороги
    /// на снимках. Пусто — наложения нет.
    /// </summary>
    public string OverlayUrlTemplate { get; init; } = string.Empty;

    /// <summary>Поверх карты нужно нарисовать второй слой.</summary>
    public bool HasOverlay => OverlayUrlTemplate.Length > 0;

    /// <summary>Ключ API, если поставщик его требует. Хранится в настройках пользователя.</summary>
    public string? ApiKey { get; init; }

    /// <summary>Доступные поддомены сервера, например "abc". Пусто — поддомен не нужен.</summary>
    public string Subdomains { get; init; } = string.Empty;

    /// <summary>Наименьший уровень, который отдаёт поставщик.</summary>
    public int MinZoom { get; init; }

    /// <summary>Наибольший уровень, который отдаёт поставщик.</summary>
    public int MaxZoom { get; init; } = 19;

    /// <summary>
    /// Семейство карт: у одного поставщика бывает несколько видов
    /// (схема, спутник, гибрид). По нему строятся списки в интерфейсе.
    /// </summary>
    public string Family { get; init; } = string.Empty;

    /// <summary>Вид карты внутри семейства: «Схема», «Спутник», «Гибрид», «Рельеф».</summary>
    public string StyleName { get; init; } = string.Empty;

    /// <summary>
    /// Сторона одной картинки тайла. У большинства поставщиков 256,
    /// но есть и «жирные» тайлы 512 — они вдвое чётче на экране.
    /// </summary>
    public int TilePixels { get; init; } = 256;

    /// <summary>
    /// Проекция, в которой поставщик нарезает тайлы. По умолчанию сферический
    /// Меркатор; Яндекс отдаёт тайлы в эллипсоидальном, и номер строки там другой.
    /// </summary>
    public TileProjection Projection { get; init; }

    /// <summary>Ключ семейства: если не задан, семейство совпадает с идентификатором.</summary>
    public string FamilyId => string.IsNullOrEmpty(Family) ? Id : Family;

    /// <summary>Название семейства для списка провайдеров.</summary>
    public string ProviderName => FamilyId switch
    {
        "yandex" => "Яндекс",
        "google" => "Google",
        "osm" => "OpenStreetMap",
        "topo" => "OpenTopoMap",
        "esri" => "Esri",
        _ => Name,
    };

    /// <summary>Сколько дней тайл считается свежим, если сервер не сказал своего.</summary>
    public int CacheDays { get; init; } = 30;

    /// <summary>Разрешена ли предварительная загрузка области (у общинных серверов — нет).</summary>
    public bool AllowsPrefetch { get; init; }

    /// <summary>Нужен ли ключ: он есть в шаблоне адреса.</summary>
    public bool NeedsKey => UrlTemplate.Contains("{key}", StringComparison.Ordinal);

    /// <summary>Источник можно использовать прямо сейчас.</summary>
    public bool IsConfigured => !NeedsKey || !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>
    /// Стабильный фрагмент пути кеша. Считается из шаблона и ключа,
    /// поэтому разные ключи не смешивают картинки.
    /// </summary>
    public string CacheSlug => Convert
        .ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{UrlTemplate}|{ApiKey}")))[..12];

    /// <summary>Собирает адрес картинки тайла.</summary>
    /// <param name="tile">Адрес тайла.</param>
    /// <param name="language">Язык интерфейса: "ru" или "en".</param>
    public Uri GetTileUri(TileIndex tile, string language = "ru") =>
        BuildUri(UrlTemplate, tile, language);

    /// <summary>Собирает адрес картинки второго слоя — подписей гибрида.</summary>
    /// <param name="tile">Адрес тайла.</param>
    /// <param name="language">Язык интерфейса: "ru" или "en".</param>
    public Uri GetOverlayUri(TileIndex tile, string language = "ru") =>
        BuildUri(OverlayUrlTemplate, tile, language);

    /// <summary>Подставляет координаты в шаблон адреса.</summary>
    private Uri BuildUri(string template, TileIndex tile, string language)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException($"Для карты «{Name}» не задан ключ API.");
        }

        if (tile.Zoom < MinZoom || tile.Zoom > MaxZoom)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tile),
                $"Карта «{Name}» работает на уровнях {MinZoom}…{MaxZoom}.");
        }

        int perAxis = TileMath.TilesPerAxis(tile.Zoom);
        if (tile.X < 0 || tile.X >= perAxis || tile.Y < 0 || tile.Y >= perAxis)
        {
            throw new ArgumentOutOfRangeException(nameof(tile), $"Недопустимый тайл: {tile}.");
        }

        string url = template
            .Replace("{z}", tile.Zoom.ToString(), StringComparison.Ordinal)
            .Replace("{x}", tile.X.ToString(), StringComparison.Ordinal)
            .Replace("{y}", tile.Y.ToString(), StringComparison.Ordinal)
            .Replace("{lang}", language == "en" ? "en_US" : "ru_RU", StringComparison.Ordinal)
            .Replace("{scale}", TilePixels > 256 ? "2" : "1", StringComparison.Ordinal)
            .Replace("{key}", Uri.EscapeDataString(ApiKey ?? string.Empty), StringComparison.Ordinal);

        if (Subdomains.Length > 0)
        {
            char subdomain = Subdomains[Math.Abs(tile.X + tile.Y) % Subdomains.Length];
            url = url.Replace("{s}", subdomain.ToString(), StringComparison.Ordinal);
        }

        return new Uri(url, UriKind.Absolute);
    }

    /// <summary>
    /// Переводит тайл из общей сферической сетки в сетку самого поставщика.
    /// Все адреса и файлы кеша считаются уже в этой сетке: у Яндекса строка
    /// другая (для Москвы на z16 — 20545 вместо 20488).
    /// </summary>
    /// <param name="tile">Тайл в сферической сетке приложения.</param>
    public TileIndex ToSourceTile(TileIndex tile) =>
        Projection == TileProjection.EllipsoidalMercator ? TileMath.ToEllipsoidalTile(tile) : tile;

    /// <summary>
    /// Встроенный список карт. Ключи сюда не вписаны: их задаёт пользователь
    /// в настройках или файле settings.json.
    /// </summary>
    public static IReadOnlyList<TileSource> CreateDefaults() =>
    [
        new()
        {
            Id = "osm",
            Name = "OpenStreetMap",
            UrlTemplate = "https://tile.openstreetmap.org/{z}/{x}/{y}.png",
            Attribution = "© OpenStreetMap contributors",
            Family = "osm",
            StyleName = "Схема",
            MaxZoom = 19,
            CacheDays = 7,
            AllowsPrefetch = false,
        },
        new()
        {
            Id = "topo",
            Name = "OpenTopoMap",
            UrlTemplate = "https://tile.opentopomap.org/{z}/{x}/{y}.png",
            Attribution = "© OpenTopoMap (CC-BY-SA)",
            Family = "topo",
            StyleName = "Рельеф",
            MaxZoom = 17,
            CacheDays = 7,
            AllowsPrefetch = false,
        },
        new()
        {
            Id = "yandex",
            Name = "Яндекс Схема",
            UrlTemplate = "https://core-renderer-tiles.maps.yandex.net/tiles?l=map&x={x}&y={y}&z={z}&scale={scale}&lang={lang}",
            Attribution = "© Яндекс",
            Family = "yandex",
            StyleName = "Схема",
            TilePixels = 512,
            Projection = TileProjection.EllipsoidalMercator,
            MaxZoom = 21,
            CacheDays = 7,
        },
        new()
        {
            Id = "yandex-sat",
            Name = "Яндекс Спутник",
            // Снимки лежат на отдельном хосте core-sat: на core-renderer
            // этот слой отдаёт 404, из-за чего карта была чёрной.
            UrlTemplate = "https://core-sat.maps.yandex.net/tiles?l=sat&v=3.1139.0&x={x}&y={y}&z={z}&scale={scale}&lang={lang}",
            Attribution = "© Яндекс",
            Family = "yandex",
            StyleName = "Спутник",
            TilePixels = 512,
            Projection = TileProjection.EllipsoidalMercator,
            MaxZoom = 19,
            CacheDays = 30,
        },
        new()
        {
            Id = "yandex-hyb",
            Name = "Яндекс Гибрид",
            // Гибрид — снимки плюс отдельный прозрачный слой подписей и дорог:
            // на core-sat слой l=skl игнорируется и отдаёт тот же снимок.
            UrlTemplate = "https://core-sat.maps.yandex.net/tiles?l=sat&v=3.1139.0&x={x}&y={y}&z={z}&scale={scale}&lang={lang}",
            OverlayUrlTemplate = "https://core-renderer-tiles.maps.yandex.net/tiles?l=skl&x={x}&y={y}&z={z}&scale={scale}&lang={lang}",
            Attribution = "© Яндекс",
            Family = "yandex",
            StyleName = "Гибрид",
            TilePixels = 512,
            Projection = TileProjection.EllipsoidalMercator,
            MaxZoom = 19,
            CacheDays = 30,
        },
        new()
        {
            Id = "google",
            Name = "Google Схема",
            UrlTemplate = "https://mt{s}.google.com/vt/lyrs=m&x={x}&y={y}&z={z}",
            Attribution = "© Google",
            Family = "google",
            StyleName = "Схема",
            Subdomains = "0123",
            MaxZoom = 20,
            CacheDays = 7,
        },
        new()
        {
            Id = "google-sat",
            Name = "Google Спутник",
            UrlTemplate = "https://mt{s}.google.com/vt/lyrs=s&x={x}&y={y}&z={z}",
            Attribution = "© Google",
            Family = "google",
            StyleName = "Спутник",
            Subdomains = "0123",
            MaxZoom = 20,
            CacheDays = 30,
        },
        new()
        {
            Id = "google-hyb",
            Name = "Google Гибрид",
            UrlTemplate = "https://mt{s}.google.com/vt/lyrs=y&x={x}&y={y}&z={z}",
            Attribution = "© Google",
            Family = "google",
            StyleName = "Гибрид",
            Subdomains = "0123",
            MaxZoom = 20,
            CacheDays = 30,
        },
        new()
        {
            Id = "google-ter",
            Name = "Google Рельеф",
            UrlTemplate = "https://mt{s}.google.com/vt/lyrs=p&x={x}&y={y}&z={z}",
            Attribution = "© Google",
            Family = "google",
            StyleName = "Рельеф",
            Subdomains = "0123",
            MaxZoom = 20,
            CacheDays = 14,
        },
        new()
        {
            Id = "sat",
            Name = "Спутник (Esri)",
            UrlTemplate = "https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}",
            Attribution = "© Esri, Maxar, Earthstar Geographics",
            Family = "esri",
            StyleName = "Спутник",
            MaxZoom = 19,
            CacheDays = 30,
        },
    ];
}
