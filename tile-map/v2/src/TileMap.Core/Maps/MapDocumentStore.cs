using System.Text.Json;
using System.Text.Json.Serialization;
using TileMap.Core.Geo;

namespace TileMap.Core.Maps;

/// <summary>
/// Сохранение и загрузка карты в JSON-файл.
/// Формат текстовый: файл можно открыть в блокноте и увидеть все объекты.
/// </summary>
public static class MapDocumentStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Записывает документ в файл.</summary>
    /// <exception cref="InvalidDataException">В документе есть недопустимые значения.</exception>
    public static async Task SaveAsync(MapDocument document, string path, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        Validate(document);
        document.Version = MapDocument.CurrentVersion;

        string? folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        await using FileStream stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, document, JsonOptions, cancellationToken);
    }

    /// <summary>Читает документ из файла.</summary>
    /// <exception cref="InvalidDataException">Файл повреждён или содержит недопустимые значения.</exception>
    public static async Task<MapDocument> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        await using FileStream stream = File.OpenRead(path);
        MapDocument? document;
        try
        {
            document = await JsonSerializer.DeserializeAsync<MapDocument>(stream, JsonOptions, cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Файл карты повреждён: {path}", exception);
        }

        if (document is null)
        {
            throw new InvalidDataException($"Файл карты пуст: {path}");
        }

        document.Features ??= [];
        Validate(document);
        return document;
    }

    /// <summary>Проверяет центр, уровень и все объекты перед записью и после чтения.</summary>
    /// <exception cref="InvalidDataException">Значение выходит за допустимые пределы.</exception>
    public static void Validate(MapDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (document.Zoom is < 0 or > TileMath.MaxZoom)
        {
            throw new InvalidDataException($"Недопустимый уровень карты: {document.Zoom}.");
        }

        if (!document.Center.IsValid)
        {
            throw new InvalidDataException($"Недопустимый центр карты: {document.Center}.");
        }

        if (string.IsNullOrWhiteSpace(document.SourceId))
        {
            throw new InvalidDataException("В документе не указана карта.");
        }

        foreach (MapFeature feature in document.Features)
        {
            if (feature is null || string.IsNullOrWhiteSpace(feature.Name))
            {
                throw new InvalidDataException("У объекта карты нет названия.");
            }

            switch (feature)
            {
                case MapMarker marker when !marker.Location.IsValid:
                    throw new InvalidDataException($"Метка «{marker.Name}» содержит недопустимые координаты.");
                case MapPolyline line when line.Points is null || line.Points.Count < 2:
                    throw new InvalidDataException($"Линия «{line.Name}» должна содержать хотя бы две точки.");
                case MapPolyline line when line.Points.Any(point => !point.IsValid):
                    throw new InvalidDataException($"Линия «{line.Name}» содержит недопустимые координаты.");
                case MapPhoto photo when !photo.Location.IsValid:
                    throw new InvalidDataException($"Фотография «{photo.Name}» содержит недопустимые координаты.");
                case MapPhoto photo when string.IsNullOrWhiteSpace(photo.ImagePath):
                    throw new InvalidDataException($"У фотографии «{photo.Name}» не указан файл.");
            }
        }
    }
}
