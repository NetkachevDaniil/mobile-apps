using SpaceTree.Core.Analysis;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Navigation;
using SpaceTree.Core.Scanning;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.Visualization;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class UnifiedSearchTests
{
    [Fact]
    public async Task TreeAndCharts_UseSameQuery_ButChartDoesNotDoubleCount()
    {
        using var temp = new TempDirectory();
        var folder = temp.CreateDirectory("wanted");
        temp.CreateFile(Path.Combine("wanted", "wanted.mp4"), 30);
        temp.CreateFile(Path.Combine("wanted", "other.txt"), 20);
        temp.CreateFile("wanted.mp4", 10);
        temp.CreateFile("unrelated.mp4", 90);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Quick);
        var projection = IndexProjectionService.Build(index, new(index.Root.FullPath),
            NodeSortMode.SizeDescending, GroupingMode.None, GroupingScope.Local,
            new HashSet<string>(), "wanted");
        Assert.Equal(3, projection.Rows.Count);
        Assert.Equal(2, projection.ChartItems.Count);
        Assert.Contains(projection.ChartItems, n => n.FullPath == folder);
        Assert.Equal(60L, projection.ChartItems.Sum(n => n.Size));
        Assert.Equal(60L, SpaceLayout.Prepare(projection.ChartItems).Sum(s => s.Bytes));
        Assert.Equal(60L, SpaceLayout.PrepareAll(projection.ChartItems).Sum(s => s.Bytes));
    }

    [Fact]
    public async Task Analysis_UsesTheSameNameWildcardAndPathRules_BeforeTopLimit()
    {
        using var temp = new TempDirectory();
        var folder = temp.CreateDirectory("wanted");
        var nested = temp.CreateFile(Path.Combine("wanted", "small.mp4"), 20);
        temp.CreateFile(Path.Combine("wanted", "large.txt"), 100);
        temp.CreateFile("other.mp4", 30);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Quick);
        // Папка с именем wanted не превращает все её файлы в совпадения имени.
        Assert.Empty(SpaceAnalysis.Query(index, index.Root.FullPath, AnalysisMode.LargestFiles,
            minBytes: 0, pattern: "wanted"));
        var query = SpaceAnalysis.Query(index, index.Root.FullPath, AnalysisMode.LargestFiles,
            minBytes: 0, pattern: "*.mp4", limit: 1);
        Assert.Equal("other.mp4", Assert.Single(query).Node.Name);
        var path = SpaceAnalysis.Query(index, index.Root.FullPath, AnalysisMode.LargestFiles,
            minBytes: 0, pattern: "path:" + folder);
        Assert.Contains(path, e => e.Node.FullPath == nested);
        Assert.Equal(2, path.Count);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => SpaceAnalysis.Query(index, index.Root.FullPath,
            AnalysisMode.LargestFiles, minBytes: 0, token: cts.Token));
    }

    [Fact]
    public async Task RemainderGrouping_DrillsIntoSubsetNotWholePhysicalFolder()
    {
        using var temp = new TempDirectory();
        var a = temp.CreateFile("keep.txt", 10);
        var b = temp.CreateFile("keep.mp4", 20);
        temp.CreateFile("outside.txt", 100);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Quick);
        var members = SpaceLayout.PrepareAll(new[] { index.Find(a)!, index.Find(b)! });
        var nav = new IndexNavigation(index.Root.FullPath);
        var rest = new VisualRemainder(index, nav.Current, members);
        var location = new NavigationLocation(index.Root.FullPath, Remainder: rest);
        nav.Go(location);
        var grouped = IndexProjectionService.Build(index, nav.Current, NodeSortMode.SizeDescending,
            GroupingMode.ByExtension, GroupingScope.Local, new HashSet<string>());
        Assert.Equal(2, grouped.Items.Count);
        Assert.All(grouped.Items, item => Assert.True(item.IsVirtual));
        Assert.Equal(30L, grouped.Items.Sum(n => n.Size));
        var txt = Assert.IsType<SpaceTree.Core.Models.VirtualGroupNode>(
            Assert.Single(grouped.Items, n => n.Name == ".txt"));
        nav.Go(new NavigationLocation(location.Path, txt.Mode, GroupingScope.Local, txt.Key, rest));
        var subgroup = IndexProjectionService.Build(index, nav.Current, NodeSortMode.SizeDescending,
            GroupingMode.ByExtension, GroupingScope.Local, new HashSet<string>());
        Assert.Equal(a, Assert.Single(subgroup.Items).FullPath);
        Assert.Equal(10L, subgroup.Root.Size);
        nav.Back();
        Assert.Equal(location, nav.Current);
    }
}
