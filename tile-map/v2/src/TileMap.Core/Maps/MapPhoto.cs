using TileMap.Core.Geo;

namespace TileMap.Core.Maps;

/// <summary>
/// Фотография, у которой в файле записаны координаты съёмки (EXIF GPS).
/// Сам файл в документ не копируется — хранится только путь к нему.
/// </summary>
public sealed record MapPhoto : MapFeature
{
    /// <summary>Полный путь к файлу изображения.</summary>
    public required string ImagePath { get; init; }

    /// <summary>Координата, прочитанная из EXIF.</summary>
    public required GeoPoint Location { get; init; }

    /// <inheritdoc />
    public override GeoPoint Anchor => Location;

    /// <inheritdoc />
    public override string KindName => "photo";

    /// <summary>Имя файла без папки — для карточки объекта.</summary>
    public string FileName => Path.GetFileName(ImagePath);
}
