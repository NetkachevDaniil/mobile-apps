using SpaceTree.Core.Formatting;
using SpaceTree.Core.Management;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Navigation;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.Scanning;
using Xunit;

namespace SpaceTree.Core.Tests;
public sealed class RedesignTests
{
    [Theory]
    [InlineData(0, true, "0%")]
    [InlineData(0.00001, true, "<0,01%")]
    [InlineData(48.234, true, "48,23%")]
    [InlineData(125.1, true, "125,1%")]
    [InlineData(0, false, "—")]
    public void Percentage_UsesClearRussianFormat(double value, bool known, string expected) =>
        Assert.Equal(expected, SizeFormatter.FormatPercent(value, known));

    [Theory]
    [InlineData(false, true, 50, 50, false)]
    [InlineData(true, false, 50, 50, false)]
    [InlineData(true, true, 4, 5, false)]
    [InlineData(true, true, 12, 0, true)]
    [InlineData(true, true, 0, -13, true)]
    public void Drag_RequiresExplicitModifierAndMotion(bool alt, bool down, double dx, double dy, bool expected) =>
        Assert.Equal(expected, FileDragGesture.CanStart(alt, down, dx, dy, 4, 4));

    [Fact]
    public void Drop_RejectsSelfParentAndChild()
    {
        using var temp = new TempDirectory();
        var source = temp.CreateDirectory("source");
        var child = temp.CreateDirectory(Path.Combine("source", "child"));
        var dest = temp.CreateDirectory("other");
        Assert.False(FileDragGesture.IsValidTarget([source], source));
        Assert.False(FileDragGesture.IsValidTarget([source], temp.RootPath));
        Assert.False(FileDragGesture.IsValidTarget([source], child));
        Assert.True(FileDragGesture.IsValidTarget([source], dest));
    }

    [Fact]
    public async Task Filter_RetainsScopeAndActualParentDenominators()
    {
        using var temp = new TempDirectory();
        temp.CreateFile(Path.Combine("folder", "wanted.txt"), 20);
        temp.CreateFile(Path.Combine("folder", "other.txt"), 80);
        temp.CreateFile("else.txt", 100);
        var index = await FileIndex.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var p = IndexProjectionService.Build(index, new(index.Root.FullPath), NodeSortMode.SizeDescending,
            GroupingMode.None, GroupingScope.Local, new HashSet<string>(), "wanted");
        var row = Assert.Single(p.Rows);
        Assert.Equal(200, row.CatalogueBytes);
        Assert.Equal(100, row.ParentBytes);
        Assert.Equal(10, row.CataloguePercent);
        Assert.Equal(20, row.ParentPercent);
        Assert.Equal(index.VolumeCapacity, row.VolumeBytes);
    }
}
