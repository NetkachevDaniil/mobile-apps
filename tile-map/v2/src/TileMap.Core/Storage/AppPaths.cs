namespace TileMap.Core.Storage;

/// <summary>
/// Где приложение хранит свои файлы: настройки, кеш тайлов, сохранённые карты.
/// Один класс на всё приложение, чтобы консоль и окно работали с одними данными.
/// </summary>
public sealed class AppPaths
{
    /// <summary>Имя папки в профиле пользователя.</summary>
    public const string FolderName = "TileMapLite";

    /// <summary>Все пути вычисляются от одной корневой папки.</summary>
    public AppPaths(string rootFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootFolder);
        RootFolder = rootFolder;
        CacheFolder = Path.Combine(rootFolder, "cache");
        MapsFolder = Path.Combine(rootFolder, "maps");
        SettingsFile = Path.Combine(rootFolder, "settings.json");
    }

    /// <summary>Корень данных приложения.</summary>
    public string RootFolder { get; }

    /// <summary>Папка кеша тайлов.</summary>
    public string CacheFolder { get; }

    /// <summary>Папка сохранённых карт.</summary>
    public string MapsFolder { get; }

    /// <summary>Файл настроек.</summary>
    public string SettingsFile { get; }

    /// <summary>Стандартное расположение: %LOCALAPPDATA%\TileMapLite.</summary>
    public static AppPaths Default()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new AppPaths(Path.Combine(local, FolderName));
    }

    /// <summary>Создаёт папки, если их ещё нет.</summary>
    public void EnsureFolders()
    {
        Directory.CreateDirectory(RootFolder);
        Directory.CreateDirectory(CacheFolder);
        Directory.CreateDirectory(MapsFolder);
    }

    /// <summary>Путь для новой сохранённой карты.</summary>
    public string NewMapFile() =>
        Path.Combine(MapsFolder, $"map-{DateTime.Now:yyyyMMdd-HHmmss}.tilemap.json");
}
