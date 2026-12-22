using System.Diagnostics;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Models;
using SpaceTree.Core.Navigation;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.Scanning;
using Xunit;
using Xunit.Abstractions;

namespace SpaceTree.Core.Tests;

public sealed class IndexLoadTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Index_10000Files_ReportsScanAndNavigationTiming()
    {
        using var temp = new TempDirectory();
        for (var i = 0; i < 100; i++)
        {
            var dir = temp.CreateDirectory("p" + i);
            for (var j = 0; j < 100; j++) File.WriteAllBytes(Path.Combine(dir, "f" + j), [42]);
        }
        var start = Stopwatch.StartNew();
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var scanMs = start.Elapsed.TotalMilliseconds;
        Assert.Equal(10000, index.Root.Size);
        Assert.Equal(10101, index.Count);
        start.Restart();
        var root = IndexProjectionService.Build(index, new(temp.RootPath), NodeSortMode.SizeDescending,
            GroupingMode.None, GroupingScope.Local, new HashSet<string>());
        for (var i = 0; i < 100; i++)
        {
            var view = IndexProjectionService.Build(index, new(temp.PathOf("p" + i)), NodeSortMode.SizeDescending,
                GroupingMode.None, GroupingScope.Local, new HashSet<string>());
            Assert.Equal(100, view.Rows.Count);
        }
        Assert.Equal(100, root.Rows.Count);
        output.WriteLine($"10000 файлов; сканирование {scanMs:F1} мс; 100 переходов {start.Elapsed.TotalMilliseconds:F1} мс.");
    }
}
