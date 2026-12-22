using SpaceTree.Core.Indexing;
using SpaceTree.Core.Models;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.Analysis;
using SpaceTree.Core.Visualization;

namespace SpaceTree.Core.Navigation;

public enum GroupingScope { Local, Recursive }

public sealed record NavigationLocation(string Path, GroupingMode Mode = GroupingMode.None,
    GroupingScope Scope = GroupingScope.Local, string? GroupKey = null, VisualRemainder? Remainder = null)
{
    public bool IsGroup => GroupKey is not null || Remainder is not null;
}

/// <summary>Навигационная область из участников сектора/участка «Остальные».
/// Ссылки не изменяют физическое дерево и не требуют нового обхода диска.</summary>
public sealed class VisualRemainder
{
    private readonly FileIndex _index;
    private readonly long _revision;
    private readonly FileSystemNode[] _members;
    private readonly string _key = Guid.NewGuid().ToString("N");
    public NavigationLocation Parent { get; }

    public VisualRemainder(FileIndex index, NavigationLocation parent, IReadOnlyList<SpaceSlice> slices)
    {
        _index = index;
        _revision = index.Revision;
        Parent = parent;
        var seen = new HashSet<FileSystemNode>(ReferenceEqualityComparer.Instance);
        // Группы по типу/дате раскрываются до физических участников; реальные папки не разворачиваются.
        void Add(FileSystemNode node)
        {
            if (node.IsVirtual)
            {
                foreach (var child in node.Children) Add(child);
            }
            else seen.Add(node);
        }
        foreach (var slice in slices)
            if (slice.Node is { } node) Add(node);
        _members = seen.ToArray();
    }

    public VirtualGroupNode Resolve(FileIndex index)
    {
        var group = new VirtualGroupNode("remainder-" + _key, "Остальные", GroupingMode.None,
            "", "Объекты, объединённые в визуализации");
        if (ReferenceEquals(index, _index))
        {
            foreach (var member in _members)
                if (index.Revision == _revision || ReferenceEquals(index.Find(member.FullPath), member)) group.AddMember(member);
        }
        group.Complete();
        return group;
    }
}

public sealed class IndexNavigation
{
    private readonly Stack<NavigationLocation> _back = new();
    private readonly Stack<NavigationLocation> _forward = new();
    public IndexNavigation(string root) { Current = new(root); }
    public NavigationLocation Current { get; private set; }
    public bool HasBack => _back.Count > 0;
    public bool HasForward => _forward.Count > 0;

    public void Go(NavigationLocation next)
    {
        if (Current == next) return;
        _back.Push(Current);
        _forward.Clear();
        Current = next;
    }
    public void Back()
    {
        if (!_back.TryPop(out var previous)) return;
        _forward.Push(Current);
        Current = previous;
    }
    public void Forward()
    {
        if (!_forward.TryPop(out var next)) return;
        _back.Push(Current);
        Current = next;
    }
    public void Reset(string path) { _back.Clear(); _forward.Clear(); Current = new(path); }
}

public readonly record struct IndexRow(FileSystemNode Node, int Level, bool Expanded, bool CanExpand,
    double CataloguePercent, double DiskPercent, double DiskUsedPercent, double ParentPercent,
    long CatalogueBytes = 0, long VolumeBytes = 0, long VolumeUsedBytes = 0, long ParentBytes = 0);

public sealed record IndexProjection(FileSystemNode Root, IReadOnlyList<FileSystemNode> Items,
    IReadOnlyList<IndexRow> Rows, IReadOnlyList<FileSystemNode> ChartItems);

/// <summary>Строит единое представление для дерева и диаграмм без обращения к диску.</summary>
public static class IndexProjectionService
{
    public static IndexProjection Build(FileIndex index, NavigationLocation location, NodeSortMode sort,
        GroupingMode grouping, GroupingScope scope, IReadOnlySet<string> expanded, string? filter = null, CancellationToken token = default)
    {
        var cached = GetBase(index, location, sort, grouping, scope);
        var root = cached.Root;
        var items = cached.Items;
        var chartItems = items;
        if (!string.IsNullOrWhiteSpace(filter))
        {
            return SearchView(index, root, sort, filter, token);
        }
        var rows = new List<IndexRow>();
        void Append(IReadOnlyList<FileSystemNode> children, int level, long parentSize)
        {
            foreach (var node in children)
            {
                token.ThrowIfCancellationRequested();
                var denominator = parentSize;
                var canExpand = node.IsDirectory && node.Children.Count > 0;
                var open = canExpand && expanded.Contains(node.FullPath);
                rows.Add(new(node, level, open, canExpand, Ratio(node.Size, root.Size),
                    Ratio(node.Size, index.VolumeCapacity), Ratio(node.Size, index.VolumeUsed),
                    Ratio(node.Size, denominator), root.Size, index.VolumeCapacity, index.VolumeUsed, denominator));
                if (open) Append(NodeSorter.Sort(node.Children, sort), level + 1, node.Size);
            }
        }
        Append(items, 0, root.Size);
        return new(root, items, rows, chartItems);
    }

    /// <summary>Поиск в текущей области по имени, без построения диаграмм и виртуальных групп.</summary>
    public static IReadOnlyList<IndexRow> Search(FileIndex index, FileSystemNode root, NodeSortMode sort,
        string filter, CancellationToken token = default)
    {
        var pattern = new NodeSearchPattern(filter);
        var source = root.IsVirtual ? root.Children.SelectMany(FileIndex.Walk)
            : root.IsDirectory ? FileIndex.Walk(root).Skip(1) : FileIndex.Walk(root);
        var matches = new List<FileSystemNode>();
        foreach (var node in source)
        {
            token.ThrowIfCancellationRequested();
            if (pattern.IsActive && pattern.Matches(node)) matches.Add(node);
        }
        token.ThrowIfCancellationRequested();
        var sorted = NodeSorter.Sort(matches, sort);
        var rows = new IndexRow[sorted.Count];
        for (var i = 0; i < sorted.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var node = sorted[i];
            var parent = node.ParentDirectory?.Size ?? root.Size;
            rows[i] = new(node, 0, false, false, Ratio(node.Size, root.Size),
                Ratio(node.Size, index.VolumeCapacity), Ratio(node.Size, index.VolumeUsed),
                Ratio(node.Size, parent), root.Size, index.VolumeCapacity, index.VolumeUsed, parent);
        }
        return rows;
    }

    /// <summary>Плоские результаты для дерева; диаграммы учитывают только непересекающиеся
    /// области. Если найден каталог, его найденные потомки уже включены в его размер.</summary>
    public static IndexProjection SearchView(FileIndex index, FileSystemNode root,
        NodeSortMode sort, string filter, CancellationToken token = default)
    {
        var rows = Search(index, root, sort, filter, token);
        var items = new FileSystemNode[rows.Count];
        var matchingDirectories = new HashSet<FileSystemNode>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < rows.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var node = items[i] = rows[i].Node;
            if (node.IsDirectory) matchingDirectories.Add(node);
        }
        if (matchingDirectories.Count == 0) return new(root, items, rows, items);
        var chart = new List<FileSystemNode>(Math.Min(items.Length, 4096));
        foreach (var node in items)
        {
            token.ThrowIfCancellationRequested();
            var covered = false;
            for (var parent = node.ParentDirectory; parent is not null; parent = parent.ParentDirectory)
                if (matchingDirectories.Contains(parent)) { covered = true; break; }
            if (!covered) chart.Add(node);
        }
        return new(root, items, rows, chart);
    }

    private sealed record BaseKey(long Revision, NavigationLocation Location, NodeSortMode Sort,
        GroupingMode Grouping, GroupingScope Scope);
    private sealed record BaseView(FileSystemNode Root, IReadOnlyList<FileSystemNode> Items);
    private sealed class CacheState
    {
        public long Revision = -1;
        public List<(BaseKey Key, BaseView View)> Views { get; } = [];
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FileIndex, CacheState> Cache = new();
    private static BaseView GetBase(FileIndex index, NavigationLocation location, NodeSortMode sort,
        GroupingMode grouping, GroupingScope scope)
    {
        var state = Cache.GetValue(index, _ => new CacheState());
        var key = new BaseKey(index.Revision, location, sort, grouping, scope);
        lock (state)
        {
            if (state.Revision != index.Revision) { state.Views.Clear(); state.Revision = index.Revision; }
            var found = state.Views.FindIndex(v => v.Key == key);
            if (found >= 0)
            {
                var cached = state.Views[found]; state.Views.RemoveAt(found); state.Views.Add(cached);
                return cached.View;
            }
            var owner = index.Find(location.Path) ?? index.Root;
            FileSystemNode root = owner;
            IReadOnlyList<FileSystemNode> items = [];
            if (location.Remainder is { } remainder)
            {
                var remainderRoot = remainder.Resolve(index);
                root = remainderRoot;
                if (location.GroupKey is not null)
                {
                    var subgroup = VirtualGrouper.Group(remainderRoot, location.Mode,
                        recursive: location.Scope == GroupingScope.Recursive)
                        .FirstOrDefault(g => g.Key == location.GroupKey);
                    if (subgroup is not null) root = subgroup;
                }
                items = location.GroupKey is null && grouping != GroupingMode.None
                    ? VirtualGrouper.Group(remainderRoot, grouping, recursive: scope == GroupingScope.Recursive)
                    : root.Children;
            }
            else if (owner is DirectoryNode directory)
            {
                if (location.IsGroup)
                {
                    var group = VirtualGrouper.Group(directory, location.Mode,
                        recursive: location.Scope == GroupingScope.Recursive)
                        .FirstOrDefault(g => g.Key == location.GroupKey);
                    if (group is not null) root = group;
                }
                if (root is VirtualGroupNode) items = root.Children;
                else if (grouping != GroupingMode.None)
                    items = VirtualGrouper.Group(directory, grouping, recursive: scope == GroupingScope.Recursive);
                else items = directory.Children;
            }
            else items = [owner];
            var result = new BaseView(root, NodeSorter.Sort(items, sort));
            var references = result.Items.Count + result.Items.OfType<VirtualGroupNode>().Sum(g => (long)g.ChildCount);
            // Крупные сквозные группы не удерживаются в дополнительном кэше.
            if (references <= 50000)
            {
                state.Views.Add((key, result));
                while (state.Views.Count > 3 || state.Views.Sum(v => v.View.Items.Count + v.View.Items.OfType<VirtualGroupNode>().Sum(g => (long)g.ChildCount)) > 50000)
                    state.Views.RemoveAt(0);
            }
            return result;
        }
    }

    public static double Ratio(long size, long total) => total <= 0 ? 0 : size * 100d / total;
}
