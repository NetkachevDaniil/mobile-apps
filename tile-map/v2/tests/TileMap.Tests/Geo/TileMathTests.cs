using TileMap.Core.Geo;

namespace TileMap.Tests.Geo;

/// <summary>Проверки проекции и переводов координат.</summary>
public class TileMathTests
{
    [Fact]
    public void GeoToTile_For_Red_Square_Matches_Known_Tile()
    {
        // Красная площадь, 12-й уровень — адрес известен заранее.
        TileIndex tile = TileMath.GeoToTile(new GeoPoint(55.7539, 37.6208), 12);

        Assert.Equal(12, tile.Zoom);
        Assert.Equal(2476, tile.X);
        Assert.Equal(1280, tile.Y);
    }

    [Fact]
    public void Geo_To_Pixel_And_Back_Keeps_Coordinates()
    {
        GeoPoint point = new(59.9343, 30.3351);

        (double x, double y) = TileMath.GeoToPixel(point, 15);
        GeoPoint restored = TileMath.PixelToGeo(x, y, 15);

        Assert.Equal(point.Latitude, restored.Latitude, 6);
        Assert.Equal(point.Longitude, restored.Longitude, 6);
    }

    [Fact]
    public void TileToGeo_Returns_NorthWest_Corner()
    {
        GeoPoint corner = TileMath.TileToGeo(new TileIndex(0, 0, 1));

        Assert.Equal(TileMath.MaxLatitude, corner.Latitude, 5);
        Assert.Equal(-180, corner.Longitude, 6);
    }

    [Fact]
    public void Longitude_Is_Normalized_Across_Date_Line()
    {
        Assert.Equal(-179, TileMath.NormalizeLongitude(181), 6);
        Assert.Equal(179, TileMath.NormalizeLongitude(-181), 6);
    }

    [Fact]
    public void Tiles_Per_Axis_Doubles_With_Zoom()
    {
        Assert.Equal(1, TileMath.TilesPerAxis(0));
        Assert.Equal(1024, TileMath.TilesPerAxis(10));
        Assert.Throws<ArgumentOutOfRangeException>(() => TileMath.TilesPerAxis(-1));
    }

    [Fact]
    public void Meters_Per_Pixel_Shrinks_When_Zoom_Grows()
    {
        double coarse = TileMath.MetersPerPixel(55.75, 10);
        double fine = TileMath.MetersPerPixel(55.75, 16);

        Assert.True(coarse > fine);
        Assert.InRange(coarse, 70, 110); // на 10-м уровне в Москве ≈ 86 м/пиксель
    }

    [Fact]
    public void Ellipsoidal_Row_Differs_From_Spherical_At_High_Latitude()
    {
        // Москва, 16-й уровень: сферическая сетка даёт строку 20488,
        // а эллипсоидальная (EPSG:3395, как у Яндекса) — 20546.
        // Без поправки карта уезжает почти на 58 тайлов.
        Assert.Equal(20488, TileMath.GeoToTile(new GeoPoint(55.751244, 37.618423), 16).Y);
        Assert.Equal(20546, TileMath.EllipsoidalRow(55.751244, 16));
    }

    [Fact]
    public void Ellipsoidal_Conversion_Keeps_Column_And_Zoom()
    {
        // Верхняя кромка строки 20488 — широта 55.75185, для неё строка 20545.
        TileIndex ellipsoidal = TileMath.ToEllipsoidalTile(new TileIndex(39616, 20488, 16));

        Assert.Equal(39616, ellipsoidal.X);
        Assert.Equal(16, ellipsoidal.Zoom);
        Assert.Equal(20545, ellipsoidal.Y);
    }

    [Fact]
    public void Ellipsoidal_Row_Fraction_Keeps_Part_Of_Tile()
    {
        // Дробная часть нужна, чтобы поднять картинку внутри строки.
        double fraction = TileMath.EllipsoidalRowFraction(55.751244, 16);

        Assert.Equal(20546, (int)Math.Floor(fraction));
        Assert.InRange(fraction - Math.Floor(fraction), 0.0, 1.0);
    }

    [Fact]
    public void Ellipsoidal_Row_Splits_World_In_Half_At_Equator()
    {
        Assert.Equal(512, TileMath.EllipsoidalRow(0, 10));
    }
}
