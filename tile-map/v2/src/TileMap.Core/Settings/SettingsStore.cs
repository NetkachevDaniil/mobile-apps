using System.Text.Json;
using TileMap.Core.Geo;

namespace TileMap.Core.Settings;

/// <summary>
/// Чтение и запись пользовательских настроек в JSON.
/// Запись идёт через временный файл, чтобы при сбое питания
/// на диске не остался наполовину записанный settings.json.
/// </summary>
public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Загружает настройки или отдаёт значения по умолчанию.</summary>
    /// <exception cref="InvalidDataException">Файл повреждён.</exception>
    public static async Task<AppSettings> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
        {
            return new AppSettings();
        }

        AppSettings? settings;
        try
        {
            await using FileStream stream = File.OpenRead(path);
            settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, JsonOptions, cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Файл настроек повреждён: {path}", exception);
        }

        if (settings is null)
        {
            throw new InvalidDataException($"Файл настроек пуст: {path}");
        }

        settings.Sources ??= [];
        settings.EnsureDefaultSources();
        Normalize(settings);
        return settings;
    }

    /// <summary>Сохраняет настройки, создавая папку при необходимости.</summary>
    public static async Task SaveAsync(AppSettings settings, string path, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        Normalize(settings);

        string? folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        string temporary = path + ".tmp";
        await using (FileStream stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, settings, JsonOptions, cancellationToken);
        }

        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>
    /// Приводит значения к разумным пределам. Настройки правит человек,
    /// а значит в файле может оказаться что угодно.
    /// </summary>
    public static void Normalize(AppSettings settings)
    {
        if (settings.Language is not ("ru" or "en"))
        {
            settings.Language = "ru";
        }

        settings.StartLatitude = Math.Clamp(settings.StartLatitude, -TileMath.MaxLatitude, TileMath.MaxLatitude);
        settings.StartLongitude = Math.Clamp(settings.StartLongitude, -180, 180);
        settings.StartZoom = Math.Clamp(settings.StartZoom, 0, TileMath.MaxZoom);

        settings.CacheMaxAgeDays = Math.Clamp(settings.CacheMaxAgeDays, 0, 3650);
        settings.CacheLimitMegabytes = Math.Clamp(settings.CacheLimitMegabytes, 16, 16384);
        settings.ParallelDownloads = Math.Clamp(settings.ParallelDownloads, 1, 12);
        settings.PrefetchMinZoom = Math.Clamp(settings.PrefetchMinZoom, 0, TileMath.MaxZoom);
        settings.PrefetchMaxZoom = Math.Clamp(settings.PrefetchMaxZoom, settings.PrefetchMinZoom, TileMath.MaxZoom);

        if (settings.Sources.Count == 0)
        {
            settings.Sources = [.. Tiles.TileSource.CreateDefaults()];
        }

        if (settings.FindSource(settings.SourceId) is null)
        {
            settings.SourceId = settings.Sources[0].Id;
        }
    }
}
