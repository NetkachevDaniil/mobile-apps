namespace TileMap.Core.Geo;

/// <summary>
/// Проекция Web Mercator и перевод координат между градусами, тайлами и пикселями.
/// Здесь нет ни сети, ни интерфейса — только математика, поэтому всё легко проверяется тестами.
/// </summary>
public static class TileMath
{
    /// <summary>Сторона тайла в пикселях: так устроены все поставщики XYZ.</summary>
    public const int TileSize = 256;

    /// <summary>Предельный уровень сетки.</summary>
    public const int MaxZoom = 22;

    /// <summary>Широта, дальше которой Меркатор вытягивается в бесконечность.</summary>
    public const double MaxLatitude = 85.05112878;

    /// <summary>Радиус Земли в метрах — нужен для расчёта длины линий.</summary>
    public const double EarthRadiusMeters = 6371008.8;

    /// <summary>
    /// Сжатие эллипсоида WGS-84: без него не построить эллипсоидальный Меркатор
    /// (EPSG:3395), в котором нарезает тайлы Яндекс.
    /// </summary>
    public const double Eccentricity = 0.0818191908426215;

    /// <summary>Сколько тайлов по каждой оси на заданном уровне.</summary>
    public static int TilesPerAxis(int zoom)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(zoom);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(zoom, MaxZoom);
        return 1 << zoom;
    }

    /// <summary>Размер всего мира на уровне в пикселях.</summary>
    public static double WorldSize(int zoom) => TilesPerAxis(zoom) * (double)TileSize;

    /// <summary>Тайл, в который попадает точка.</summary>
    public static TileIndex GeoToTile(GeoPoint point, int zoom)
    {
        if (!point.IsValid)
        {
            throw new ArgumentOutOfRangeException(nameof(point), "Координата вне допустимых пределов.");
        }

        int perAxis = TilesPerAxis(zoom);
        double latitude = Math.Clamp(point.Latitude, -MaxLatitude, MaxLatitude);

        double x = (point.Longitude + 180.0) / 360.0 * perAxis;
        double latitudeRadians = latitude * Math.PI / 180.0;
        double y = (1.0 - (Math.Log(Math.Tan(latitudeRadians) + 1.0 / Math.Cos(latitudeRadians)) / Math.PI)) / 2.0 * perAxis;

        return new TileIndex(
            Math.Clamp((int)Math.Floor(x), 0, perAxis - 1),
            Math.Clamp((int)Math.Floor(y), 0, perAxis - 1),
            zoom);
    }

    /// <summary>Пиксель на мировом полотне уровня: по нему считается сдвиг камеры.</summary>
    public static (double X, double Y) GeoToPixel(GeoPoint point, int zoom)
    {
        double size = WorldSize(zoom);
        double latitude = Math.Clamp(point.Latitude, -MaxLatitude, MaxLatitude);
        double sin = Math.Sin(latitude * Math.PI / 180.0);

        double x = (point.Longitude + 180.0) / 360.0 * size;
        double y = (0.5 - (Math.Log((1 + sin) / (1 - sin)) / (4 * Math.PI))) * size;
        return (x, y);
    }

    /// <summary>Обратный перевод: пиксель мирового полотна в координату.</summary>
    public static GeoPoint PixelToGeo(double x, double y, int zoom)
    {
        double size = WorldSize(zoom);
        y = Math.Clamp(y, 0, size);
        double longitude = NormalizeLongitude((x / size * 360.0) - 180.0);
        double latitude = Math.Atan(Math.Sinh(Math.PI * (1 - (2 * y / size)))) * 180.0 / Math.PI;
        return new GeoPoint(latitude, longitude);
    }

    /// <summary>Северо-западный угол тайла.</summary>
    public static GeoPoint TileToGeo(TileIndex tile)
    {
        int perAxis = TilesPerAxis(tile.Zoom);
        double longitude = ((double)tile.X / perAxis * 360.0) - 180.0;
        double latitudeRadians = Math.Atan(Math.Sinh(Math.PI * (1.0 - (2.0 * tile.Y / perAxis))));
        return new GeoPoint(latitudeRadians * 180.0 / Math.PI, longitude);
    }

    /// <summary>
    /// Тот же тайл в эллипсоидальном Меркаторе (EPSG:3395), в котором нарезает
    /// тайлы Яндекс. Столбец не меняется — долгота в обеих проекциях одна и та же,
    /// а строка пересчитывается по северной широте тайла: для Москвы на z16 это
    /// 20488 → 20545, то есть без поправки карта уезжает на 57 тайлов.
    /// </summary>
    /// <param name="tile">Тайл в сферической сетке.</param>
    public static TileIndex ToEllipsoidalTile(TileIndex tile)
    {
        int perAxis = TilesPerAxis(tile.Zoom);
        int row = EllipsoidalRow(TileToGeo(tile).Latitude, tile.Zoom);
        return new TileIndex(tile.X, Math.Clamp(row, 0, perAxis - 1), tile.Zoom);
    }

    /// <summary>
    /// Номер строки мировой сетки для широты в эллипсоидальном Меркаторе:
    /// сферическая формула плюс поправка на сжатие эллипсоида WGS-84.
    /// </summary>
    /// <param name="latitude">Широта в градусах.</param>
    /// <param name="zoom">Уровень сетки.</param>
    public static int EllipsoidalRow(double latitude, int zoom) =>
        (int)Math.Floor(EllipsoidalRowFraction(latitude, zoom));

    /// <summary>
    /// То же, но без округления: целая часть — номер строки, дробная — насколько
    /// широта смещена внутри строки. Целая часть даёт адрес тайла у Яндекса,
    /// а <see cref="EllipsoidalRowLatitude"/> — место этой строки на экране.
    /// </summary>
    /// <param name="latitude">Широта в градусах.</param>
    /// <param name="zoom">Уровень сетки.</param>
    public static double EllipsoidalRowFraction(double latitude, int zoom)
    {
        int perAxis = TilesPerAxis(zoom);
        double phi = Math.Clamp(latitude, -MaxLatitude, MaxLatitude) * Math.PI / 180.0;
        double sin = Math.Sin(phi);
        double ratio = (1.0 - (Eccentricity * sin)) / (1.0 + (Eccentricity * sin));
        double mercator = Math.Log(
            Math.Tan((Math.PI / 4.0) + (phi / 2.0)) * Math.Pow(ratio, Eccentricity / 2.0));

        return (1.0 - (mercator / Math.PI)) / 2.0 * perAxis;
    }

    /// <summary>
    /// Широта северной границы строки эллипсоидальной сетки — обратная к
    /// <see cref="EllipsoidalRowFraction"/>. По ней тайл Яндекса ставится на экран
    /// точно по своей широте: соседние строки стыкуются без щелей, и поправка
    /// на долю тайла больше не нужна.
    /// </summary>
    /// <param name="row">Номер строки в эллипсоидальной сетке.</param>
    /// <param name="zoom">Уровень сетки.</param>
    public static double EllipsoidalRowLatitude(int row, int zoom)
    {
        int perAxis = TilesPerAxis(zoom);
        double mercator = Math.PI * (1.0 - (2.0 * row / perAxis));
        double t = Math.Exp(-mercator);

        // Обратная проекция не выражается формулой: итерация Снайдера
        // сходится за пару шагов с точностью до долей угловой секунды.
        double phi = (Math.PI / 2.0) - (2.0 * Math.Atan(t));
        for (int step = 0; step < 6; step++)
        {
            double sin = Math.Sin(phi);
            double ratio = (1.0 - (Eccentricity * sin)) / (1.0 + (Eccentricity * sin));
            phi = (Math.PI / 2.0) - (2.0 * Math.Atan(t * Math.Pow(ratio, Eccentricity / 2.0)));
        }

        return phi * 180.0 / Math.PI;
    }

    /// <summary>Долгота в пределах -180…180, чтобы карта сшивалась на 180-м меридиане.</summary>
    public static double NormalizeLongitude(double longitude) =>
        ((((longitude + 180.0) % 360.0) + 360.0) % 360.0) - 180.0;

    /// <summary>
    /// Сколько метров в одном пикселе на широте центра.
    /// Нужно для масштабной линейки.
    /// </summary>
    public static double MetersPerPixel(double latitude, double zoom) =>
        156543.03392804097 * Math.Cos(latitude * Math.PI / 180.0) / Math.Pow(2, zoom);
}
