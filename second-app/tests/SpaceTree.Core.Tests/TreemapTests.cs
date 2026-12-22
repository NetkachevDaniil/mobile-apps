using SpaceTree.Core.Models;
using SpaceTree.Core.Visualization;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class TreemapTests
{
    private static SpaceSlice Slice(string name, long bytes) => new(name, bytes, null);
    private static double Area(SpaceRectangle r) => r.Width * r.Height;

    [Fact]
    public void PrepareAll_KeepsEveryNodeIncludingEmptyFoldersAndTinyFiles()
    {
        var nodes = Enumerable.Range(0, 500).Select(i => (FileSystemNode)new FileNode($"file-{i}.txt",
            $"file-{i}.txt", i, DateTime.Now)).ToList();
        var empty = new DirectoryNode("empty", "empty", 0, DateTime.Now);
        nodes.Add(empty);
        var slices = SpaceLayout.PrepareAll(nodes);
        Assert.Equal(nodes.Count, slices.Count);
        Assert.Contains(slices, s => ReferenceEquals(s.Node, empty) && s.Bytes == 0);
        Assert.All(nodes, node => Assert.Single(slices, s => ReferenceEquals(s.Node, node)));
    }

    [Fact]
    public void VeryUnequalPieHasVisibleSectorsAndExactTotal()
    {
        var slices = new[] { Slice("large", 15_800_000_000), Slice("small", 5_800_000), Slice("tiny", 1_300_000) };
        var pie = SpaceLayout.Pie(slices);
        Assert.Equal(360, pie.Sum(s => s.SweepAngle), 8);
        Assert.All(pie, s => Assert.True(s.SweepAngle >= 4.5 - 1e-8));
        Assert.True(pie[1].SweepAngle > pie[2].SweepAngle);
        Assert.True(pie[0].SweepAngle > pie[1].SweepAngle);
        Assert.Equal(slices.Sum(s => s.Bytes), pie.Sum(s => s.Slice.Bytes));
        Assert.Equal(360, Assert.Single(SpaceLayout.Pie([slices[0]])).SweepAngle);
        Assert.Empty(SpaceLayout.Pie([Slice("zero", 0)]));
    }

    [Theory]
    [InlineData(280, 200)]
    [InlineData(944, 500)]
    [InlineData(1400, 900)]
    [InlineData(2400, 1600)]
    public void RectanglesFillViewportWithoutOverlapAndAreClickable(double width, double height)
    {
        var random = new Random(281);
        var slices = Enumerable.Range(0, 260).Select(i => Slice(i.ToString(),
            i % 4 == 0 ? 0 : random.NextInt64(1, 100000000))).ToArray();
        var layout = TreemapLayout.Build(slices, width, height);
        Assert.Equal(slices.Length, layout.Tiles.Count);
        Assert.Equal(width * height, layout.Tiles.Sum(Area), 5);
        for (var i = 0; i < layout.Tiles.Count; i++)
        {
            var t = layout.Tiles[i];
            Assert.True(t.Width > 0 && t.Height > 0);
            Assert.InRange(t.X, 0, width - t.Width + 1e-7);
            Assert.InRange(t.Y, 0, height - t.Height + 1e-7);
            Assert.Equal(i, layout.HitTest(t.X + t.Width / 2, t.Y + t.Height / 2));
            if (i > 0 && layout.Tiles[i - 1].Slice.Bytes > t.Slice.Bytes)
                Assert.True(Area(layout.Tiles[i - 1]) > Area(t));
            for (var j = i + 1; j < layout.Tiles.Count; j++)
            {
                var other = layout.Tiles[j];
                var overlapX = Math.Min(t.X + t.Width, other.X + other.Width) - Math.Max(t.X, other.X);
                var overlapY = Math.Min(t.Y + t.Height, other.Y + other.Height) - Math.Max(t.Y, other.Y);
                Assert.False(overlapX > 1e-6 && overlapY > 1e-6, $"Overlap {i}/{j}");
            }
        }
        Assert.Equal(-1, layout.HitTest(width + 1, 1));
    }

    [Fact]
    public void ScreenshotExample_TinyPhotosGetDifferentAndUsefulAreas()
    {
        long[] bytes = [15_820_000_000, 6_102_000, 6_060_000, 5_641_000, 2_285_000, 1_971_000, 1_751_000, 1_583_000, 1_447_000];
        var map = TreemapLayout.Build(bytes.Select((b, i) => Slice(i.ToString(), b)).ToArray(), 1400, 700);
        Assert.Equal(bytes.Length, map.Tiles.Count);
        for (var i = 1; i < bytes.Length; i++)
        {
            Assert.True(Area(map.Tiles[i - 1]) > Area(map.Tiles[i]));
            Assert.True(map.Tiles[i].Width > 65 && map.Tiles[i].Height > 40);
        }
        Assert.InRange(Area(map.Tiles[0]) / (1400 * 700), .40, .80);
        Assert.True(Area(map.Tiles[1]) / Area(map.Tiles[^1]) > 1.5);
    }

    [Fact]
    public void AllZero_UsesEqualPositiveAreasWithinViewport()
    {
        var map = TreemapLayout.Build(Enumerable.Range(0, 170).Select(i => Slice(i.ToString(), 0)).ToArray(), 900, 500);
        Assert.Equal(170, map.Tiles.Count);
        Assert.Equal(0, map.TotalBytes);
        Assert.All(map.Tiles, t => Assert.Equal(900d * 500 / 170, Area(t), 5));
        Assert.Equal(900d * 500, map.Tiles.Sum(Area), 5);
    }

    [Fact]
    public void LargeDirectory_AllObjectsStayInOneRectangle()
    {
        var slices = Enumerable.Range(0, 100000).Select(i => Slice(i.ToString(), i)).ToArray();
        var layout = TreemapLayout.Build(slices, 1200, 800);
        Assert.Equal(slices.Length, layout.Tiles.Count);
        Assert.Equal(960000, layout.Tiles.Sum(Area), 4);
        Assert.True(layout.Tiles[^1].Width > 0 && layout.Tiles[^1].Height > 0);
        for (var i = 0; i < layout.Tiles.Count; i += 1000)
        {
            var t = layout.Tiles[i];
            Assert.Equal(i, layout.HitTest(t.X + t.Width / 2, t.Y + t.Height / 2));
        }
    }

    [Fact]
    public void EmptyAndInvalidDimensions_ReturnEmptyLayout()
    {
        Assert.Empty(TreemapLayout.Build([], 1000, 400).Tiles);
        Assert.Empty(TreemapLayout.Build([Slice("a", 0)], 0, 400).Tiles);
        Assert.Empty(TreemapLayout.Build([Slice("a", 0)], double.NaN, 400).Tiles);
    }
}
