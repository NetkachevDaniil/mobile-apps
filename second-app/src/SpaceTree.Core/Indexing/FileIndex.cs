using SpaceTree.Core.Models;
using SpaceTree.Core.Scanning;
using SpaceTree.Core.Analysis;

namespace SpaceTree.Core.Indexing;

/// <summary>Единый индекс просканированной области. Изменения сериализуются вызывающей стороной.</summary>
public sealed class FileIndex
{
    private readonly Dictionary<string, DirectoryNode> _directories = new(PathComparer);
    // В небольших каталогах поиск по имени дешевле отдельного хэш-индекса.
    private readonly Dictionary<DirectoryNode, Dictionary<string, FileSystemNode>> _wide = new();
    private readonly Dictionary<string, FileSystemNode> _special = new(PathComparer);
    private int _count;
    private const int WideLimit = 32;
    public static StringComparer PathComparer { get; } =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public FileIndex(FileSystemNode root, DateTime scannedAt, long errorCount = 0, IReadOnlyList<ScanError>? errors = null)
    {
        Root = root;
        ScannedAt = scannedAt;
        ErrorCount = errorCount;
        Errors = errors?.Take(200).ToList() ?? [];
        AddNodes(root);
        RefreshVolume();
    }

    public FileSystemNode Root { get; }
    public DateTime ScannedAt { get; private set; }
    public long ErrorCount { get; private set; }
    public List<ScanError> Errors { get; }
    public int Count => _count;
    public long VolumeCapacity { get; private set; }
    public long VolumeUsed { get; private set; }
    public long Revision { get; private set; }
    public bool IsStale { get; private set; }
    public IEnumerable<FileSystemNode> Nodes => Walk(Root);

    public static async Task<FileIndex> ScanAsync(string path, ScanOptions options,
        IProgress<ScanProgress>? progress = null, CancellationToken token = default)
    {
        var summary = await new DiskScanner().ScanAsync(path, options with { MaxDepth = int.MaxValue, TrackRecentAndLargest = false }, progress, token)
            .ConfigureAwait(false);
        if (summary.WasCancelled) throw new OperationCanceledException(token);
        return new FileIndex(summary.Root, summary.FinishedAt, summary.ErrorCount, summary.Errors);
    }

    public FileSystemNode? Find(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (PathComparer.Equals(path, Root.FullPath)) return Root;
        if (_directories.TryGetValue(path, out var directory)) return directory;
        if (_special.TryGetValue(path, out var special)) return special;
        var parentPath = Path.GetDirectoryName(path.AsSpan());
        if (!_directories.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(parentPath, out var parent)) return null;
        var name = Path.GetFileName(path.AsSpan());
        if (_wide.TryGetValue(parent, out var lookup))
            return lookup.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var item) ? item : null;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        foreach (var child in parent.Children)
            if (child.Name.AsSpan().Equals(name, comparison)) return child;
        return null;
    }

    public bool Contains(string path) => Find(path) is not null;

    public void MarkStale() => IsStale = true;
    public void MarkUpdated() { IsStale = false; ScannedAt = DateTime.Now; RefreshVolume(); }

    private void AddNodes(FileSystemNode root)
    {
        var directories = new List<DirectoryNode>();
        foreach (var node in Walk(root))
        {
            _count++;
            if (node is DirectoryNode directory)
            {
                _directories.Add(directory.FullPath, directory);
                directories.Add(directory);
                RebuildLookup(directory);
            }
            else if (!ReferenceEquals(node, Root) && !node.CompactFilePath())
                _special.Add(node.FullPath, node);
        }
        for (var i = directories.Count - 1; i >= 0; i--) directories[i].RecalculateCounts();
    }

    private void RebuildLookup(DirectoryNode parent)
    {
        if (parent.ChildCount <= WideLimit) { _wide.Remove(parent); return; }
        var lookup = new Dictionary<string, FileSystemNode>(parent.ChildCount, PathComparer);
        foreach (var child in parent.Children) lookup.Add(child.Name, child);
        _wide[parent] = lookup;
    }

    public static IEnumerable<FileSystemNode> Walk(FileSystemNode root)
    {
        var stack = new Stack<FileSystemNode>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            yield return node;
            for (var i = node.Children.Count - 1; i >= 0; i--) stack.Push(node.Children[i]);
        }
    }

    public void RefreshVolume()
    {
        try
        {
            var volume = new DriveInfo(Path.GetPathRoot(Root.FullPath)!);
            if (volume.IsReady)
            {
                VolumeCapacity = volume.TotalSize;
                VolumeUsed = Math.Max(0, volume.TotalSize - volume.TotalFreeSpace);
                if (Root is DriveNode drive)
                {
                    drive.TotalSize = VolumeCapacity;
                    drive.FreeSpace = volume.TotalFreeSpace;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
    }

    private static void UpdateActivity(DirectoryNode? parent)
    {
        while (parent is not null)
        {
            parent.RecalculateCounts();
            parent.LastActivity = parent.Children.Select(n => n.LastActivity)
                .DefaultIfEmpty(parent.LastWriteTime).Max();
            parent = parent.ParentDirectory;
        }
    }

    public bool Remove(string path)
    {
        if (Find(path) is not { ParentDirectory: not null } node) return false;
        var parent = node.ParentDirectory;
        foreach (var child in Walk(node))
        {
            _count--;
            if (child is DirectoryNode directory) { _directories.Remove(directory.FullPath); _wide.Remove(directory); }
            else if (_special.Count > 0) _special.Remove(child.FullPath);
        }
        node.DetachFromParent();
        RebuildLookup(parent);
        UpdateActivity(parent);
        Revision++;
        return true;
    }

    /// <summary>Заменяет или добавляет только указанный объект и обновляет суммы предков.</summary>
    public async Task RefreshEntryAsync(string path, ScanOptions options, CancellationToken token = default)
    {
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var parentPath = Path.GetDirectoryName(path);
        if (Find(parentPath) is not DirectoryNode parent) return;
        var old = Find(path);
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            Remove(path);
            return;
        }
        var attributes = File.GetAttributes(path);
        var excluded = attributes.HasFlag(FileAttributes.ReparsePoint) ||
                       (!options.IncludeHidden && attributes.HasFlag(FileAttributes.Hidden)) ||
                       (!options.IncludeSystem && attributes.HasFlag(FileAttributes.System)) ||
                       (attributes.HasFlag(FileAttributes.Directory) && options.ExcludedDirectoryNames
                           .Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase));
        if (excluded) { Remove(path); return; }

        var scan = await new DiskScanner().ScanAsync(path, options with { MaxDepth = int.MaxValue, TrackRecentAndLargest = false },
            cancellationToken: token).ConfigureAwait(false);
        if (scan.WasCancelled) throw new OperationCanceledException(token);
        if (old is not null) Remove(path);
        var fresh = scan.Root;
        parent.AddChild(fresh);
        parent.AddToSize(fresh.Size);
        AddNodes(fresh);
        RebuildLookup(parent);
        UpdateActivity(parent);
        ErrorCount += scan.ErrorCount;
        if (Errors.Count < 200) Errors.AddRange(scan.Errors.Take(200 - Errors.Count));
        Revision++;
    }

    /// <summary>Сохраняет индекс при переименовании/перемещении уже проиндексированного поддерева.</summary>
    public bool Relocate(string source, string destination)
    {
        if (Find(source) is not { ParentDirectory: not null } node ||
            Find(Path.GetDirectoryName(destination)) is not DirectoryNode targetParent)
            return false;
        if (Find(destination) is { } existing && !ReferenceEquals(existing, node)) return false;
        var originalParent = node.ParentDirectory;
        // Не позволяем перемещать каталог в собственное поддерево.
        if (targetParent.SelfAndAncestors().Any(n => ReferenceEquals(n, node))) return false;
        var movedDirectories = Walk(node).OfType<DirectoryNode>()
            .Select(d => (Node: d, Old: d.FullPath)).ToArray();
        var movedSpecial = _special.Values.Where(n => n.SelfAndAncestors().Any(a => ReferenceEquals(a, node)))
            .Select(n => (Node: n, Old: n.FullPath)).ToArray();
        foreach (var d in movedDirectories) _directories.Remove(d.Old);
        foreach (var f in movedSpecial) _special.Remove(f.Old);
        node.DetachFromParent();
        foreach (var d in movedDirectories)
        {
            var relative = Path.GetRelativePath(source, d.Old);
            d.Node.FullPath = relative == "." ? destination : Path.Combine(destination, relative);
            _directories.Add(d.Node.FullPath, d.Node);
        }
        foreach (var f in movedSpecial)
        {
            var relative = Path.GetRelativePath(source, f.Old);
            f.Node.FullPath = relative == "." ? destination : Path.Combine(destination, relative);
            _special.Add(f.Node.FullPath, f.Node);
        }
        node.Name = Path.GetFileName(destination);
        if (!node.IsDirectory) node.FullPath = destination;
        targetParent.AddChild(node);
        targetParent.AddToSize(node.Size);
        if (!node.IsDirectory && node.CompactFilePath()) _special.Remove(destination);
        RebuildLookup(originalParent);
        if (!ReferenceEquals(originalParent, targetParent)) RebuildLookup(targetParent);
        UpdateActivity(originalParent);
        UpdateActivity(targetParent);
        Revision++;
        return true;
    }
}
