using SpaceTree.Core.Models;
using SpaceTree.Core.Scanning;

namespace SpaceTree.Core.Analysis;

/// <summary>
/// Поиск недавно изменённых крупных объектов в просканированном дереве.
/// Крупными считаются файлы и папки, у которых свежая активность внутри
/// (LastActivity) и размер не меньше порога.
/// </summary>
public static class RecentFilesService
{
    public static IReadOnlyList<FileSystemNode> Collect(
        FileSystemNode root,
        int days = 30,
        long minSizeBytes = 0,
        int maxCount = 100,
        DateTime? now = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        var cutoff = (now ?? DateTime.Now).AddDays(-Math.Max(0, days));
        var threshold = Math.Max(0, minSizeBytes);

        var query = root is FileNode file
            ? new[] { (FileSystemNode)file }
            : root.Descendants().ToArray();

        return query
            .Where(item => item.LastActivity >= cutoff && item.Size >= threshold)
            .OrderByDescending(item => item.LastActivity)
            .ThenByDescending(item => item.Size)
            .Take(Math.Max(1, maxCount))
            .ToArray();
    }

    public static IReadOnlyList<FileSystemNode> CollectFromSummary(ScanSummary summary, int maxCount = 100)
    {
        ArgumentNullException.ThrowIfNull(summary);

        return summary.RecentFiles
            .Cast<FileSystemNode>()
            .Concat(summary.RecentDirectories)
            .OrderByDescending(item => item.LastActivity)
            .ThenByDescending(item => item.Size)
            .Take(Math.Max(1, maxCount))
            .ToArray();
    }
}
