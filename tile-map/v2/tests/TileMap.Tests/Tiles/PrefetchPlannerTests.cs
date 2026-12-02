using TileMap.Core.Geo;
using TileMap.Core.Tiles;

namespace TileMap.Tests.Tiles;

/// <summary>Проверки плана предварительной загрузки.</summary>
public class PrefetchPlannerTests
{
    private static GeoBounds SmallArea => new(55.74, 37.60, 55.76, 37.63);

    [Fact]
    public void Region_On_Low_Zoom_Has_Expected_Size()
    {
        List<TileIndex> tiles = [.. PrefetchPlanner.RegionTiles(SmallArea, 10)];

        Assert.NotEmpty(tiles);
        Assert.All(tiles, tile => Assert.Equal(10, tile.Zoom));
    }

    [Fact]
    public void Plan_Goes_From_Low_Zoom_To_High_Zoom()
    {
        IReadOnlyList<TileIndex> plan = PrefetchPlanner.Plan(SmallArea, 8, 10, 5000);

        int firstHigher = plan.ToList().FindIndex(tile => tile.Zoom == 9);
        int lastLower = plan.ToList().FindLastIndex(tile => tile.Zoom == 8);

        Assert.True(firstHigher > lastLower);
    }

    [Fact]
    public void Limit_Stops_The_Plan()
    {
        IReadOnlyList<TileIndex> plan = PrefetchPlanner.Plan(SmallArea, 0, 18, 25);

        Assert.Equal(25, plan.Count);
    }

    [Fact]
    public void Estimate_Matches_Plan_Size_Without_Limit()
    {
        int estimate = PrefetchPlanner.Estimate(SmallArea, 10, 12);
        int planned = PrefetchPlanner.Plan(SmallArea, 10, 12, 100_000).Count;

        Assert.Equal(estimate, planned);
    }

    [Fact]
    public void Broken_Bounds_Are_Rejected()
    {
        GeoBounds broken = new(60, 30, 50, 20);

        Assert.False(broken.IsValid);
        Assert.Throws<ArgumentException>(() => PrefetchPlanner.Plan(broken, 5, 6, 100));
    }

    [Fact]
    public void Estimate_For_Broken_Input_Is_Zero()
    {
        Assert.Equal(0, PrefetchPlanner.Estimate(new GeoBounds(60, 30, 50, 20), 5, 6));
    }
}
