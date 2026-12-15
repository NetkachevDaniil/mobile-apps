using SpaceTree.Core.Grouping;
using SpaceTree.Core.Models;
using SpaceTree.Core.Reporting;
using SpaceTree.Core.Sorting;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class TreePrinterTests
{
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0);

    [Fact]
    public void Print_ContainsNamesSizesAndChildren()
    {
        var root = new DirectoryNode("root", "C:\\root", 0, Now);
        var file = new FileNode("video.mp4", "C:\\root\\video.mp4", 1024 * 1024, Now);
        var sub = new DirectoryNode("sub", "C:\\root\\sub", 0, Now);
        sub.LoadChildren([new FileNode("doc.pdf", "C:\\root\\sub\\doc.pdf", 2048, Now)], 2048, Now);
        root.LoadChildren([file, sub], 1024 * 1024 + 2048, Now);

        var text = TreePrinter.Print(root, new TreePrinterOptions
        {
            SortMode = NodeSortMode.SizeDescending,
            MaxChildren = 10
        });

        Assert.Contains("root", text);
        Assert.Contains("video.mp4", text);
        Assert.Contains("sub", text);
        Assert.Contains("doc.pdf", text);
        Assert.Contains("МБ", text);
    }

    [Fact]
    public void Print_WithGrouping_ShowsVirtualGroups()
    {
        var root = new DirectoryNode("root", "C:\\root", 0, Now);
        root.LoadChildren(
        [
            new FileNode("a.jpg", "C:\\root\\a.jpg", 10, Now),
            new FileNode("b.mp4", "C:\\root\\b.mp4", 20, Now)
        ],
        30,
        Now);

        var text = TreePrinter.Print(root, new TreePrinterOptions
        {
            GroupingMode = GroupingMode.ByType
        });

        Assert.Contains("Изображения", text);
        Assert.Contains("Видео", text);
    }

    [Fact]
    public void Print_FileRoot_ReturnsSingleLine()
    {
        var file = new FileNode("single.txt", "C:\\single.txt", 42, Now);
        var text = TreePrinter.Print(file);

        Assert.Contains("single.txt", text);
        Assert.Single(text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }
}
