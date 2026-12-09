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
        // Целая часть — строка тайла у Яндекса, дробная — место внутри строки.
        double fraction = TileMath.EllipsoidalRowFraction(55.751244, 16);

        Assert.Equal(20546, (int)Math.Floor(fraction));
        Assert.InRange(fraction - Math.Floor(fraction), 0.0, 1.0);
    }

    [Fact]
    public void Ellipsoidal_Row_Splits_World_In_Half_At_Equator()
    {
        Assert.Equal(512, TileMath.EllipsoidalRow(0, 10));
    }

    [Theory]
    [InlineData(0.0, 10)]
    [InlineData(55.751244, 16)]
    [InlineData(69.0, 14)]
    [InlineData(-33.87, 12)]
    public void Ellipsoidal_Row_Latitude_Maps_Back_To_The_Same_Row(double latitude, int zoom)
    {
        // Обратный перевод — то, по чему картинка ставится на экран.
        int row = TileMath.EllipsoidalRow(latitude, zoom);
        double top = TileMath.EllipsoidalRowLatitude(row, zoom);

        Assert.True(top >= latitude);
        Assert.Equal(row, TileMath.EllipsoidalRowFraction(top, zoom), 6);
    }

    [Fact]
    public void Ellipsoidal_Rows_Go_Down_The_Map()
    {
        Assert.True(TileMath.EllipsoidalRowLatitude(20545, 16) > TileMath.EllipsoidalRowLatitude(20546, 16));
    }

    [Fact]
    public void Ellipsoidal_Row_Is_One_Tile_Tall_On_Screen()
    {
        // Соседние строки стыкуются: между ними нет ни щели, ни нахлёста —
        // именно из-за дробной поправки раньше были видны горизонтальные линии.
        const int zoom = 16;
        (double _, double top) = TileMath.GeoToPixel(
            new GeoPoint(TileMath.EllipsoidalRowLatitude(20545, zoom), 37.6), zoom);
        (double _, double bottom) = TileMath.GeoToPixel(
            new GeoPoint(TileMath.EllipsoidalRowLatitude(20546, zoom), 37.6), zoom);

        Assert.InRange(bottom - top, TileMath.TileSize - 1, TileMath.TileSize + 1);
    }

    [Fact]
    public void Ellipsoidal_Row_Latitude_Stays_Inside_The_World()
    {
        Assert.Equal(TileMath.MaxLatitude, TileMath.EllipsoidalRowLatitude(0, 0), 1);
        Assert.Equal(-TileMath.MaxLatitude, TileMath.EllipsoidalRowLatitude(1, 0), 1);
    }
}
