using System.Globalization;
using System.Net;
using TileMap.Core.Geo;

namespace TileMap.Core.Tiles;

/// <summary>
/// Локальный кеш тайлов: отдаёт картинку с диска, скачивает недостающую,
/// обновляет устаревшую условным запросом и следит за размером папки.
/// </summary>
/// <remarks>
/// Один экземпляр обслуживает одну карту (один поставщик). Класс не знает
/// про интерфейс: он возвращает байты PNG, а рисованием занимается приложение.
/// </remarks>
public sealed class TileStore : IDisposable
{
    /// <summary>Предел размера одного файла — защита от ошибочного адреса.</summary>
    private const long MaxTileBytes = 4L * 1024 * 1024;

    private static readonly HttpClient SharedClient = CreateHttpClient();

    private readonly HttpClient _client;
    private readonly SemaphoreSlim _downloadGate;
    private readonly string _folder;
    private readonly object _emptyGate = new();
    private readonly HashSet<string> _emptyTiles = new(StringComparer.Ordinal);
    private readonly bool _overlay;
    private bool _disposed;

    /// <summary>Создаёт хранилище для конкретной карты.</summary>
    /// <param name="source">Поставщик тайлов.</param>
    /// <param name="options">Настройки кеша.</param>
    /// <param name="statistics">Счётчики; если не передать — создадутся свои.</param>
    /// <param name="client">HTTP-клиент; подменяется в тестах.</param>
    public TileStore(
        TileSource source,
        TileCacheOptions options,
        TileStatistics? statistics = null,
        HttpClient? client = null,
        bool overlay = false)
    {
        Source = source;
        Options = options.Validate();
        Statistics = statistics ?? new TileStatistics();
        _client = client ?? SharedClient;
        _overlay = overlay;
        _downloadGate = new SemaphoreSlim(Options.MaxParallelDownloads, Options.MaxParallelDownloads);
        string folder = overlay ? MakeSafeName(source.Id) + "-labels" : MakeSafeName(source.Id);
        _folder = Path.Combine(Options.RootDirectory, folder, source.CacheSlug + (overlay ? "l" : string.Empty));
    }

    /// <summary>Активная карта.</summary>
    public TileSource Source { get; }

    /// <summary>Настройки кеша.</summary>
    public TileCacheOptions Options { get; }

    /// <summary>Счётчики для панели настроек.</summary>
    public TileStatistics Statistics { get; }

    /// <summary>Папка, в которой лежат тайлы этой карты.</summary>
    public string Folder => _folder;
/// <summary>Путь файла тайла внутри кеша.</summary>
    public string GetTilePath(TileIndex tile) => Path.Combine(
        _folder,
        tile.Zoom.ToString(CultureInfo.InvariantCulture),
        tile.X.ToString(CultureInfo.InvariantCulture),
        tile.Y.ToString(CultureInfo.InvariantCulture) + ".png");

    /// <summary>
    /// Возвращает тайл: из кеша, из сети или старую копию, если сеть недоступна.
    /// <c>null</c> означает «данных нет» — рисовать вместо тайла нечего.
    /// Исключения наружу не выходят: карта не должна падать из-за одного тайла.
    /// </summary>
    /// <param name="tile">Адрес тайла.</param>
    /// <param name="language">Язык подписей на карте.</param>
    /// <param name="forceRefresh">
    /// <c>true</c> — проверить тайл на сервере, даже если копия свежая (обновление по F5).
    /// </param>
    /// <param name="cancellationToken">Отмена загрузки.</param>
    public async Task<TileLoadResult?> TryGetTileAsync(
        TileIndex tile,
        string language = "ru",
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        string path = GetTilePath(tile);
        bool hasFile = File.Exists(path);

        if (!forceRefresh && IsMissing(path))
        {
            // Поставщик здесь Землю не покрывает: сети делать нечего.
            return null;
        }

        if (hasFile && !forceRefresh && IsFresh(path))
        {
            byte[]? cached = ReadFile(path);
            if (cached is not null)
            {
                Statistics.RecordCacheHit();
                return new TileLoadResult(tile, cached, TileLoadOrigin.Cache, File.GetLastWriteTimeUtc(path));
            }
        }

        if (Options.OfflineOnly)
        {
            byte[]? offline = hasFile ? ReadFile(path) : null;
            return offline is null
                ? null
                : new TileLoadResult(tile, offline, TileLoadOrigin.StaleCache, File.GetLastWriteTimeUtc(path));
        }

        await _downloadGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await DownloadAsync(tile, language, path, hasFile, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _downloadGate.Release();
        }
    }

    /// <summary>Считает, сколько места занимает кеш.</summary>
    public Task<(long Bytes, long Tiles)> MeasureAsync(CancellationToken cancellationToken = default) =>
        Task.Run(
            () =>
            {
                if (!Directory.Exists(Options.RootDirectory))
                {
                    return (0L, 0L);
                }

                long bytes = 0;
                long tiles = 0;
                foreach (string file in Directory.EnumerateFiles(Options.RootDirectory, "*.png", SearchOption.AllDirectories))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    bytes += new FileInfo(file).Length;
                    tiles++;
                }

                Statistics.SetDiskUsage(bytes, tiles);
                return (bytes, tiles);
            },
            cancellationToken);

    /// <summary>Удаляет самые старые тайлы, пока кеш не станет меньше предела.</summary>
    /// <returns>Сколько байт освобождено.</returns>
    public async Task<long> TrimAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(Options.RootDirectory))
        {
            return 0;
        }

        FileInfo[] files = await Task.Run(
            () => new DirectoryInfo(Options.RootDirectory)
                .EnumerateFiles("*.png", SearchOption.AllDirectories)
                .OrderBy(file => file.LastWriteTimeUtc)
                .ToArray(),
            cancellationToken).ConfigureAwait(false);

        long total = files.Sum(file => file.Length);
        long target = Options.LimitMegabytes * 1024L * 1024L * 9 / 10;
        long removed = 0;

        foreach (FileInfo file in files)
        {
            if (total <= target)
            {
                break;
            }

            cancellationToken.ThrowIfCancellationRequested();
            total -= file.Length;
            removed += file.Length;
            DeleteQuietly(file.FullName);
            DeleteQuietly(file.FullName + ".meta");
        }

        await MeasureAsync(cancellationToken).ConfigureAwait(false);
        return removed;
    }

    /// <summary>Полностью очищает кеш всех карт.</summary>
    public void Clear()
    {
        if (!Directory.Exists(Options.RootDirectory))
        {
            return;
        }

        foreach (string directory in Directory.EnumerateDirectories(Options.RootDirectory))
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Занятый файл не должен мешать удалить остальное.
            }
        }

        Statistics.SetDiskUsage(0, 0);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _downloadGate.Dispose();
    }

    /// <summary>Скачивает тайл или проверяет актуальность локальной копии.</summary>
    private async Task<TileLoadResult?> DownloadAsync(
        TileIndex tile,
        string language,
        string path,
        bool hasFile,
        CancellationToken cancellationToken)
    {
        Uri uri;
        try
        {
            uri = _overlay ? Source.GetOverlayUri(tile, language) : Source.GetTileUri(tile, language);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentOutOfRangeException)
        {
            // Карта без ключа или уровень вне диапазона: сети тут делать нечего.
            Statistics.RecordFailure();
            return hasFile ? ReadCached(tile, path) : null;
        }

        TileMetadata metadata = hasFile ? TileMetadata.Load(path + ".meta") : new TileMetadata();
        using HttpRequestMessage request = new(HttpMethod.Get, uri);

        if (metadata.ETag is { Length: > 0 })
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", metadata.ETag);
        }

        if (metadata.LastModified is { } lastModified)
        {
            request.Headers.IfModifiedSince = lastModified;
        }

        try
        {
            using HttpResponseMessage response = await _client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotModified && hasFile)
            {
                // Картинка та же: продлеваем срок хранения, чтобы не спрашивать снова каждый раз.
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                Statistics.RecordNotModified();
                return ReadCached(tile, path, TileLoadOrigin.NotModified);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                Statistics.RecordFailure();
                return hasFile ? ReadCached(tile, path) : null;
            }

            // 204 — у поставщика здесь просто нет карты: так ведёт себя 2ГИС
            // вне России и СНГ. Это не сбой, в счётчик ошибок такое не пишем.
            if (response.StatusCode == HttpStatusCode.NoContent)
            {
                ForgetTileIsMissing(path);
                return hasFile ? ReadCached(tile, path) : null;
            }

            response.EnsureSuccessStatusCode();

            if (response.Content.Headers.ContentLength is { } declared && declared > MaxTileBytes)
            {
                Statistics.RecordFailure();
                return hasFile ? ReadCached(tile, path) : null;
            }

            byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            if (bytes.Length == 0)
            {
                ForgetTileIsMissing(path);
                return hasFile ? ReadCached(tile, path) : null;
            }

            if (bytes.Length > MaxTileBytes)
            {
                Statistics.RecordFailure();
                return hasFile ? ReadCached(tile, path) : null;
            }

            SaveTile(path, bytes);
            new TileMetadata
            {
                ETag = response.Headers.ETag?.Tag,
                LastModified = response.Content.Headers.LastModified,
            }.Save(path + ".meta");

            Statistics.RecordDownload();
            return new TileLoadResult(tile, bytes, TileLoadOrigin.Network, DateTimeOffset.UtcNow);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or IOException)
        {
            // Сети нет или сервер молчит: показываем то, что уже есть на диске.
            Statistics.RecordFailure();
            return hasFile ? ReadCached(tile, path) : null;
        }
    }

    /// <summary>Читает ранее скачанный тайл, помечая его как устаревший.</summary>
    private TileLoadResult? ReadCached(TileIndex tile, string path, TileLoadOrigin origin = TileLoadOrigin.StaleCache)
    {
        byte[]? bytes = ReadFile(path);
        return bytes is null
            ? null
            : new TileLoadResult(tile, bytes, origin, File.GetLastWriteTimeUtc(path));
    }

    /// <summary>
    /// Запоминает, что тайла у поставщика нет: иначе карта на каждом кадре
    /// снова спрашивала бы сервер про пустое место.
    /// </summary>
    private void ForgetTileIsMissing(string path)
    {
        lock (_emptyGate)
        {
            _emptyTiles.Add(path);
        }
    }

    /// <summary>Тайл уже спрашивали, и сервер ответил, что здесь пусто.</summary>
    private bool IsMissing(string path)
    {
        lock (_emptyGate)
        {
            return _emptyTiles.Contains(path);
        }
    }

    /// <summary>Свежая ли копия: срок берётся из настроек карты и из настроек кеша.</summary>
    private bool IsFresh(string path)
    {
        int days = Math.Min(Options.MaxAgeDays, Source.CacheDays);
        if (days <= 0)
        {
            return false;
        }

        DateTime expires = File.GetLastWriteTimeUtc(path).AddDays(days);
        return expires > DateTime.UtcNow;
    }

    private static byte[]? ReadFile(string path)
    {
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void SaveTile(string path, byte[] bytes)
    {
        try
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Пишем через временный файл: если приложение закроют посередине,
            // в кеше не останется половины картинки.
            string temporary = path + ".tmp";
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Не смогли сохранить — тайл всё равно покажем из памяти.
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Чистка кеша — вспомогательная операция.
        }
    }

    /// <summary>Оставляет в имени папки только буквы, цифры, дефис и подчёркивание.</summary>
    private static string MakeSafeName(string id)
    {
        char[] safe = id.Where(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_').ToArray();
        return safe.Length == 0 ? "map" : new string(safe);
    }

    private static HttpClient CreateHttpClient()
    {
        HttpClientHandler handler = new() { AutomaticDecompression = DecompressionMethods.All };
        HttpClient client = new(handler) { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("TileMap/1.0 (educational .NET map viewer)");
        return client;
    }
}
