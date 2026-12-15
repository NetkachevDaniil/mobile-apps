using System.Text;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Models;
using SpaceTree.Core.Sorting;

namespace SpaceTree.Core.Reporting;

public sealed class TreePrinterOptions
{
    public int MaxChildren { get; init; } = 50;

    public NodeSortMode SortMode { get; init; } = NodeSortMode.SizeDescending;

    public GroupingMode GroupingMode { get; init; } = GroupingMode.None;

    public bool ShowPercent { get; init; } = true;

    public bool ShowLegend { get; init; } = true;
}

/// <summary>Текстовое представление дерева с размерами и процентами (используется в CLI).</summary>
public static class TreePrinter
{
    public static string Print(FileSystemNode root, TreePrinterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        options ??= new TreePrinterOptions();

        var builder = new StringBuilder();
        var total = Math.Max(1, root.Size);
        builder.AppendLine(FormatLine(root, total, options, isRoot: true));

        if (root is not DirectoryNode directory)
        {
            return builder.ToString();
        }

        if (options.GroupingMode != GroupingMode.None)
        {
            var groups = VirtualGrouper.Group(directory, options.GroupingMode);
            if (groups.Count > 0)
            {
                PrintChildren(builder, groups, total, prefix: string.Empty, options);
                return builder.ToString();
            }
        }

        var children = NodeSorter.Sort(directory.Children, options.SortMode);
        PrintChildren(builder, children, total, prefix: string.Empty, options);
        return builder.ToString();
    }

    private static void PrintChildren(
        StringBuilder builder,
        IReadOnlyList<FileSystemNode> children,
        long total,
        string prefix,
        TreePrinterOptions options)
    {
        var limit = options.MaxChildren <= 0 ? children.Count : Math.Min(children.Count, options.MaxChildren);

        for (var index = 0; index < limit; index++)
        {
            var child = children[index];
            var isLast = index == limit - 1 && children.Count <= limit;
            var connector = isLast ? "└── " : "├── ";
            builder.Append(prefix)
                .Append(connector)
                .AppendLine(FormatLine(child, total, options, isRoot: false));

            if (child is DirectoryNode { IsLoaded: true, Children.Count: > 0 } directory)
            {
                var childPrefix = prefix + (isLast ? "    " : "│   ");
                var childNodes = NodeSorter.Sort(directory.Children, options.SortMode);
                PrintChildren(builder, childNodes, total, childPrefix, options);
            }
        }

        if (limit < children.Count)
        {
            builder.Append(prefix)
                .Append("└── … ещё ")
                .Append(children.Count - limit)
                .AppendLine(" объектов");
        }
    }

    private static string FormatLine(
        FileSystemNode node,
        long total,
        TreePrinterOptions options,
        bool isRoot)
    {
        var icon = node.Kind switch
        {
            NodeKind.Drive => "▣",
            NodeKind.Directory => "📁",
            NodeKind.VirtualGroup => "◆",
            _ => "📄"
        };

        var name = isRoot && node is DriveNode drive
            ? $"{drive.DisplayName} ({drive.FullPath})"
            : node.Name;

        var size = SizeFormatter.Format(node.Size);
        var percent = options.ShowPercent
            ? $" ({node.Size * 100d / total:0.#}%)"
            : string.Empty;

        return $"{icon} {name}  —  {size}{percent}";
    }
}
