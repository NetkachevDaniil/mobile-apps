using SpaceTree.Core.Analysis;
using SpaceTree.Core.Caching;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Management;
using SpaceTree.Core.Models;
using SpaceTree.Core.Navigation;
using SpaceTree.Core.Scanning;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.Visualization;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class IndexFeaturesTests
{
    [Fact]
    public async Task IndexNavigation_NoRescanAndCorrectDenominator()
    {
        using var temp = new TempDirectory();
        var a = temp.CreateFile(Path.Combine("Games", "a.bin"), 300);
        temp.CreateFile("b.bin", 700);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Quick);
        Assert.Equal(1000, index.Root.Size);
        var folder = Assert.IsType<DirectoryNode>(index.Find(temp.PathOf("Games")));
        Assert.True(folder.IsLoaded);
        // Изменяем реальный файл после анализа: навигация обязана использовать старый индекс.
        await File.WriteAllBytesAsync(a, new byte[900]);
        var view = IndexProjectionService.Build(index, new(folder.FullPath), NodeSortMode.SizeDescending,
            GroupingMode.None, GroupingScope.Local, new HashSet<string>());
        var row = Assert.Single(view.Rows);
        Assert.Equal(300, row.Node.Size);
        Assert.Equal(100d, row.CataloguePercent);
        Assert.Equal(IndexProjectionService.Ratio(300, index.VolumeCapacity), row.DiskPercent);
        Assert.Equal(0L, index.Revision);
    }

    [Fact]
    public async Task RecursiveGroups_PartitionFilesAndRetainParents()
    {
        using var temp = new TempDirectory();
        var jpg = temp.CreateFile(Path.Combine("A", "photo.jpg"), 100);
        temp.CreateFile(Path.Combine("B", "photo.jpg"), 200);
        temp.CreateFile("film.mp4", 300);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var dir = Assert.IsType<DirectoryNode>(index.Root);
        var groups = VirtualGrouper.Group(dir, GroupingMode.ByType, recursive: true);
        Assert.Equal(600, groups.Sum(g => g.Size));
        Assert.Equal(3, index.Root.FilesInSubtree);
        Assert.Equal(2, index.Root.FoldersInSubtree);
        Assert.Equal(3, groups.Sum(g => g.FilesInSubtree));
        var photos = Assert.Single(groups, g => g.Name == "Изображения");
        Assert.Equal(300, photos.Size);
        Assert.Equal(2, photos.Children.Count);
        Assert.Equal(temp.PathOf("A"), index.Find(jpg)!.ParentDirectory!.FullPath);
        var projection = IndexProjectionService.Build(index, new(dir.FullPath, GroupingMode.ByType,
            GroupingScope.Recursive, photos.Key), NodeSortMode.SizeDescending, GroupingMode.ByType,
            GroupingScope.Recursive, new HashSet<string>());
        Assert.Equal(300, projection.Root.Size);
        Assert.Equal(100, projection.Rows.Sum(row => row.CataloguePercent), 5);
        Assert.Equal(2, projection.Rows.Count);
    }

    [Fact]
    public async Task Cache_RoundTripsIndexAndIsReadOnlyUntilRefresh()
    {
        using var temp = new TempDirectory();
        using var store = new TempDirectory();
        var path = temp.CreateFile(Path.Combine("Folder", "report.txt"), 512);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var cache = new IndexCache(store.RootPath);
        await cache.SaveAsync(index, ScanOptions.Deep);
        var loaded = Assert.IsType<FileIndex>(await cache.TryLoadAsync(temp.RootPath, ScanOptions.Deep));
        Assert.True(loaded.IsStale);
        Assert.Equal(index.Count, loaded.Count);
        Assert.Equal(index.Root.Size, loaded.Root.Size);
        Assert.Equal(index.Root.FilesInSubtree, loaded.Root.FilesInSubtree);
        Assert.Equal(index.Find(path)!.CreationTime, loaded.Find(path)!.CreationTime);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new IndexFileOperations(loaded, ScanOptions.Deep)
            .CreateAsync(temp.RootPath, "blocked.txt", false));
        Assert.False(File.Exists(temp.PathOf("blocked.txt")));
    }

    [Fact]
    public async Task Operations_UpdateOnlyAffectedSubtrees()
    {
        using var temp = new TempDirectory();
        var source = temp.CreateFile(Path.Combine("source", "a.bin"), 512);
        var dest = temp.CreateDirectory("target");
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var service = new IndexFileOperations(index, ScanOptions.Deep);
        var created = await service.CreateAsync(dest, "empty.txt", false);
        Assert.NotNull(index.Find(created));
        var renamed = await service.RenameAsync(source, "b.bin");
        Assert.Null(index.Find(source));
        Assert.Equal(512, index.Find(renamed)!.Size);
        var copy = await service.ExecuteAsync([renamed], FileAction.Copy, dest);
        Assert.True(Assert.Single(copy).Success);
        Assert.Equal(1024, index.Root.Size);
        var deletion = await service.ExecuteAsync([Path.Combine(dest, "b.bin")], FileAction.Delete,
            deletionMode: DeletionMode.Permanent);
        Assert.True(Assert.Single(deletion).Success);
        Assert.Equal(512, index.Root.Size);
        var move = await service.ExecuteAsync([renamed], FileAction.Move, dest);
        Assert.True(Assert.Single(move).Success);
        Assert.Equal(512, index.Root.Size);
        Assert.Null(index.Find(renamed));
        Assert.Equal(512, index.Find(Path.Combine(dest, "b.bin"))!.Size);
        Assert.Equal(512, index.Find(dest)!.Size);
    }

    [Fact]
    public async Task Operations_RejectConflictsPathTraversalAndChangedFile()
    {
        using var temp = new TempDirectory();
        var source = temp.CreateFile("file.bin", 50);
        var target = temp.CreateDirectory("target");
        var other = temp.CreateFile(Path.Combine("target", "file.bin"), 10);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var operations = new IndexFileOperations(index, ScanOptions.Deep);
        var result = await operations.ExecuteAsync([source], FileAction.Copy, target);
        Assert.False(Assert.Single(result).Success);
        Assert.Equal(10, new FileInfo(other).Length);
        await Assert.ThrowsAsync<ArgumentException>(() => operations.CreateAsync(target, "../escape", false));
        await File.WriteAllBytesAsync(source, new byte[60]);
        result = await operations.ExecuteAsync([source], FileAction.Delete, deletionMode: DeletionMode.Permanent);
        Assert.False(Assert.Single(result).Success);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public async Task RefreshEntry_UpdatesAncestorsAndGrowth()
    {
        using var temp = new TempDirectory();
        var file = temp.CreateFile(Path.Combine("a", "file.bin"), 20);
        var baseline = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        await File.WriteAllBytesAsync(file, new byte[60]);
        await index.RefreshEntryAsync(file, ScanOptions.Deep);
        Assert.Equal(60, index.Root.Size);
        Assert.Equal(60, index.Find(temp.PathOf("a"))!.Size);
        var growth = SpaceAnalysis.Compare(baseline, index);
        Assert.Equal(40, growth[file]);
        Assert.Contains(SpaceAnalysis.Query(index, temp.RootPath, AnalysisMode.Growth, minBytes: 0, growth: growth),
            item => item.Node.FullPath == file && item.GrowthBytes == 40);
    }

    [Fact]
    public void Visualizations_PreserveTotalAndArea()
    {
        var nodes = Enumerable.Range(1, 200).Select(i => new FileNode($"f{i}", $"f{i}", i, DateTime.Now)).ToArray();
        var slices = SpaceLayout.Prepare(nodes, 15);
        Assert.Equal(15, slices.Count);
        Assert.Equal(nodes.Sum(n => n.Size), slices.Sum(s => s.Bytes));
        Assert.Equal(360, SpaceLayout.Pie(slices).Sum(s => s.SweepAngle), 6);
        var map = SpaceLayout.Treemap(slices, 800, 400);
        Assert.Equal(15, map.Count);
        Assert.Equal(320000, map.Sum(r => r.Width * r.Height), 4);
        Assert.All(map, r =>
        {
            Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= 800.00001 && r.Y + r.Height <= 400.00001);
            Assert.Equal(320000d * r.Slice.Bytes / slices.Sum(s => s.Bytes), r.Width * r.Height, 4);
        });
    }

    [Fact]
    public async Task IndexCancel_DoesNotProduceUsableSnapshot()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("a.bin", 10);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep, token: cts.Token));
    }
}
