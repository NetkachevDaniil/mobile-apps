using SpaceTree.Core.Analysis;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Models;
using SpaceTree.Core.Scanning;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class FileTimestampTests
{
    [Theory]
    [InlineData(-1L)]
    [InlineData(long.MaxValue)]
    public void InvalidWin32FileTimeYieldsUnknownInsteadOfAborting(long fileTime)
    {
        var unknown = FileTimestamp.Read(fileTime, static value => DateTime.FromFileTime(value));
        Assert.Equal(DateTime.MinValue, unknown);
    }

    [Fact]
    public void ValidTimestampAndUnexpectedExceptionsAreNotHidden()
    {
        var valid = DateTime.Now;
        Assert.Equal(valid, FileTimestamp.Read(valid, static d => d));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FileTimestamp.Read(0, static _ => throw new ArgumentOutOfRangeException("unrelatedArgument")));
    }

    [Fact]
    public void UnknownDateDoesNotMakeLargeFileOldOrRecentlyCreated()
    {
        var path = Path.GetFullPath("fake-root");
        var root = new DirectoryNode("fake-root", path, 0, DateTime.Now);
        var unknown = new FileNode("unknown.dat", Path.Combine(path, "unknown.dat"), 2_000_000_000, DateTime.MinValue);
        var old = new FileNode("old.dat", Path.Combine(path, "old.dat"), 1_000_000_000, DateTime.Now.AddYears(-2));
        root.LoadChildren([unknown, old], unknown.Size + old.Size, DateTime.Now);
        var index = new FileIndex(root, DateTime.Now);
        Assert.Equal(3_000_000_000L, index.Root.Size);
        var outdated = SpaceAnalysis.Query(index, path, AnalysisMode.OldLargeFiles, minBytes: 1);
        Assert.Same(old, Assert.Single(outdated).Node);
        Assert.Contains(SpaceAnalysis.Query(index, path, AnalysisMode.LargestFiles, minBytes: 1), e => ReferenceEquals(e.Node, unknown));
        var groups = VirtualGrouper.Group(root, GroupingMode.ByDate);
        var noDate = Assert.Single(groups, g => g.Key == "unknown");
        Assert.Same(unknown, Assert.Single(noDate.Children));
    }
}
