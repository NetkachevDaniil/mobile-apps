using TileMap.Cli.Infrastructure;
using TileMap.Core.Geo;
using TileMap.Core.Settings;
using TileMap.Core.Storage;
using TileMap.Core.Tiles;

namespace TileMap.Cli.Commands;

/// <summary>
/// Показывает адрес тайла для координаты и, если попросить, скачивает его в кеш.
/// </summary>
public sealed class TileCommand : IConsoleCommand
{
    /// <inheritdoc />
    public string Name => "tile";

    /// <inheritdoc />
    public string Description => "тайл для координаты: адрес и загрузка в кеш";

    /// <inheritdoc />
    public string Usage => "tilemap tile 55.7539 37.6208 12 --source osm";

    /// <inheritdoc />
    public async Task<int> RunAsync(Arguments arguments, CancellationToken cancellationToken)
    {
        arguments.Require(3, Usage);

        GeoPoint point = new(arguments.Number(0), arguments.Number(1));
        int zoom = arguments.Integer(2);

        if (!point.IsValid)
        {
            throw new CommandLineException("Координата вне допустимых пределов: широта -90…90, долгота -180…180.");
        }

        AppPaths paths = AppPaths.Default();
        AppSettings settings = await SettingsStore.LoadAsync(paths.SettingsFile, cancellationToken);
        string sourceId = arguments.Option("source", settings.SourceId)!;
        TileSource source = settings.FindSource(sourceId)
            ?? throw new CommandLineException($"Карта «{sourceId}» не найдена. Список: tilemap sources");

        TileIndex tile = source.ToSourceTile(TileMath.GeoToTile(point, Math.Clamp(zoom, 0, source.MaxZoom)));
        Console.WriteLine($"Точка: {point.ToDisplayString()}");
        Console.WriteLine($"Карта: {source.Name}");
        Console.WriteLine($"Тайл:  {tile}");

        if (!source.IsConfigured)
        {
            Console.WriteLine("Ключ этой карты не задан — адрес не собрать. Задайте ключ в приложении.");
            return 1;
        }

        Console.WriteLine($"Адрес: {source.GetTileUri(tile, settings.Language)}");

        using TileStore store = new(source, settings.ToCacheOptions(paths.CacheFolder));
        Console.WriteLine($"Файл кеша: {store.GetTilePath(tile)}");

        if (arguments.Has("save"))
        {
            TileLoadResult? result = await store.TryGetTileAsync(tile, settings.Language, cancellationToken: cancellationToken);
            if (result is null)
            {
                Console.WriteLine("Не удалось получить тайл: проверьте интернет и ключ.");
                return 1;
            }

            Console.WriteLine($"Получено: {result.Origin}, {result.Bytes.Length} байт");
        }

        return 0;
    }
}
