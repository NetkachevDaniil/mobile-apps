using TileMap.Core.Geo;

namespace TileMap.Tests.Geo;

/// <summary>Проверки расстояний: они же используются в подписи длины маршрута.</summary>
public class GeoDistanceTests
{
    [Fact]
    public void One_Degree_Of_Latitude_Is_About_111_Kilometers()
    {
        double meters = GeoDistance.Meters(new GeoPoint(0, 0), new GeoPoint(1, 0));

        Assert.InRange(meters, 110_000, 112_500);
    }

    [Fact]
    public void Distance_To_Itself_Is_Zero()
    {
        GeoPoint point = new(55.75, 37.62);

        Assert.Equal(0, GeoDistance.Meters(point, point), 6);
    }

    [Fact]
    public void Polyline_Sums_All_Segments()
    {
        GeoPoint[] points =
        [
            new(0, 0),
            new(0, 1),
            new(0, 2),
        ];

        double total = GeoDistance.PolylineMeters(points);
        double single = GeoDistance.Meters(points[0], points[1]);

        Assert.Equal(single * 2, total, 3);
    }

    [Fact]
    public void Format_Uses_Meters_And_Kilometers()
    {
        Assert.Contains("м", GeoDistance.Format(840));
        Assert.Contains("км", GeoDistance.Format(12_400));
        Assert.Contains("km", GeoDistance.Format(12_400, useMetricSuffixes: false));
    }
}
