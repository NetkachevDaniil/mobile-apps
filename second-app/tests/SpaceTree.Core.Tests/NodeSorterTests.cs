using SpaceTree.Core.Models;
using SpaceTree.Core.Sorting;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class NodeSorterTests
{
    private static readonly DateTime Now = new(2026, 1, 1);

    [Fact]
    public void SortBySizeDescending_PutsLargestFirst()
    {
        var nodes = new FileSystemNode[]
        {
            new FileNode("small.txt", "C:\\small.txt", 10, Now),
            new FileNode("big.txt", "C:\\big.txt", 100, Now),
            new FileNode("medium.txt", "C:\\medium.txt", 50, Now)
        };

        var sorted = NodeSorter.Sort(nodes, NodeSortMode.SizeDescending);

        Assert.Equal(["big.txt", "medium.txt", "small.txt"], sorted.Select(node => node.Name));
    }

    [Fact]
    public void SortByNameAscending_UsesCultureAwareOrder()
    {
        var nodes = new FileSystemNode[]
        {
            new FileNode("яблоко.txt", "C:\\яблоко.txt", 1, Now),
            new FileNode("арбуз.txt", "C:\\арбуз.txt", 1, Now),
            new FileNode("банан.txt", "C:\\банан.txt", 1, Now)
        };

        var sorted = NodeSorter.Sort(nodes, NodeSortMode.NameAscending);

        Assert.Equal("арбуз.txt", sorted[0].Name);
        Assert.Equal("яблоко.txt", sorted[^1].Name);
    }

    [Fact]
    public void SortByDateNewest_UsesModificationTime()
    {
        var nodes = new FileSystemNode[]
        {
            new FileNode("old.txt", "C:\\old.txt", 1, Now.AddDays(-10)),
            new FileNode("new.txt", "C:\\new.txt", 1, Now),
            new FileNode("middle.txt", "C:\\middle.txt", 1, Now.AddDays(-5))
        };

        var sorted = NodeSorter.Sort(nodes, NodeSortMode.DateNewest);

        Assert.Equal(["new.txt", "middle.txt", "old.txt"], sorted.Select(node => node.Name));
    }
}
