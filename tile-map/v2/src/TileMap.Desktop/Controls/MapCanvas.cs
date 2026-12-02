using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TileMap.Core.Geo;
using TileMap.Core.Tiles;
using TileMap.Desktop.Localization;
using TileMap.Desktop.Rendering;
using TileMap.Desktop.Services;
using TileMap.Desktop.Theme;

namespace TileMap.Desktop.Controls;

/// <summary>
/// Сама карта: рисует тайлы и объекты, перетаскивается мышью,
/// приближается колесом. Правая кнопка мыши ничего не делает намеренно.
/// </summary>
public sealed class MapCanvas : FrameworkElement
{
    private const double WheelStep = 0.45;

    private Point _dragStart;
    private Point _lastPosition;
    private bool _dragging;
    private bool _moved;
    private MapSession? _session;

    /// <summary>Сессия с камерой, документом и кешем тайлов.</summary>
    public MapSession? Session
    {
        get => _session;
        set
        {
            _session = value;
            SyncCameraSize();
        }
    }

    /// <summary>Точка под курсором — показывается в строке координат.</summary>
    public GeoPoint? CursorPoint { get; private set; }

    /// <summary>Щелчок по карте (без перетаскивания).</summary>
    public event EventHandler<MapClickEventArgs>? MapClick;

    /// <summary>Вид карты изменился.</summary>
    public event EventHandler? ViewChanged;

    /// <summary>Курсор сдвинулся: обновить координаты.</summary>
    public event EventHandler? CursorMoved;

    /// <summary>Перерисовать карту.</summary>
    public void Refresh() => InvalidateVisual();

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        if (Session is null)
        {
            return;
        }

        // Камера должна знать настоящий размер полотна до первого расчёта тайлов.
        SyncCameraSize();

        Palette palette = Palette.Current;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        TilePainter.Draw(
            drawingContext,
            Session.Camera,
            Session.Tiles,
            Session.Workspace.Store,
            Session.Workspace.Settings.Language,
            Session.Workspace.Settings.ShowTileGrid,
            palette.MapBackdrop,
            palette.MapVeil,
            Session.OverlayTiles,
            Session.Workspace.OverlayStore);

        DrawCoverage(drawingContext);

        FeaturePainter.Draw(
            drawingContext,
            Session.Camera,
            Session.Document.Features,
            Session.ShowFeatures,
            Session.SelectedId,
            Session.Draft,
            dpi);
    }

    /// <inheritdoc />
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);

        SyncCameraSize();
        InvalidateVisual();
    }

    /// <summary>Карта сохраняется как есть: сглаживаем растянутые тайлы.</summary>
    protected override void OnVisualParentChanged(DependencyObject oldParent)
    {
        base.OnVisualParentChanged(oldParent);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    /// <summary>
    /// Обводит зону, где карта реально есть. Для 2ГИС за границей России
    /// и СНГ тайлы пустые, и линия объясняет почему.
    /// </summary>
    private void DrawCoverage(DrawingContext drawingContext)
    {
        if (Session is null)
        {
            return;
        }

        TileSource source = Session.Workspace.Source;
        IReadOnlyList<CoverageZone> zones = CoverageArea.Zones(source.FamilyId);
        if (zones.Count == 0)
        {
            return;
        }

        // У 2ГИС участков несколько (материк и Калининград): подпись — только у главного.
        for (int index = 0; index < zones.Count; index++)
        {
            CoveragePainter.Draw(
                drawingContext,
                Session.Camera,
                zones[index].Outline,
                index == 0 ? Loc.T("coverage.boundary", source.Coverage) : string.Empty);
        }

        if (!CoverageArea.Contains(source.FamilyId, Session.Camera.Center))
        {
            // Здесь провайдер молчит: пустые квадраты нужно объяснить словами.
            CoveragePainter.DrawNotice(
                drawingContext,
                Session.Camera,
                Loc.T("coverage.outside", source.ProviderName));
            return;
        }

        if (Session.IsZoomLocked)
        {
            // Карта здесь есть, но только обзорная: приближение остановлено.
            CoveragePainter.DrawNotice(
                drawingContext,
                Session.Camera,
                Loc.T("coverage.overviewOnly", source.ProviderName, Session.ZoomLimit));
        }
    }

    /// <summary>Сообщает камере размер полотна. Повторный вызов ничего не меняет.</summary>
    private void SyncCameraSize()
    {
        _session?.Camera.Resize(ActualWidth, ActualHeight);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);

        _dragging = true;
        _moved = false;
        _dragStart = e.GetPosition(this);
        _lastPosition = _dragStart;
        CaptureMouse();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (Session is null)
        {
            return;
        }

        Point position = e.GetPosition(this);

        if (_dragging)
        {
            double dx = position.X - _lastPosition.X;
            double dy = position.Y - _lastPosition.Y;

            if (Math.Abs(position.X - _dragStart.X) > 3 || Math.Abs(position.Y - _dragStart.Y) > 3)
            {
                _moved = true;
            }

            if (dx != 0 || dy != 0)
            {
                Session.Camera.PanBy(dx, dy);
                _lastPosition = position;
                ViewChanged?.Invoke(this, EventArgs.Empty);
                InvalidateVisual();
            }

            return;
        }

        CursorPoint = Session.Camera.ToGeo(position.X, position.Y);
        CursorMoved?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);

        if (Session is null)
        {
            return;
        }

        ReleaseMouseCapture();
        _dragging = false;

        if (_moved)
        {
            return;
        }

        Point position = e.GetPosition(this);
        GeoPoint point = Session.Camera.ToGeo(position.X, position.Y);
        MapClick?.Invoke(this, new MapClickEventArgs(point, position));
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);

        if (Session is null)
        {
            return;
        }

        Point position = e.GetPosition(this);
        double delta = e.Delta > 0 ? WheelStep : -WheelStep;
        Session.Camera.ZoomAt(position.X, position.Y, delta);

        ViewChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);

        CursorPoint = null;
        CursorMoved?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Щелчок по карте: координата и точка экрана.</summary>
public sealed class MapClickEventArgs : EventArgs
{
    /// <summary>Готовит данные щелчка.</summary>
    public MapClickEventArgs(GeoPoint point, Point screen)
    {
        Point = point;
        Screen = screen;
    }

    /// <summary>Координата под курсором.</summary>
    public GeoPoint Point { get; }

    /// <summary>Точка в пикселях окна — нужна для поиска объекта под курсором.</summary>
    public Point Screen { get; }
}
