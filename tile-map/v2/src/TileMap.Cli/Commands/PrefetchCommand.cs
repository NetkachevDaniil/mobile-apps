using TileMap.Cli.Infrastructure;
using TileMap.Core.Geo;
using TileMap.Core.Settings;
using TileMap.Core.Storage;
using TileMap.Core.Tiles;

namespace TileMap.Cli.Commands;

/// <summary>
/// Скачивает в кеш область карты: юг, запад, север, восток и диапазон уровней.
/// </summary>
public sealed class PrefetchCommand : IConsoleCommand
{
    /// <inheritdoc />
    public string Name => "prefetch";

    /// <inheritdoc />
    public string Description => "загрузка области в кеш (юг запад север восток, уровни)";

    /// <inheritdoc />
    public string Usage => "tilemap prefetch 55.74 37.59 55.77 37.66 10 13 --source osm";

    /// <inheritdoc />
    public async Task<int> RunAsync(Arguments arguments, CancellationToken cancellationToken)
    {
        arguments.Require(6, Usage);

        GeoBounds area = new(
            South: arguments.Number(0),
            West: arguments.Number(1),
            North: arguments.Number(2),
            East: arguments.Number(3));

        int minZoom = arguments.Integer(4);
        int maxZoom = arguments.Integer(5);

        if (!area.IsValid)
        {
            throw new CommandLineException("Область задана неверно: нужны юг < север и запад < восток.");
        }

        if (minZoom < 0 || maxZoom > TileMath.MaxZoom || minZoom > maxZoom)
        {
            throw new CommandLineException($"Уровни должны идти по возрастанию и быть не больше {TileMath.MaxZoom}.");
        }

        AppPaths paths = AppPaths.Default();
        AppSettings settings = await SettingsStore.LoadAsync(paths.SettingsFile, cancellationToken);
        string sourceId = arguments.Option("source", settings.SourceId)!;
        TileSource source = settings.FindSource(sourceId)
            ?? throw new CommandLineException($"Карта «{sourceId}» не найдена. Список: tilemap sources");

        if (!source.IsConfigured)
        {
            Console.WriteLine($"Для карты «{source.Name}» не задан ключ — загрузка невозможна.");
            return 1;
        }

        int planned = PrefetchPlanner.Estimate(area, minZoom, maxZoom);
        int limit = Math.Min(planned, PrefetchService.TileLimit);

        Console.WriteLine($"Карта:   {source.Name}");
        Console.WriteLine($"Область: {area}");
        Console.WriteLine($"Уровни:  {minZoom}…{maxZoom}");
        Console.WriteLine($"Тайлов:  {planned} (будет загружено не больше {limit})");

        if (!source.AllowsPrefetch)
        {
            Console.WriteLine();
            Console.WriteLine("Внимание: правила этого сервера не разрешают массовую загрузку.");
            Console.WriteLine("Загружайте небольшими кусками — по одной экранной области.");
        }

        using TileStore store = new(source, settings.ToCacheOptions(paths.CacheFolder));
        PrefetchService service = new(store);
        int lastShown = -1;

        service.Progress += (_, progress) =>
        {
            int percent = (int)(progress.Fraction * 100);
            if (percent / 10 != lastShown)
            {
                lastShown = percent / 10;
                Console.WriteLine($"  {percent,3}%  {progress}");
            }
        };

        int downloaded = await service.DownloadAsync(area, minZoom, maxZoom, settings.Language, cancellationToken);
        (long bytes, long tiles) = await store.MeasureAsync(cancellationToken);

        Console.WriteLine();
        Console.WriteLine($"Скачано новых: {downloaded}");
        Console.WriteLine($"В кеше:       {tiles} тайлов, {bytes / 1024.0 / 1024.0:F1} МБ");
        Console.WriteLine($"Папка:        {paths.CacheFolder}");
        return 0;
    }
}
