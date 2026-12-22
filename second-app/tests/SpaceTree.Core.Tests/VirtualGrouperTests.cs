using SpaceTree.Core.Grouping;
using SpaceTree.Core.Models;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class VirtualGrouperTests
{
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0);

    [Fact]
    public void GroupByDate_CreatesExclusiveBuckets()
    {
        var directory = CreateDirectory(
            FileOf("today.txt", 10, Now),
            FileOf("yesterday.txt", 20, Now.AddDays(-1)),
            FileOf("week.txt", 30, Now.AddDays(-3)),
            FileOf("month.txt", 40, Now.AddDays(-20)),
            FileOf("year.txt", 50, Now.AddMonths(-6)),
            FileOf("earlier.txt", 60, Now.AddYears(-3)));

        var groups = VirtualGrouper.Group(directory, GroupingMode.ByDate, Now);

        Assert.Equal(6, groups.Count);
        Assert.Equal(["Сегодня", "Вчера", "За последние 7 дней", "За последний месяц", "За последний год", "Ранее"],
            groups.Select(group => group.Name));
        Assert.All(groups, group => Assert.Single(group.Children));
        Assert.Equal(210, groups.Sum(group => group.Size));
    }

    [Fact]
    public void GroupByType_UsesFileCategoriesAndKeepsOriginalParents()
    {
        var video = FileOf("movie.mp4", 100, Now);
        var image = FileOf("photo.jpg", 50, Now);
        var code = FileOf("main.cs", 25, Now);
        var folder = new DirectoryNode("inner", "C:\\root\\inner", 10, Now);
        var directory = CreateDirectory(video, image, code, folder);

        var groups = VirtualGrouper.Group(directory, GroupingMode.ByType, Now);

        Assert.Contains(groups, group => group.Name == "Видео" && group.Children.Contains(video));
        Assert.Contains(groups, group => group.Name == "Изображения" && group.Children.Contains(image));
        Assert.Contains(groups, group => group.Name == "Код" && group.Children.Contains(code));
        Assert.Contains(groups, group => group.Name == "Папки" && group.Children.Contains(folder));
        Assert.Same(directory, video.ParentDirectory);
    }

    [Fact]
    public void GroupBySize_DoesNotDuplicateMembersAcrossBuckets()
    {
        var huge = FileOf("huge.bin", 2L * 1024 * 1024 * 1024, Now);
        var large = FileOf("large.bin", 200L * 1024 * 1024, Now);
        var medium = FileOf("medium.bin", 50L * 1024 * 1024, Now);
        var small = FileOf("small.bin", 5L * 1024 * 1024, Now);
        var tiny = FileOf("tiny.bin", 512 * 1024, Now);
        var directory = CreateDirectory(huge, large, medium, small, tiny);

        var groups = VirtualGrouper.Group(directory, GroupingMode.BySize, Now);
        var allMembers = groups.SelectMany(group => group.Children).ToArray();

        Assert.Equal(5, groups.Count);
        Assert.Equal(5, allMembers.Length);
        Assert.Equal(allMembers.Length, allMembers.Distinct().Count());
        Assert.Equal(directory.Size, groups.Sum(group => group.Size));
    }

    [Fact]
    public void Group_None_ReturnsEmpty()
    {
        var directory = CreateDirectory(FileOf("a.txt", 1, Now));
        Assert.Empty(VirtualGrouper.Group(directory, GroupingMode.None, Now));
    }

    private static DirectoryNode CreateDirectory(params FileSystemNode[] children)
    {
        var directory = new DirectoryNode("root", "C:\\root", 0, Now);
        directory.LoadChildren(children, children.Sum(child => child.Size), Now);
        return directory;
    }

    private static FileNode FileOf(string name, long size, DateTime date) =>
        new(name, "C:\\root\\" + name, size, date);
}
