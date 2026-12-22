using SpaceTree.Core.Management;
using SpaceTree.Core.Models;
using SpaceTree.Core.Scanning;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class DeletionAndSafetyTests
{
    [Fact]
    public async Task DeletePermanently_RemovesFileAndUpdatesParentSizes()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("keep.bin", 100);
        var path = temp.CreateFile("delete.bin", 300);

        var scanner = new DiskScanner();
        var summary = await scanner.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var file = summary.Root.Children.Single(node => node.Name == "delete.bin");
        var parentSizeBefore = summary.Root.Size;

        var service = new FileDeletionService();
        var result = service.Delete(file, DeletionMode.Permanent);

        Assert.True(result.Success, result.Error);
        Assert.False(File.Exists(path));
        Assert.Equal(parentSizeBefore - 300, summary.Root.Size);
        Assert.DoesNotContain(summary.Root.Children, node => node.Name == "delete.bin");
    }

    [Fact]
    public void Delete_DriveRoot_IsRejected()
    {
        var root = Path.GetPathRoot(Environment.CurrentDirectory)!;
        var node = new DirectoryNode(root, root, 0, DateTime.Now);
        var service = new FileDeletionService();

        var result = service.Delete(node, DeletionMode.Permanent);

        Assert.False(result.Success);
        Assert.Contains("корень", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Delete_VirtualGroup_IsRejected()
    {
        var group = new VirtualGroupNode("today", "Сегодня", SpaceTree.Core.Grouping.GroupingMode.ByDate, "☀");
        var service = new FileDeletionService();

        var result = service.Delete(group, DeletionMode.Permanent);

        Assert.False(result.Success);
        Assert.Contains("Виртуальн", result.Error);
    }

    [Fact]
    public void PathSafety_RecognizesRootsAndCriticalFolders()
    {
        var root = Path.GetPathRoot(Environment.CurrentDirectory)!;
        Assert.True(PathSafety.IsDriveRoot(root));
        Assert.True(PathSafety.IsCriticalSystemPath(root));

        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrWhiteSpace(windows))
        {
            Assert.True(PathSafety.IsCriticalSystemPath(windows));
        }
    }

    [Fact]
    public void PathSafety_AllowsRegularTempFile()
    {
        using var temp = new TempDirectory();
        var file = temp.CreateFile("safe.txt", 1);

        PathSafety.EnsureSafeToDelete(file);
        Assert.True(PathSafety.IsInside(file, temp.RootPath));
    }
}
