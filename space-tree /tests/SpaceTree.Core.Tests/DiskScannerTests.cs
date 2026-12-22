using SpaceTree.Core.Scanning;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class DiskScannerTests
{
    [Fact]
    public async Task ScanAsync_ComputesDirectorySizesBottomUp()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("a.bin", 100);
        temp.CreateFile("b.bin", 200);
        temp.CreateFile(Path.Combine("sub", "c.bin"), 300);
        temp.CreateFile(Path.Combine("sub", "nested", "d.bin"), 400);

        var scanner = new DiskScanner();
        var summary = await scanner.ScanAsync(temp.RootPath, ScanOptions.Deep);

        Assert.False(summary.WasCancelled);
        Assert.Equal(4, summary.FileCount);
        Assert.Equal(1000, summary.TotalBytes);
        Assert.Equal(1000, summary.Root.Size);
        Assert.Equal(6, summary.Root.Descendants().Count());

        var sub = Assert.Single(summary.Root.Children.OfType<SpaceTree.Core.Models.DirectoryNode>());
        Assert.Equal(700, sub.Size);
        Assert.Equal(2, sub.Children.Count);
        Assert.True(sub.IsLoaded);
    }

    [Fact]
    public async Task ScanAsync_DepthLimit_KeepsFolderSizesButNotChildren()
    {
        using var temp = new TempDirectory();
        temp.CreateFile(Path.Combine("sub", "nested", "file.bin"), 512);

        var scanner = new DiskScanner();
        var summary = await scanner.ScanAsync(
            temp.RootPath,
            ScanOptions.Quick.ForDepth(1));

        var root = Assert.IsType<SpaceTree.Core.Models.DirectoryNode>(summary.Root);
        var sub = Assert.Single(root.Children.OfType<SpaceTree.Core.Models.DirectoryNode>());
        Assert.Equal(512, sub.Size);
        Assert.False(sub.IsLoaded);
        Assert.Empty(sub.Children);
    }

    [Fact]
    public async Task LoadChildrenAsync_LoadsSubtreeOnDemand()
    {
        using var temp = new TempDirectory();
        temp.CreateFile(Path.Combine("sub", "nested", "file.bin"), 700);
        temp.CreateFile(Path.Combine("sub", "other.bin"), 300);

        var scanner = new DiskScanner();
        var summary = await scanner.ScanAsync(temp.RootPath, ScanOptions.Quick.ForDepth(1));
        var root = Assert.IsType<SpaceTree.Core.Models.DirectoryNode>(summary.Root);
        var sub = Assert.Single(root.Children.OfType<SpaceTree.Core.Models.DirectoryNode>());

        await scanner.LoadChildrenAsync(sub, ScanOptions.Quick);

        Assert.True(sub.IsLoaded);
        Assert.Equal(1000, sub.Size);
        Assert.Equal(2, sub.Children.Count);
        Assert.Contains(sub.Children, node => node.Name == "other.bin" && node.Size == 300);
    }

    [Fact]
    public async Task ScanAsync_ReportsProgressAndTracksLargeFiles()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("big.bin", 200);
        temp.CreateFile("small.bin", 10);

        var progressEvents = 0;
        var scanner = new DiskScanner();
        scanner.ProgressChanged += (_, _) => Interlocked.Increment(ref progressEvents);

        var summary = await scanner.ScanAsync(
            temp.RootPath,
            ScanOptions.Deep with
            {
                ProgressIntervalMs = 0,
                RecentFileMinSizeBytes = 100,
                RecentFileDays = 10
            });

        Assert.True(progressEvents > 0);
        Assert.Contains(summary.RecentFiles, file => file.Name == "big.bin");
        Assert.DoesNotContain(summary.RecentFiles, file => file.Name == "small.bin");
        Assert.Equal("big.bin", summary.LargestFiles[0].Name);
    }

    [Fact]
    public async Task ScanAsync_AlreadyCancelled_ReturnsPartialSummary()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("file.bin", 10);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var scanner = new DiskScanner();
        var summary = await scanner.ScanAsync(temp.RootPath, ScanOptions.Deep, cancellationToken: cancellation.Token);

        Assert.True(summary.WasCancelled);
        Assert.Equal(0, summary.TotalBytes);
    }

    [Fact]
    public async Task ScanAsync_MissingDirectory_Throws()
    {
        var scanner = new DiskScanner();
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => scanner.ScanAsync(missing, ScanOptions.Quick));
    }

    [Fact]
    public async Task ScanAsync_HiddenFiles_RespectSettings()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var temp = new TempDirectory();
        var hidden = temp.CreateFile("hidden.bin", 100);
        File.SetAttributes(hidden, FileAttributes.Hidden);
        temp.CreateFile("visible.bin", 50);

        var scanner = new DiskScanner();
        var withoutHidden = await scanner.ScanAsync(temp.RootPath, ScanOptions.Deep);
        var withHidden = await scanner.ScanAsync(
            temp.RootPath,
            ScanOptions.Deep with { IncludeHidden = true, IncludeSystem = true });

        Assert.Equal(50, withoutHidden.TotalBytes);
        Assert.Equal(150, withHidden.TotalBytes);
    }
}
