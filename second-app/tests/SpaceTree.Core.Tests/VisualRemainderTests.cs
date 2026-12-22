using SpaceTree.Core.Analysis;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Navigation;
using SpaceTree.Core.Scanning;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.Visualization;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class VisualRemainderTests
{
    [Fact]
    public async Task PieRemainder_OpensOnlyMembers_AndReturnsToParent()
    {
        using var temp = new TempDirectory();
        for (var i = 1; i <= 20; i++) temp.CreateFile($"file-{i}.bin", i);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Quick);
        var nav = new IndexNavigation(index.Root.FullPath);
        var parent = nav.Current;
        var slices = SpaceLayout.Prepare(index.Root.Children, 4);
        var remainder = Assert.Single(slices, s => s.Members is not null);
        var members = remainder.Members!;
        Assert.Equal(17, members.Count);
        Assert.Equal(members.Sum(m => m.Bytes), remainder.Bytes);
        nav.Go(new(parent.Path, Remainder: new VisualRemainder(index, parent, members)));
        var view = IndexProjectionService.Build(index, nav.Current, NodeSortMode.SizeDescending,
            GroupingMode.None, GroupingScope.Local, new HashSet<string>());
        Assert.True(view.Root.IsVirtual);
        Assert.Equal(remainder.Bytes, view.Root.Size);
        Assert.Equal(members.Count, view.Rows.Count);
        Assert.Equal(100, view.Rows.Sum(r => r.CataloguePercent), 6);
        Assert.All(view.Rows, row => Assert.Same(index.Root, row.Node.ParentDirectory));
        Assert.Equal(members.Count, SpaceAnalysis.Query(index, parent.Path, AnalysisMode.LargestFiles,
            minBytes: 0, scopeRoot: view.Root).Count);
        nav.Back();
        Assert.Equal(parent, nav.Current);
        nav.Forward();
        Assert.True(nav.Current.IsGroup);
        // Переход не возвращает объект, удалённый из индекса после открытия.
        Assert.True(index.Remove(members[0].Node!.FullPath));
        view = IndexProjectionService.Build(index, nav.Current, NodeSortMode.SizeDescending,
            GroupingMode.None, GroupingScope.Local, new HashSet<string>());
        Assert.Equal(members.Count - 1, view.Rows.Count);
        Assert.Equal(remainder.Bytes - members[0].Bytes, view.Root.Size);
    }

    [Fact]
    public async Task MapRemainder_RetainsZeroByteMembers()
    {
        using var temp = new TempDirectory();
        for (var i = 1; i <= 50; i++) temp.CreateFile($"empty-{i}.bin", 0);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Quick);
        var parent = new NavigationLocation(index.Root.FullPath);
        var map = ReadableTreemap.Build(SpaceLayout.PrepareAll(index.Root.Children), 180, 110);
        Assert.NotNull(map.Remainder);
        var remainder = map.Remainder!;
        var location = new NavigationLocation(parent.Path, Remainder: new VisualRemainder(index, parent, remainder.Members));
        var view = IndexProjectionService.Build(index, location, NodeSortMode.SizeDescending,
            GroupingMode.None, GroupingScope.Local, new HashSet<string>());
        Assert.Equal(remainder.Members.Count, view.Items.Count);
        Assert.Equal(0, view.Root.Size);
        Assert.All(view.Rows, row => Assert.Equal(0, row.CataloguePercent));
    }
}
