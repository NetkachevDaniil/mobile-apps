using TileMap.Cli.Infrastructure;
using TileMap.Core.Maps;

namespace TileMap.Cli.Commands;

/// <summary>Показывает содержимое сохранённой карты или кеша: что внутри файла.</summary>
public sealed class StateCommand : IConsoleCommand
{
    /// <inheritdoc />
    public string Name => "state";

    /// <inheritdoc />
    public string Description => "состав сохранённой карты (.tilemap.json)";

    /// <inheritdoc />
    public string Usage => "tilemap state C:\\maps\\map-1.tilemap.json";

    /// <inheritdoc />
    public async Task<int> RunAsync(Arguments arguments, CancellationToken cancellationToken)
    {
        arguments.Require(1, Usage);
        string path = arguments.Value(0);

        if (!File.Exists(path))
        {
            throw new CommandLineException($"Файл не найден: {path}");
        }

        MapDocument document = await MapDocumentStore.LoadAsync(path, cancellationToken);

        Console.WriteLine($"Файл:   {path}");
        Console.WriteLine($"Карта:  {document.SourceId}");
        Console.WriteLine($"Центр:  {document.Center.ToDisplayString()}");
        Console.WriteLine($"Уровень: {document.Zoom:F2}");
        Console.WriteLine($"Объектов: {document.Features.Count}");
        Console.WriteLine();

        foreach (MapFeature feature in document.Features)
        {
            string extra = feature switch
            {
                MapMarker marker => marker.Location.ToDisplayString(),
                MapPolyline line => $"{line.Points.Count} точек, {line.LengthMeters:F0} м",
                MapPhoto photo => $"{photo.FileName} — {photo.Location.ToDisplayString()}",
                _ => string.Empty,
            };

            Console.WriteLine($"  [{feature.KindName,-8}] {feature.Name,-24} {extra}");
        }

        return 0;
    }
}
