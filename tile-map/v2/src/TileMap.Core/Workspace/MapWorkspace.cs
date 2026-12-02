using TileMap.Core.Geo;
using TileMap.Core.Maps;
using TileMap.Core.Rendering;
using TileMap.Core.Settings;
using TileMap.Core.Storage;
using TileMap.Core.Tiles;

namespace TileMap.Core.Workspace;

/// <summary>
/// Рабочее состояние приложения: настройки, камера, документ карты и хранилище тайлов.
/// И окно, и консоль работают с этим классом, поэтому логика не дублируется.
/// </summary>
public sealed class MapWorkspace : IDisposable
{
    private bool _disposed;

    /// <summary>Готовит рабочие данные из путей и настроек.</summary>
    public MapWorkspace(AppPaths paths, AppSettings settings)
    {
        Paths = paths;
        Settings = settings;
        Document = new MapDocument();
        Camera = new MapCamera();
        Paths.EnsureFolders();

        TileSource active = settings.GetActiveSource();
        Store = CreateStore(active);
        OverlayStore = CreateOverlayStore(active);
    }

    /// <summary>Пути к папкам приложения.</summary>
    public AppPaths Paths { get; }

    /// <summary>Настройки пользователя.</summary>
    public AppSettings Settings { get; }

    /// <summary>Объекты на карте.</summary>
    public MapDocument Document { get; }

    /// <summary>Камера.</summary>
    public MapCamera Camera { get; }

    /// <summary>Хранилище тайлов текущей карты.</summary>
    public TileStore Store { get; private set; }

    /// <summary>Второй слой (подписи гибрида); <c>null</c>, если его нет.</summary>
    public TileStore? OverlayStore { get; private set; }

    /// <summary>Файл, из которого загружена карта (или в который сохранена).</summary>
    public string? CurrentMapFile { get; set; }

    /// <summary>Активная карта.</summary>
    public TileSource Source => Store.Source;

    /// <summary>Подложка сменилась: интерфейс должен перерисовать карту.</summary>
    public event EventHandler? SourceChanged;

    /// <summary>Переключает карту. Кеш старой карты остаётся на диске.</summary>
    /// <exception cref="InvalidOperationException">Такая карта не настроена (нет ключа).</exception>
    public void UseSource(string sourceId)
    {
        TileSource? source = Settings.FindSource(sourceId);
        if (source is null)
        {
            throw new InvalidOperationException($"Карта «{sourceId}» не найдена в настройках.");
        }

        if (!source.IsConfigured)
        {
            throw new InvalidOperationException($"Для карты «{source.Name}» нужно указать ключ API.");
        }

        Settings.SourceId = source.Id;
        Store.Dispose();
        Store = CreateStore(source);
        OverlayStore?.Dispose();
        OverlayStore = CreateOverlayStore(source);
        Camera.MaxZoom = source.MaxZoom;
        SourceChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Применяет изменившиеся настройки кеша к хранилищу.</summary>
    public void ApplyCacheSettings()
    {
        Store.Dispose();
        Store = CreateStore(Source);
        OverlayStore?.Dispose();
        OverlayStore = CreateOverlayStore(Source);
        SourceChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Загружает карту из файла и ставит камеру на сохранённое место.</summary>
    public async Task LoadMapAsync(string path, CancellationToken cancellationToken = default)
    {
        MapDocument loaded = await MapDocumentStore.LoadAsync(path, cancellationToken);

        Document.SourceId = loaded.SourceId;
        Document.Center = loaded.Center;
        Document.Zoom = loaded.Zoom;
        Document.Features = loaded.Features;

        if (Settings.FindSource(loaded.SourceId) is { IsConfigured: true } source)
        {
            UseSource(source.Id);
        }

        Camera.MaxZoom = Source.MaxZoom;
        Camera.SetView(loaded.Center, loaded.Zoom);
        CurrentMapFile = path;
        Document.RaiseChanged();
    }

    /// <summary>Сохраняет карту в файл вместе с положением камеры и подложкой.</summary>
    public async Task SaveMapAsync(string path, CancellationToken cancellationToken = default)
    {
        Document.SourceId = Source.Id;
        Document.Center = Camera.Center;
        Document.Zoom = Camera.Zoom;
        await MapDocumentStore.SaveAsync(Document, path, cancellationToken);
        CurrentMapFile = path;
    }

    /// <summary>Подводит камеру к точке с заданным уровнем.</summary>
    public void Focus(GeoPoint point, double zoom) =>
        Camera.SetView(point, Math.Clamp(zoom, MapCamera.MinZoom, Source.MaxZoom));

    /// <summary>Открывает хранилище тайлов выбранной карты.</summary>
    private TileStore CreateStore(TileSource source) =>
        new(source, Settings.ToCacheOptions(Paths.CacheFolder));

    /// <summary>Открывает хранилище второго слоя, если у карты он есть.</summary>
    private TileStore? CreateOverlayStore(TileSource source) =>
        source.HasOverlay
            ? new TileStore(source, Settings.ToCacheOptions(Paths.CacheFolder), overlay: true)
            : null;

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Store.Dispose();
        OverlayStore?.Dispose();
    }
}
