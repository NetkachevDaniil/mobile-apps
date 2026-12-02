using TileMap.Core.Geo;

namespace TileMap.Core.Rendering;

/// <summary>
/// Камера карты: где стоит центр, какой сейчас уровень и какого размера окно.
/// Вся навигация (перетаскивание, зум вокруг курсора, перевод координат)
/// собрана здесь, поэтому её можно проверить тестами без рисования.
/// </summary>
public sealed class MapCamera
{
    /// <summary>Абсолютный предел отдаления: меньше уже не бывает.</summary>
    public const double MinZoom = 2;

    /// <summary>
    /// Сколько метров помещается в ширину экрана на самом дальнем отдалении.
    /// Дальше 1000 км карту не отдалить — иначе она превращается в мелкую точку.
    /// </summary>
    public const double MaxVisibleWidthMeters = 1_000_000;

    private double _zoom = 4;

    /// <summary>Вид карты изменился: надо перерисовать.</summary>
    public event EventHandler? Changed;

    /// <summary>Географический центр экрана.</summary>
    public GeoPoint Center { get; set; } = new(55.7539, 37.6208);

    /// <summary>
    /// Ниже этого уровня карта стала бы меньше окна: вокруг неё появились бы
    /// пустые поля. Зависит от размера окна, поэтому считается на месте.
    /// </summary>
    public double MinZoomToFill
    {
        get
        {
            double needed = Math.Max(Width, Height);
            double zoom = Math.Log2(needed / TileMath.TileSize);
            return Math.Clamp(zoom, MinZoom, MaxZoom);
        }
    }

    /// <summary>
    /// Самое дальнее отдаление по ширине экрана: на нём в окно помещается
    /// ровно <see cref="MaxVisibleWidthMeters"/> метров.
    /// </summary>
    public double MinZoomForWidth
    {
        get
        {
            double latitude = Math.Clamp(Center.Latitude, -TileMath.MaxLatitude, TileMath.MaxLatitude);
            double metersPerPixel = MaxVisibleWidthMeters / Math.Max(1, Width);
            double zoom = Math.Log2(TileMath.MetersPerPixel(latitude, 0) / metersPerPixel);
            return Math.Clamp(zoom, MinZoom, MaxZoom);
        }
    }

    /// <summary>Самое дальнее отдаление: и окно закрыто, и в него влезает не больше 1000 км.</summary>
    public double MinZoomLimit => Math.Max(MinZoomToFill, MinZoomForWidth);

    /// <summary>Уровень с дробной частью — отсюда плавный зум.</summary>
    public double Zoom
    {
        get => _zoom;
        set
        {
            double clamped = Math.Clamp(value, MinZoomLimit, MaxZoom);
            if (Math.Abs(clamped - _zoom) < 0.0001)
            {
                return;
            }

            _zoom = clamped;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Предел увеличения задаёт активная карта.</summary>
    public double MaxZoom { get; set; } = 19;

    /// <summary>Ширина области карты в пикселях.</summary>
    public double Width { get; private set; } = 800;

    /// <summary>Высота области карты в пикселях.</summary>
    public double Height { get; private set; } = 600;

    /// <summary>Целый уровень, тайлы которого рисуются.</summary>
    public int RenderZoom => Math.Clamp((int)Math.Floor(_zoom), 0, TileMath.MaxZoom);

    /// <summary>Во сколько раз тайл растянут из-за дробного уровня.</summary>
    public double Scale => Math.Pow(2, _zoom - RenderZoom);

    /// <summary>Размер тайла на экране.</summary>
    public double TileDisplaySize => TileMath.TileSize * Scale;

    /// <summary>Сколько метров в одном пикселе на широте центра.</summary>
    public double MetersPerPixel => TileMath.MetersPerPixel(Center.Latitude, _zoom);

    /// <summary>Обновляет размер области при изменении окна.</summary>
    public void Resize(double width, double height)
    {
        double nextWidth = Math.Max(1, width);
        double nextHeight = Math.Max(1, height);

        if (Math.Abs(nextWidth - Width) < 0.5 && Math.Abs(nextHeight - Height) < 0.5)
        {
            return;
        }

        Width = nextWidth;
        Height = nextHeight;

        // Окно выросло — прежний уровень может уже не закрывать его целиком.
        _zoom = Math.Clamp(_zoom, MinZoomLimit, MaxZoom);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ставит центр и уровень сразу (загрузка карты, поиск объекта).</summary>
    public void SetView(GeoPoint center, double zoom)
    {
        Center = center;
        _zoom = Math.Clamp(zoom, MinZoomLimit, MaxZoom);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Сдвигает карту на число пикселей, как при перетаскивании мышью.</summary>
    public void PanBy(double deltaX, double deltaY)
    {
        if (deltaX == 0 && deltaY == 0)
        {
            return;
        }

        (double centerX, double centerY) = TileMath.GeoToPixel(Center, RenderZoom);
        double world = TileMath.WorldSize(RenderZoom);

        double x = centerX - (deltaX / Scale);
        double y = Math.Clamp(centerY - (deltaY / Scale), 0, world);
        Center = TileMath.PixelToGeo(x, y, RenderZoom);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Меняет уровень так, чтобы точка под курсором осталась на месте.</summary>
    public void ZoomAt(double screenX, double screenY, double deltaZoom)
    {
        double target = Math.Clamp(_zoom + deltaZoom, MinZoomLimit, MaxZoom);
        if (Math.Abs(target - _zoom) < 0.0001)
        {
            return;
        }

        GeoPoint anchor = ToGeo(screenX, screenY);
        _zoom = target;

        (double anchorX, double anchorY) = ToScreen(anchor);
        PanBy(screenX - anchorX, screenY - anchorY);
    }

    /// <summary>Меняет уровень вокруг центра экрана (кнопки «+» и «−»).</summary>
    public void ZoomBy(double deltaZoom) => ZoomAt(Width / 2, Height / 2, deltaZoom);

    /// <summary>Переводит координату в точку экрана.</summary>
    public (double X, double Y) ToScreen(GeoPoint point)
    {
        (double worldX, double worldY) = TileMath.GeoToPixel(point, RenderZoom);
        (double centerX, double centerY) = TileMath.GeoToPixel(Center, RenderZoom);
        double world = TileMath.WorldSize(RenderZoom);

        // Переход через 180-й меридиан: берём ту копию точки, что ближе к центру.
        double dx = worldX - centerX;
        if (dx > world / 2)
        {
            dx -= world;
        }
        else if (dx < -world / 2)
        {
            dx += world;
        }

        double dy = worldY - centerY;
        return ((dx * Scale) + (Width / 2), (dy * Scale) + (Height / 2));
    }

    /// <summary>Переводит точку экрана в координату.</summary>
    public GeoPoint ToGeo(double screenX, double screenY)
    {
        (double centerX, double centerY) = TileMath.GeoToPixel(Center, RenderZoom);
        double worldX = centerX + ((screenX - (Width / 2)) / Scale);
        double worldY = centerY + ((screenY - (Height / 2)) / Scale);
        return TileMath.PixelToGeo(worldX, worldY, RenderZoom);
    }

    /// <summary>Тайлы, которые нужно нарисовать, чтобы закрыть всё окно.</summary>
    public IReadOnlyList<TileIndex> VisibleTiles()
    {
        int zoom = RenderZoom;
        int perAxis = TileMath.TilesPerAxis(zoom);
        (double centerX, double centerY) = TileMath.GeoToPixel(Center, zoom);

        // Половина окна в пикселях мирового полотна: окно делится на текущий масштаб.
        double halfWidth = Width / 2 / Scale;
        double halfHeight = Height / 2 / Scale;

        int minX = (int)Math.Floor((centerX - halfWidth) / TileMath.TileSize);
        int maxX = (int)Math.Floor((centerX + halfWidth) / TileMath.TileSize);
        int minY = Math.Clamp((int)Math.Floor((centerY - halfHeight) / TileMath.TileSize), 0, perAxis - 1);
        int maxY = Math.Clamp((int)Math.Floor((centerY + halfHeight) / TileMath.TileSize), 0, perAxis - 1);

        List<TileIndex> tiles = [];
        for (int x = minX; x <= maxX; x++)
        {
            int wrapped = ((x % perAxis) + perAxis) % perAxis;
            for (int y = minY; y <= maxY; y++)
            {
                tiles.Add(new TileIndex(wrapped, y, zoom));
            }
        }

        return tiles;
    }

    /// <summary>Границы того, что сейчас видно на экране.</summary>
    public GeoBounds VisibleBounds()
    {
        GeoPoint northWest = ToGeo(0, 0);
        GeoPoint southEast = ToGeo(Width, Height);

        return new GeoBounds(
            South: Math.Min(northWest.Latitude, southEast.Latitude),
            West: northWest.Longitude,
            North: Math.Max(northWest.Latitude, southEast.Latitude),
            East: southEast.Longitude);
    }

    /// <summary>Подводит камеру к точке, не меняя уровень.</summary>
    public void CenterOn(GeoPoint point)
    {
        Center = point;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
