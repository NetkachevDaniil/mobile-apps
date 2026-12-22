using SpaceTree.Core.Analysis;
using SpaceTree.Core.Models;

namespace SpaceTree.Core.Sorting;

/// <summary>Сортировка узлов дерева по размеру, имени, дате или типу.</summary>
public static class NodeSorter
{
    public static IReadOnlyList<FileSystemNode> Sort(IEnumerable<FileSystemNode> nodes, NodeSortMode mode)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        return mode switch
        {
            NodeSortMode.SizeAscending => nodes
                .OrderBy(node => node.Size)
                .ThenBy(node => node.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray(),
            NodeSortMode.NameAscending => nodes
                .OrderBy(node => node.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenByDescending(node => node.Size)
                .ToArray(),
            NodeSortMode.NameDescending => nodes
                .OrderByDescending(node => node.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenByDescending(node => node.Size)
                .ToArray(),
            NodeSortMode.DateNewest => nodes
                .OrderByDescending(node => node.LastWriteTime)
                .ThenByDescending(node => node.Size)
                .ToArray(),
            NodeSortMode.DateOldest => nodes
                .OrderBy(node => node.LastWriteTime)
                .ThenByDescending(node => node.Size)
                .ToArray(),
            NodeSortMode.Type => nodes
                .OrderBy(node => GetTypeLabel(node), StringComparer.CurrentCultureIgnoreCase)
                .ThenByDescending(node => node.Size)
                .ToArray(),
            _ => nodes
                .OrderByDescending(node => node.Size)
                .ThenBy(node => node.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray()
        };
    }

    public static int Compare(FileSystemNode left, FileSystemNode right, NodeSortMode mode)
    {
        if (ReferenceEquals(left, right)) return 0;
        var sorted = Sort([left, right], mode);
        var reversed = Sort([right, left], mode);
        if (!ReferenceEquals(sorted[0], reversed[0])) return 0;
        return ReferenceEquals(sorted[0], left) ? -1 : 1;
    }

    private static string GetTypeLabel(FileSystemNode node) =>
        node is FileNode file
            ? FileTypeClassifier.GetCategory(file.Extension)
            : FileTypeClassifier.Folders;
}
