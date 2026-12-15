using SpaceTree.Core.Analysis;
using SpaceTree.Core.Models;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class FileTypeAndRecentFilesTests
{
    [Theory]
    [InlineData("photo.JPG", FileTypeClassifier.Images)]
    [InlineData("movie.mkv", FileTypeClassifier.Video)]
    [InlineData("song.flac", FileTypeClassifier.Audio)]
    [InlineData("report.pdf", FileTypeClassifier.Documents)]
    [InlineData("archive.7z", FileTypeClassifier.Archives)]
    [InlineData("main.cs", FileTypeClassifier.Code)]
    [InlineData("setup.exe", FileTypeClassifier.Programs)]
    [InlineData("unknown.xyz", FileTypeClassifier.Other)]
    public void GetCategory_RecognizesExtensions(string name, string expected)
    {
        Assert.Equal(expected, FileTypeClassifier.GetCategoryForFile(name));
    }

    [Fact]
    public void Collect_FiltersByDateAndSize()
    {
        var now = new DateTime(2026, 5, 1, 12, 0, 0);
        var root = new DirectoryNode("root", "C:\\root", 0, now);
        var recentBig = new FileNode("recent-big.bin", "C:\\root\\recent-big.bin", 1000, now.AddDays(-1));
        var recentSmall = new FileNode("recent-small.bin", "C:\\root\\recent-small.bin", 10, now.AddDays(-2));
        var oldBig = new FileNode("old-big.bin", "C:\\root\\old-big.bin", 1000, now.AddDays(-40));
        root.LoadChildren([recentBig, recentSmall, oldBig], 2010, now);

        var result = RecentFilesService.Collect(root, days: 30, minSizeBytes: 100, maxCount: 10, now: now);

        Assert.Single(result);
        Assert.Same(recentBig, result[0]);
    }
}
