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
    /// <summary>Идентификатор метки «Вы здесь»: такая метка одна на карту.</summary>
    public const string UserLocationId = "user-location";

    private int _markerCounter;
    private int _routeCounter;

    /// <summary>Готовит сессию поверх рабочего состояния.</summary>
    public MapSession(MapWorkspace workspace)
    {
        Workspace = workspace;
        Workspace.Document.Changed += OnDocumentChanged;
        Workspace.Camera.Changed += OnVisualChanged;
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

    /// <summary>Найденная координата пользователя; <c>null</c> — ещё не искали.</summary>
    public GeoPoint? UserLocation { get; private set; }

    /// <summary>Карта удерживает точку «Вы здесь» на месте при приближении.</summary>
    public bool IsFollowingLocation { get; private set; }

    /// <summary>Карту пора перерисовать.</summary>
    public event EventHandler? VisualChanged;

    /// <summary>Изменилось состояние: надо обновить подписи в интерфейсе.</summary>
    public event EventHandler? StateChanged;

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
    /// Ставит точку «Вы здесь» точно в найденную координату. Метка одна:
    /// повторный поиск передвигает её, а не добавляет новую булавку.
    /// </summary>
    /// <param name="point">Координата, которую вернула служба геолокации.</param>
    /// <param name="isExact">Координата точная; иначе она известна только по IP.</param>
    public MapMarker SetUserLocation(GeoPoint point, bool isExact)
    {
        UserLocation = point;
        IsFollowingLocation = true;

        MapMarker here = new()
        {
            Id = UserLocationId,
            Name = Loc.T(isExact ? "status.here" : "status.hereApprox"),
            Location = point,
            IsUserLocation = true,
        };

        if (!Document.Replace(here))
        {
            Document.Add(here);
        }

        // Карточку не открываем: важнее видеть саму точку на карте.
        Mode = EditMode.Browse;
        SelectedId = null;
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
        return here;
    }

    /// <summary>
    /// Приближение колесом. Пока карта следит за точкой «Вы здесь», уровень
    /// меняется вокруг неё, поэтому точка стоит на своей координате, а не уезжает.
    /// </summary>
    /// <param name="screenX">Курсор по горизонтали.</param>
    /// <param name="screenY">Курсор по вертикали.</param>
    /// <param name="deltaZoom">На сколько уровней приблизить.</param>
    public void ZoomKeepingPlace(double screenX, double screenY, double deltaZoom)
    {
        if (IsFollowingLocation && UserLocation is { } here)
        {
            (double x, double y) = Camera.ToScreen(here);
            Camera.ZoomAt(x, y, deltaZoom);
            return;
        }

        Camera.ZoomAt(screenX, screenY, deltaZoom);
    }

    /// <summary>Карту сдвинули вручную: удерживать точку «Вы здесь» больше не нужно.</summary>
    public void StopFollowingLocation() => IsFollowingLocation = false;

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
        Camera.MaxZoom = Workspace.Source.MaxZoom;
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
    }

    private static string ToHex(System.Windows.Media.Color color) =>
        $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private void OnDocumentChanged(object? sender, EventArgs e)
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
        VisualChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnVisualChanged(object? sender, EventArgs e) =>
        VisualChanged?.Invoke(this, EventArgs.Empty);
}
