using SpaceTree.Core.Models;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Navigation;

namespace SpaceTree.Core.Analysis;

public enum AnalysisMode { LargestFiles, LargestFolders, RecentlyCreated, RecentlyModified, OldLargeFiles, Growth, ReviewTemporary }

public sealed record AnalysisEntry(FileSystemNode Node, long GrowthBytes = 0);

public static class SpaceAnalysis
{
    public static IReadOnlyList<AnalysisEntry> Query(FileIndex index, string scope, AnalysisMode mode,
        int days = 30, long minBytes = 100L * 1024 * 1024, IReadOnlyDictionary<string, long>? growth = null,
        int limit = 200, DateTime? now = null, string? pattern = null,
        IReadOnlyDictionary<FileSystemNode, long>? growthByNode = null, FileSystemNode? scopeRoot = null, CancellationToken token = default)
    {
        var root = scopeRoot ?? index.Find(scope) ?? index.Root;
        var cutoff = (now ?? DateTime.Now).AddDays(-Math.Clamp(days, 1, 3650));
        var all = root.IsDirectory ? FileIndex.Walk(root).Skip(1) : FileIndex.Walk(root);
        var matcher = new NodeSearchPattern(pattern);
        var queue = new PriorityQueue<AnalysisEntry, (long Primary, long Secondary)>();
        var capacity = Math.Clamp(limit, 1, 2000);
        foreach (var node in all)
        {
            token.ThrowIfCancellationRequested();
            if (node.Size < minBytes || !matcher.Matches(node)) continue;
            long delta = 0;
            (long Primary, long Secondary) priority;
            switch (mode)
            {
                case AnalysisMode.LargestFolders:
                    if (node is not DirectoryNode) continue;
                    priority = (node.Size, 0); break;
                case AnalysisMode.RecentlyCreated:
                    if (node is not FileNode || node.CreationTime < cutoff) continue;
                    priority = (node.CreationTime.Ticks, node.Size); break;
                case AnalysisMode.RecentlyModified:
                    if (node.LastActivity < cutoff) continue;
                    priority = (node.LastActivity.Ticks, node.Size); break;
                case AnalysisMode.OldLargeFiles:
                    if (node is not FileNode || node.LastWriteTime == DateTime.MinValue || node.LastWriteTime >= cutoff) continue;
                    priority = (node.Size, 0); break;
                case AnalysisMode.Growth:
                    delta = growthByNode?.GetValueOrDefault(node) ?? growth?.GetValueOrDefault(node.FullPath) ?? 0;
                    if (delta <= 0) continue;
                    priority = (delta, node.Size); break;
                case AnalysisMode.ReviewTemporary:
                    if (node is not FileNode file || !(file.Extension is "tmp" or "temp" or "log" or "bak" ||
                        node.Name.EndsWith(".cache", StringComparison.OrdinalIgnoreCase))) continue;
                    priority = (node.Size, 0); break;
                default:
                    if (node is not FileNode) continue;
                    priority = (node.Size, 0); break;
            }
            queue.Enqueue(new AnalysisEntry(node, delta), priority);
            if (queue.Count > capacity) queue.Dequeue();
        }
        var result = new List<AnalysisEntry>(queue.Count);
        while (queue.TryDequeue(out var entry, out _)) result.Add(entry);
        result.Reverse();
        return result;
    }

    public static Dictionary<FileSystemNode, long> CompareNodes(FileIndex previous, FileIndex current, CancellationToken token = default)
    {
        var changes = new Dictionary<FileSystemNode, long>();
        if (!FileIndex.PathComparer.Equals(previous.Root.FullPath, current.Root.FullPath)) return changes;
        foreach (var node in current.Nodes)
        {
            token.ThrowIfCancellationRequested();
            var delta = node.Size - (previous.Find(node.FullPath)?.Size ?? 0);
            if (delta > 0) changes[node] = delta;
        }
        return changes;
    }

    public static Dictionary<string, long> Compare(FileIndex previous, FileIndex current)
    {
        if (!FileIndex.PathComparer.Equals(previous.Root.FullPath, current.Root.FullPath))
            return new(FileIndex.PathComparer);
        var changes = new Dictionary<string, long>(FileIndex.PathComparer);
        foreach (var node in current.Nodes)
        {
            var delta = node.Size - (previous.Find(node.FullPath)?.Size ?? 0);
            if (delta > 0) changes[node.FullPath] = delta;
        }
        return changes;
    }
}
