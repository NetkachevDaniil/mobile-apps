using SpaceTree.Core.Analysis;
using SpaceTree.Core.Caching;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Models;
using SpaceTree.Core.Navigation;
using SpaceTree.Core.Scanning;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.Visualization;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class OptimizationTests
{
    [Fact]
    public async Task SearchByNameDoesNotMatchEveryDescendantOfNamedFolder()
    {
        using var temp = new TempDirectory();
        var named = temp.CreateDirectory("Wanted");
        temp.CreateFile(Path.Combine("Wanted", "unrelated.txt"), 12);
        temp.CreateFile(Path.Combine("Wanted", "wanted.mp4"), 32);
        temp.CreateFile("unrelated.mp4", 2);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var results = IndexProjectionService.Search(index, index.Root, NodeSortMode.SizeDescending, "WANTED");
        Assert.Equal(2, results.Count);
        Assert.Contains(results, r => r.Node.FullPath == named);
        Assert.DoesNotContain(results, r => r.Node.Name == "unrelated.txt");
        Assert.Equal(2, IndexProjectionService.Search(index, index.Root, NodeSortMode.NameAscending, "*.mp4").Count);
        Assert.Equal(3, IndexProjectionService.Search(index, index.Root, NodeSortMode.SizeDescending, "path:" + named).Count);
        Assert.Single(IndexProjectionService.Search(index, index.Find(named)!, NodeSortMode.NameAscending, "wanted"));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => IndexProjectionService.Search(index, index.Root, NodeSortMode.NameAscending, "a", cts.Token));
    }

    [Fact]
    public async Task CompactIndexRetainsPathsAndLookupAfterRenameMoveAndRemove()
    {
        using var temp = new TempDirectory();
        var source = temp.CreateDirectory("source");
        var target = temp.CreateDirectory("target");
        for (var i = 0; i < 80; i++) temp.CreateFile(Path.Combine("source", $"f{i}.txt"), 1);
        var nested = temp.CreateFile(Path.Combine("source", "nested", "deep.bin"), 3);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var count = index.Count;
        var file = index.Find(nested)!;
        var destination = Path.Combine(target, "new");
        Assert.True(index.Relocate(source, destination));
        Assert.Null(index.Find(nested));
        Assert.Same(file, index.Find(Path.Combine(destination, "nested", "deep.bin")));
        Assert.Equal(Path.Combine(destination, "nested", "deep.bin"), file.FullPath);
        Assert.NotNull(index.Find(Path.Combine(destination, "f79.txt")));
        Assert.Equal(count, index.Count);
        var renamed = Path.Combine(destination, "renamed.txt");
        Assert.True(index.Relocate(Path.Combine(destination, "f79.txt"), renamed));
        Assert.Null(index.Find(Path.Combine(destination, "f79.txt")));
        Assert.NotNull(index.Find(renamed));
        Assert.True(index.Remove(renamed));
        Assert.Null(index.Find(renamed));
        Assert.Equal(count - 1, index.Count);
        Assert.True(index.Remove(destination));
        Assert.Equal(2, index.Count);
        Assert.Equal(2, index.Nodes.Count());
    }

    [Fact]
    public async Task StreamingGrowthMatchesFullSnapshotComparison()
    {
        using var temp = new TempDirectory();
        using var cacheDir = new TempDirectory();
        var path = temp.CreateFile("grow.bin", 10);
        temp.CreateFile("same.bin", 5);
        var options = ScanOptions.Deep;
        var first = await FileIndex.ScanAsync(temp.RootPath, options);
        var cache = new IndexCache(cacheDir.RootPath);
        await cache.SaveAsync(first, options);
        await File.WriteAllBytesAsync(path, new byte[25]);
        temp.CreateFile("new.bin", 7);
        var current = await FileIndex.ScanAsync(temp.RootPath, options);
        var full = SpaceAnalysis.CompareNodes(first, current);
        var streamed = await cache.CompareWithCachedAsync(temp.RootPath, options, current);
        Assert.NotNull(streamed);
        Assert.Equal(full.Count, streamed.Count);
        foreach (var item in full) Assert.Equal(item.Value, streamed[item.Key]);
        Assert.Equal(15, streamed[current.Find(path)!]);
    }

    [Fact]
    public void MapShowsSizeDifferencesEvenWithManySmallObjects()
    {
        var sizes = new long[] { 10_000_000_000, 1_000_000_000, 1_000_000, 1000, 1, 0 };
        var slices = sizes.Select((n, i) => new SpaceSlice(i.ToString(), n, null))
            .Concat(Enumerable.Range(0, 2000).Select(i => new SpaceSlice($"empty{i}", 0, null))).ToArray();
        var map = TreemapLayout.Build(slices, 1400, 700);
        Assert.Equal(slices.Length, map.Tiles.Count);
        for (var i = 1; i < sizes.Length; i++) Assert.True(map.Tiles[i - 1].Width * map.Tiles[i - 1].Height > map.Tiles[i].Width * map.Tiles[i].Height);
        Assert.True(map.Tiles[^1].Width * map.Tiles[^1].Height > 0);
    }

    [Fact]
    public void MapMakesLargeFoldersVisiblyDifferent()
    {
        var map = TreemapLayout.Build([
            new("Windows", 42_600_000_000, null), new("Program Files", 27_700_000_000, null),
            new("Program Files x86", 13_900_000_000, null), new("Users", 3_980_000_000, null),
            new("temp", 122_000_000, null), new("empty", 0, null)], 1600, 800);
        double Area(int i) => map.Tiles[i].Width * map.Tiles[i].Height;
        Assert.True(Area(0) / Area(1) > 1.05);
        Assert.True(Area(0) / Area(3) > 1.30);
        Assert.True(Area(4) > Area(5));
    }

    [Fact]
    public void PaletteHasDistinctFirst256Colors()
    {
        var colors = Enumerable.Range(0, 256).Select(ChartPalette.At).ToArray();
        Assert.Equal(colors.Length, colors.Distinct().Count());
        for (var i = 1; i < colors.Length; i++)
        {
            var a = colors[i - 1]; var b = colors[i];
            Assert.True(Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 80);
        }
    }
}
