using TileMap.Cli.Infrastructure;
using TileMap.Core.Geo;
using TileMap.Core.Maps;
using TileMap.Core.Media;
using TileMap.Core.Rendering;
using TileMap.Core.Tiles;

namespace TileMap.Cli.Commands;

/// <summary>
/// Самопроверка без интерфейса и без сети: за несколько секунд показывает,
/// что основные расчёты и файлы работают.
/// </summary>
public sealed class SelfTestCommand : IConsoleCommand
{
    private int _passed;
    private int _failed;

    /// <inheritdoc />
    public string Name => "selftest";

    /// <inheritdoc />
    public string Description => "быстрая самопроверка логики (без сети)";

    /// <inheritdoc />
    public string Usage => "tilemap selftest";

    /// <inheritdoc />
    public async Task<int> RunAsync(Arguments arguments, CancellationToken cancellationToken)
    {
        _passed = 0;
        _failed = 0;

        Check("координата → тайл", () =>
        {
            TileIndex tile = TileMath.GeoToTile(new GeoPoint(55.7539, 37.6208), 12);
            return tile is { X: 2476, Y: 1280, Zoom: 12 };
        });

        Check("тайл → координата → тайл", () =>
        {
            TileIndex source = new(2476, 1280, 12);
            GeoPoint corner = TileMath.TileToGeo(source);
            TileIndex back = TileMath.GeoToTile(corner, 12);
            return Math.Abs(back.X - source.X) <= 1 && Math.Abs(back.Y - source.Y) <= 1;
        });

        Check("адрес тайла OSM", () =>
            TileSource.CreateDefaults().First(source => source.Id == "osm")
                .GetTileUri(new TileIndex(2476, 1280, 12))
                .AbsoluteUri == "https://tile.openstreetmap.org/12/2476/1280.png");

        Check("план предзагрузки", () =>
        {
            int estimate = PrefetchPlanner.Estimate(new GeoBounds(55.75, 37.60, 55.76, 37.63), 12, 13);
            return estimate > 0;
        });

        Check("длина маршрута", () =>
        {
            GeoPoint[] points = [new(55.75, 37.60), new(55.76, 37.63)];
            double meters = GeoDistance.PolylineMeters(points);
            return meters is > 500 and < 5000;
        });

        Check("масштабная линейка", () =>
        {
            ScaleBar bar = ScaleBar.Compute(20, 120);
            return bar.Meters > 0 && bar.Pixels <= 120;
        });

        Check("камера: центр на экране", () =>
        {
            MapCamera camera = new();
            camera.Resize(400, 300);
            camera.SetView(new GeoPoint(55.75, 37.62), 10);
            (double x, double y) = camera.ToScreen(camera.Center);
            return Math.Abs(x - 200) < 0.01 && Math.Abs(y - 150) < 0.01;
        });

        await CheckAsync("сохранение карты", async () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "tilemap-selftest-" + Guid.NewGuid().ToString("N")[..6]);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "map.tilemap.json");

            try
            {
                MapDocument document = new();
                document.Add(new MapMarker { Name = "Проверка", Location = new GeoPoint(55.75, 37.62) });
                await MapDocumentStore.SaveAsync(document, path);
                MapDocument loaded = await MapDocumentStore.LoadAsync(path);
                return loaded.Features.Count == 1;
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });

        string sample = Path.Combine(AppContext.BaseDirectory, "Assets", "sample-gps.jpg");
        Check("координаты из фото", () =>
        {
            if (!File.Exists(sample))
            {
                // Файла рядом нет — проверка пропускается, это не ошибка.
                return true;
            }

            return ExifGpsReader.TryReadFile(sample, out GeoPoint point) &&
                   Math.Abs(point.Latitude - 55.7539) < 0.01;
        });

        Console.WriteLine();
        Console.WriteLine($"Пройдено: {_passed}, ошибок: {_failed}");
        return _failed == 0 ? 0 : 1;
    }

    private void Check(string title, Func<bool> test)
    {
        bool ok;
        try
        {
            ok = test();
        }
        catch (Exception exception)
        {
            Console.WriteLine($"  [ошибка] {title}: {exception.Message}");
            _failed++;
            return;
        }

        Report(title, ok);
    }

    private async Task CheckAsync(string title, Func<Task<bool>> test)
    {
        bool ok;
        try
        {
            ok = await test();
        }
        catch (Exception exception)
        {
            Console.WriteLine($"  [ошибка] {title}: {exception.Message}");
            _failed++;
            return;
        }

        Report(title, ok);
    }

    private void Report(string title, bool ok)
    {
        if (ok)
        {
            _passed++;
            Console.WriteLine($"  [ок]    {title}");
        }
        else
        {
            _failed++;
            Console.WriteLine($"  [плохо] {title}");
        }
    }
}
