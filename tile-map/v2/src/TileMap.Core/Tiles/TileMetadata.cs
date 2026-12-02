using System.Globalization;

namespace TileMap.Core.Tiles;

/// <summary>
/// Служебные сведения о скачанном тайле. Лежат в маленьком текстовом файле
/// рядом с картинкой и нужны только для одного: спросить сервер
/// «изменилось ли?» — и не качать картинку повторно, если нет.
/// </summary>
public sealed record TileMetadata
{
    /// <summary>Версия файла от сервера (заголовок ETag).</summary>
    public string? ETag { get; init; }

    /// <summary>Дата изменения файла на сервере (заголовок Last-Modified).</summary>
    public DateTimeOffset? LastModified { get; init; }

    /// <summary>Читает служебный файл. Если его нет или он испорчен — возвращает пустую запись.</summary>
    public static TileMetadata Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new TileMetadata();
            }

            string[] lines = File.ReadAllLines(path);
            string? etag = lines.Length > 0 && lines[0].Length > 0 ? lines[0] : null;
            DateTimeOffset? lastModified = lines.Length > 1 &&
                DateTimeOffset.TryParse(lines[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset parsed)
                    ? parsed
                    : null;

            return new TileMetadata { ETag = etag, LastModified = lastModified };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Испорченный служебный файл не мешает показать картинку из кеша.
            return new TileMetadata();
        }
    }

    /// <summary>Записывает служебный файл.</summary>
    public void Save(string path)
    {
        try
        {
            string text = (ETag ?? string.Empty) + Environment.NewLine +
                          (LastModified?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty) +
                          Environment.NewLine;
            File.WriteAllText(path, text);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Без служебного файла тайл всё равно работает, просто проверка будет полной.
        }
    }
}
