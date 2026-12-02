using TileMap.Core.Geo;
using TileMap.Core.Maps;
using TileMap.Core.Rendering;
using TileMap.Core.Tiles;
using TileMap.Core.Workspace;
using TileMap.Desktop.Localization;
using TileMap.Desktop.Theme;

namespace TileMap.Desktop.Services;

/// <summary>
/// Состояние работы с картой: выбранный инструмент, нарисованная, но ещё
/// не сохранённая линия, выделенный объект. Окно только показывает это
/// и передаёт сюда действия пользователя.
/// </summary>
public sealed class MapSession : IDisposable
{
    private readonly TileDetailTracker _details = new();
    private int _markerCounter;
    private int _routeCounter;
    private int _zoomLimit;
    private bool _applyingLimit;

    /// <summary>Готовит сессию поверх рабочего состояния.</summary>
    public MapSession(MapWorkspace workspace)
    {
        Workspace = workspace;
        Workspace.Document.Changed += OnDocumentChanged;
        Workspace.Camera.Changed += OnVisualChanged;
        Tiles.DetailMeasured += OnDetailMeasured;
        _zoomLimit = Workspace.Source.MaxZoom;
    }

    /// <summary>Рабочее состояние: настройки, документ, камера, кеш.</summary>
    public MapWorkspace Workspace { get; }

    /// <summary>Камера карты.</summary>
    public MapCamera Camera => Workspace.Camera;

    /// <summary>Объекты на карте.</summary>
    public MapDocument Document => Workspace.Document;

    /// <summary>Картинки тайлов в памяти.</summary>
    public TileImageCache Tiles { get; } = new();

    /// <summary>Картинки второго слоя (подписи гибрида) в памяти.</summary>
    public TileImageCache OverlayTiles { get; } = new();

    /// <summary>Текущий инструмент.</summary>
    public EditMode Mode { get; private set; }

    /// <summary>Точки строящейся линии.</summary>
    public List<GeoPoint> Draft { get; } = [];

    /// <summary>Идентификатор выделенного объекта.</summary>
    public string? SelectedId { get; private set; }

    /// <summary>Показывать ли метки и линии.</summary>
    public bool ShowFeatures { get; set; } = true;

    /// <summary>Длину строящейся линии удобно показывать прямо на карте.</summary>
    public double DraftLength => GeoDistance.PolylineMeters(Draft);

    /// <summary>Карту пора перерисовать.</summary>
    public event EventHandler? VisualChanged;

    /// <summary>Изменилось состояние: надо обновить подписи в интерфейсе.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Предел приближения изменился: здесь у карты только обзор.</summary>
    public event EventHandler? ZoomLimitChanged;

    /// <summary>Замеры подробности тайлов: по ним считается предел зума.</summary>
    public TileDetailTracker Details => _details;

    /// <summary>Самый подробный уровень, который отдаёт карта.</summary>
    public int ProviderMaxZoom => Workspace.Source.MaxZoom;

    /// <summary>До какого уровня сейчас разрешено приближаться.</summary>
    public int ZoomLimit => _zoomLimit <= 0 ? ProviderMaxZoom : _zoomLimit;

    /// <summary>Предел урезан: в этом месте подробной карты нет.</summary>
    public bool IsZoomLimited => ZoomLimit < ProviderMaxZoom;

    /// <summary>Приближение уже упёрлось в предел.</summary>
    public bool IsZoomLocked => IsZoomLimited && Camera.Zoom >= ZoomLimit - 0.001;

    /// <summary>Включает инструмент.</summary>
    public void SetMode(EditMode mode)
    {
        Mode = mode;
        if (mode != EditMode.Measure)
        {
            Draft.Clear();
        }

        SelectedId = null;
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ставит метку в точку и выключает инструмент.</summary>
    public MapMarker PlaceMarker(GeoPoint point)
    {
        MapMarker marker = new()
        {
            Name = $"{Loc.T("feature.marker")} {++_markerCounter}",
            Location = point,
        };

        Document.Add(marker);
        Mode = EditMode.Browse;
        SelectedId = marker.Id;
        StateChanged?.Invoke(this, EventArgs.Empty);
        return marker;
    }

    /// <summary>
    /// Ставит метку «Вы здесь» в найденную точку. Если такая метка уже есть,
    /// она переезжает — на карте не появляется десяток одинаковых булавок.
    /// </summary>
    public MapMarker PlaceHere(GeoPoint point)
    {
        string name = Loc.T("status.here");

        MapMarker? existing = Document.Features
            .OfType<MapMarker>()
            .FirstOrDefault(marker => marker.Name == name);

        MapMarker here = new() { Name = name, Location = point };

        if (existing is null)
        {
            Document.Add(here);
        }
        else
        {
            Document.Replace(here with { Id = existing.Id });
        }

        // Карточку не открываем: важнее видеть саму точку на карте.
        Mode = EditMode.Browse;
        SelectedId = null;
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
        return here;
    }

    /// <summary>Добавляет точку к строящейся линии.</summary>
    public void AddDraftPoint(GeoPoint point)
    {
        Draft.Add(point);
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Убирает последнюю точку линии.</summary>
    public void RemoveLastDraftPoint()
    {
        if (Draft.Count == 0)
        {
            return;
        }

        Draft.RemoveAt(Draft.Count - 1);
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Завершает линию. Возвращает созданный объект или <c>null</c>,
    /// если точек меньше двух — тогда линия просто отменяется.
    /// </summary>
    public MapPolyline? FinishRoute()
    {
        if (Draft.Count < 2)
        {
            Draft.Clear();
            Mode = EditMode.Browse;
            StateChanged?.Invoke(this, EventArgs.Empty);
            VisualChanged?.Invoke(this, EventArgs.Empty);
            return null;
        }

        MapPolyline route = new()
        {
            Name = $"{Loc.T("feature.route")} {++_routeCounter}",
            Points = [.. Draft],
            Stroke = ToHex(Palette.Current.Route),
        };

        Document.Add(route);
        Draft.Clear();
        Mode = EditMode.Browse;
        SelectedId = route.Id;
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
        return route;
    }

    /// <summary>Отменяет текущий инструмент.</summary>
    public void Cancel()
    {
        Draft.Clear();
        Mode = EditMode.Browse;
        SelectedId = null;
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Выделяет объект по идентификатору.</summary>
    public void Select(string? id)
    {
        SelectedId = id;
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Меняет видимость объектов.</summary>
    public void ToggleFeatures()
    {
        ShowFeatures = !ShowFeatures;
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Меняет карту и сбрасывает картинки тайлов.</summary>
    public void UseSource(string sourceId)
    {
        Workspace.UseSource(sourceId);
        Tiles.Clear();
        OverlayTiles.Clear();

        // Новая карта — новые замеры: прежние пределы к ней не относятся.
        _details.Reset();
        _zoomLimit = Workspace.Source.MaxZoom;
        Camera.MaxZoom = _zoomLimit;
        Camera.Resize(Camera.Width, Camera.Height);
        ZoomLimitChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Применяет настройки кеша к хранилищу.</summary>
    public void ApplyCacheSettings()
    {
        Workspace.ApplyCacheSettings();
        Tiles.Clear();
        OverlayTiles.Clear();
    }

    /// <summary>Сообщает интерфейсу, что вид карты изменился.</summary>
    public void NotifyViewChanged() => VisualChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Сообщает интерфейсу, что состояние изменилось.</summary>
    public void NotifyStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc />
    public void Dispose()
    {
        Workspace.Document.Changed -= OnDocumentChanged;
        Workspace.Camera.Changed -= OnVisualChanged;
        Tiles.DetailMeasured -= OnDetailMeasured;
    }

    private static string ToHex(System.Windows.Media.Color color) =>
        $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private void OnDocumentChanged(object? sender, EventArgs e)
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnVisualChanged(object? sender, EventArgs e)
    {
        if (!_applyingLimit)
        {
            // Карта сдвинулась: в новом месте предел может быть другим.
            ApplyZoomLimit();
        }

        VisualChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Пришёл замер тайла: обновляем предел приближения.</summary>
    private void OnDetailMeasured(object? sender, TileDetailEventArgs e)
    {
        if (!CoverageArea.HasZones(Workspace.Source.FamilyId))
        {
            // У карты мировое покрытие: ограничивать нечего.
            return;
        }

        _details.Observe(e.Tile, e.Detail);
        ApplyZoomLimit();
    }

    /// <summary>
    /// Опускает предел приближения, если в текущем месте подробной карты нет.
    /// Вместо пустых квадратов карта остаётся на последнем живом уровне.
    /// </summary>
    private void ApplyZoomLimit()
    {
        if (_applyingLimit)
        {
            return;
        }

        int provider = ProviderMaxZoom;
        int limit = Math.Min(provider, _details.MaxZoomFor(Camera.Center) ?? provider);
        if (limit == _zoomLimit && Camera.Zoom <= limit)
        {
            return;
        }

        _applyingLimit = true;
        try
        {
            _zoomLimit = limit;
            Camera.MaxZoom = limit;
            if (Camera.Zoom > limit)
            {
                Camera.SetView(Camera.Center, limit);
            }
        }
        finally
        {
            _applyingLimit = false;
        }

        ZoomLimitChanged?.Invoke(this, EventArgs.Empty);
    }
}
