using SpaceTree.Core.Models;
using SpaceTree.Core.Visualization;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class ReadableTreemapTests
{
    private static SpaceSlice[] Make(int n) => Enumerable.Range(0, n)
        .Select(i => new SpaceSlice($"project-{i}-long-name", i < 10 ? (10L - i) * 1_000_000_000 : (i % 7 == 0 ? 0 : (n - i) * 100L), null))
        .OrderByDescending(s => s.Bytes).ToArray();

    [Theory]
    [InlineData(650, 310)]
    [InlineData(1100, 620)]
    [InlineData(1360, 665)]
    [InlineData(2000, 950)]
    public void GroupingFillsWindowWithOnlyLabelledTiles(double width, double height)
    {
        var items = Make(80);
        var p = ReadableTreemap.Build(items, width, height);
        Assert.NotNull(p.Remainder);
        Assert.All(p.Layout.Tiles, t => Assert.True(
            ReadableTreemap.CanLabel(t, width, height, ReferenceEquals(t.Slice, p.Remainder!.Slice)),
            $"Неподписанный участок {t.Slice.Name}, {t.Width} x {t.Height}"));
        Assert.Equal(width * height, p.Layout.Tiles.Sum(t => t.Width * t.Height), 5);
        Assert.Equal(items.Sum(s => s.Bytes), p.Layout.Tiles.Sum(t => t.Slice.Bytes));
        Assert.Equal(p.Remainder!.Slice.Bytes, p.Remainder.Members.Sum(s => s.Bytes));
        Assert.Null(p.Remainder.Slice.Node);
        var actual = p.Layout.Tiles.Where(t => !ReferenceEquals(t.Slice, p.Remainder.Slice))
            .Select(t => t.Slice).Concat(p.Remainder.Members).ToArray();
        Assert.Equal(items.Length, actual.Length);
        Assert.All(items, i => Assert.Single(actual, s => ReferenceEquals(i, s)));
        Assert.Contains(p.Layout.Tiles, t => ReferenceEquals(t.Slice, items[0]));
        var other = Assert.Single(p.Layout.Tiles, t => ReferenceEquals(t.Slice, p.Remainder.Slice));
        Assert.Same(other.Slice, p.Layout.Tiles[p.Layout.HitTest(other.X + other.Width / 2, other.Y + other.Height / 2)].Slice);
    }

    [Fact]
    public void WideWindowRetainsMoreIndividualObjects()
    {
        var source = Make(150);
        var small = ReadableTreemap.Build(source, 650, 330);
        var big = ReadableTreemap.Build(source, 1800, 950);
        Assert.NotNull(small.Remainder);
        Assert.True(big.Layout.Tiles.Count > small.Layout.Tiles.Count);
        Assert.True((big.Remainder?.Members.Count ?? 0) < small.Remainder!.Members.Count);
    }

    [Fact]
    public void DoNotGroupWhenAllLabelsAlreadyFit()
    {
        var source = new[] { new SpaceSlice("a", 900, null), new SpaceSlice("b", 700, null), new SpaceSlice("c", 400, null) };
        var map = ReadableTreemap.Build(source, 1400, 800);
        Assert.Null(map.Remainder);
        Assert.Equal(3, map.Layout.Tiles.Count);
        Assert.All(map.Layout.Tiles, t => Assert.True(ReadableTreemap.CanLabel(t, 1400, 800)));
    }

    [Fact]
    public void TinyAggregateDoesNotSwallowReadableLargeFiles()
    {
        var source = new[] { new SpaceSlice("a", 900, null), new SpaceSlice("b", 700, null), new SpaceSlice("tiny", 1, null) };
        var map = ReadableTreemap.Build(source, 1400, 800);
        Assert.NotNull(map.Remainder);
        Assert.Same(source[2], Assert.Single(map.Remainder!.Members));
        Assert.Contains(map.Layout.Tiles, t => ReferenceEquals(t.Slice, source[0]));
        Assert.Contains(map.Layout.Tiles, t => ReferenceEquals(t.Slice, source[1]));
        Assert.All(map.Layout.Tiles, t => Assert.True(ReadableTreemap.CanLabel(t, 1400, 800, ReferenceEquals(t.Slice, map.Remainder.Slice))));
    }

    [Fact]
    public void ScaleDoesNotCascadeAndHideMediumSizedFolders()
    {
        double[] megabytes = [46899, 46080, 34816, 21299, 11981, 9032, 7578, 4096, 3686, 3185, 2970, 2232, 966, 878, 867, 547, 458, 436, 428, 409, 328, 192, 161, 147, 115, 110, 109, 108, 104, 98, 88.6, 72.8, 71.7, 64.5, 63.9, 61.9, 32, 16.8, 16.6, 16.5, 13.9, 13.9];
        var source = megabytes.Select((n, i) => new SpaceSlice($"folder-long-{i}", (long)(n * 1048576), null))
            .Concat(Enumerable.Range(1, 21).Select(i => new SpaceSlice($"small-{i}", i * 350_000, null))).ToArray();
        var result = ReadableTreemap.Build(source, 1360, 665);
        Assert.NotNull(result.Remainder);
        Assert.True(result.Layout.Tiles.Count >= 25, $"Слишком много объектов скрыто: {result.Layout.Tiles.Count}");
        Assert.All(source.Take(20), s => Assert.Contains(result.Layout.Tiles, t => ReferenceEquals(t.Slice, s)));
    }

    [Fact]
    public void EmptyAndDenseMapsPreserveAllMembers()
    {
        var source = Enumerable.Range(0, 100000).Select(i => new SpaceSlice($"empty-folder-{i}", 0, null)).ToArray();
        var p = ReadableTreemap.Build(source, 1200, 650);
        Assert.NotNull(p.Remainder);
        Assert.Equal(0, p.Remainder!.Slice.Bytes);
        Assert.True(p.Layout.Tiles.Count < 200);
        Assert.Equal(source.Length, p.Remainder.Members.Count + p.Layout.Tiles.Count - 1);
        Assert.All(p.Layout.Tiles, t => Assert.True(ReadableTreemap.CanLabel(t, 1200, 650,
            ReferenceEquals(t.Slice, p.Remainder.Slice))));
        Assert.Equal(1200d * 650, p.Layout.Tiles.Sum(t => t.Width * t.Height), 4);
        var untouched = ReadableTreemap.Build(source, 0, 0);
        Assert.Empty(untouched.Layout.Tiles);
    }

    [Fact]
    public void GroupDoesNotChangePhysicalParents()
    {
        var folder = new DirectoryNode("root", Path.GetFullPath("root"), 0, DateTime.Now);
        var files = Enumerable.Range(0, 100).Select(i => new FileNode($"file-{i}", Path.Combine(folder.FullPath, $"file-{i}"), 1, DateTime.Now)).ToArray();
        folder.LoadChildren(files, files.Sum(f => f.Size), DateTime.Now);
        var p = ReadableTreemap.Build(SpaceLayout.PrepareAll(folder.Children), 800, 450);
        Assert.NotNull(p.Remainder);
        Assert.All(p.Remainder!.Members, s => Assert.Same(folder, s.Node!.ParentDirectory));
        Assert.Equal(100, folder.ChildCount);
    }
}
