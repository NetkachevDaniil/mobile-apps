using TileMap.Core.Geo;
using TileMap.Core.Tiles;

namespace TileMap.Tests.Tiles;

/// <summary>
/// Контур покрытия и второй слой гибрида: проверяем, что для 2ГИС зона задана,
/// для мировых карт её нет, а подписи гибрида берутся с отдельного адреса.
/// </summary>
public sealed class CoverageAreaTests
{
    [Fact]
    public void TwoGis_has_outline()
    {
        IReadOnlyList<GeoPoint> outline = CoverageArea.For("2gis");

        Assert.True(outline.Count >= 20, $"Точек контура: {outline.Count}");
        Assert.All(outline, point =>
        {
            Assert.InRange(point.Latitude, -TileMath.MaxLatitude, TileMath.MaxLatitude);
            Assert.InRange(point.Longitude, -180, 180);
        });
    }

    [Fact]
    public void TwoGis_has_several_zones()
    {
        IReadOnlyList<CoverageZone> zones = CoverageArea.Zones("2gis");

        // Материк и Калининград не связаны: это отдельные контуры.
        Assert.True(zones.Count >= 2, $"Участков: {zones.Count}");
        Assert.All(zones, zone => Assert.True(zone.Outline.Count >= 3));
    }

    [Fact]
    public void World_maps_have_no_outline()
    {
        Assert.Empty(CoverageArea.For("osm"));
        Assert.Empty(CoverageArea.For("google"));
        Assert.Empty(CoverageArea.For(string.Empty));
        Assert.False(CoverageArea.HasZones("osm"));
        Assert.True(CoverageArea.HasZones("2gis"));
    }

    [Fact]
    public void Outline_is_case_insensitive()
    {
        Assert.Equal(CoverageArea.For("2gis").Count, CoverageArea.For("2GIS").Count);
    }

    [Fact]
    public void Yandex_hybrid_requests_labels_from_overlay_host()
    {
        TileSource hybrid = TileSource.CreateDefaults().Single(source => source.Id == "yandex-hyb");

        Assert.True(hybrid.HasOverlay);
        Uri uri = hybrid.GetOverlayUri(new TileIndex(10, 20, 5));

        Assert.Contains("l=skl", uri.AbsoluteUri, StringComparison.Ordinal);
        Assert.Contains("/tiles?", uri.AbsoluteUri, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(55.7539, 37.6208)]   // Москва
    [InlineData(59.9343, 30.3351)]   // Санкт-Петербург
    [InlineData(43.1155, 131.8855)]  // Владивосток
    [InlineData(43.2389, 76.8897)]   // Алматы
    [InlineData(54.9833, 82.8964)]   // Новосибирск
    [InlineData(54.7104, 20.4522)]   // Калининград
    public void Russian_cities_are_inside_coverage(double latitude, double longitude)
    {
        Assert.True(CoverageArea.Contains("2gis", new GeoPoint(latitude, longitude)));
    }

    [Theory]
    [InlineData(53.9006, 27.5590)]   // Минск
    [InlineData(50.4501, 30.5234)]   // Киев — центр Украины
    [InlineData(49.8397, 24.0297)]   // Львов — запад Украины
    [InlineData(47.0105, 28.8638)]   // Кишинёв
    [InlineData(41.7151, 44.8271)]   // Тбилиси
    [InlineData(40.1792, 44.4991)]   // Ереван
    [InlineData(40.4093, 49.8671)]   // Баку
    [InlineData(41.2995, 69.2401)]   // Ташкент
    [InlineData(42.8746, 74.5698)]   // Бишкек
    [InlineData(38.5598, 68.7870)]   // Душанбе
    public void Cis_capitals_are_inside_coverage(double latitude, double longitude)
    {
        Assert.True(
            CoverageArea.Contains("2gis", new GeoPoint(latitude, longitude)),
            $"{latitude}, {longitude}");
    }

    [Theory]
    [InlineData(59.3293, 18.0686)]   // Стокгольм
    [InlineData(52.5200, 13.4050)]   // Берлин
    [InlineData(48.8566, 2.3522)]    // Париж
    [InlineData(35.6762, 139.6503)]  // Токио
    [InlineData(40.7128, -74.0060)]  // Нью-Йорк
    [InlineData(52.2297, 21.0122)]   // Варшава
    [InlineData(44.4268, 26.1025)]   // Бухарест
    [InlineData(41.0082, 28.9784)]   // Стамбул
    public void Foreign_cities_are_outside_coverage(double latitude, double longitude)
    {
        Assert.False(CoverageArea.Contains("2gis", new GeoPoint(latitude, longitude)));
    }

    [Theory]
    [InlineData("osm")]
    [InlineData("google")]
    [InlineData("")]
    public void World_maps_cover_every_point(string familyId)
    {
        Assert.True(CoverageArea.Contains(familyId, new GeoPoint(59.3293, 18.0686)));
    }

    [Fact]
    public void Plain_sources_have_no_overlay()
    {
        TileSource osm = TileSource.CreateDefaults().Single(source => source.Id == "osm");

        Assert.False(osm.HasOverlay);
    }
}
