using System.Collections.Concurrent;

namespace SpaceTree.Core.Indexing;

/// <summary>Собирает ограниченный набор изменившихся путей. При переполнении требует повторного сканирования.</summary>
public sealed class IndexChangeTracker : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly ConcurrentDictionary<string, long> _paths = new(FileIndex.PathComparer);
    private int _overflow;
    private long _sequence;
    public IndexChangeTracker(string root)
    {
        _watcher = new FileSystemWatcher(root)
        {
            IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                NotifyFilters.Size | NotifyFilters.LastWrite, InternalBufferSize = 32 * 1024
        };
        _watcher.Created += (_, e) => Record(e.FullPath);
        _watcher.Changed += (_, e) => Record(e.FullPath);
        _watcher.Deleted += (_, e) => Record(e.FullPath);
        _watcher.Renamed += (_, e) => { Record(e.OldFullPath); Record(e.FullPath); };
        _watcher.Error += (_, _) => Interlocked.Exchange(ref _overflow, 1);
        _watcher.EnableRaisingEvents = true;
    }
    private void Record(string path)
    {
        if (_paths.Count > 4096) { Interlocked.Exchange(ref _overflow, 1); return; }
        _paths[path] = Interlocked.Increment(ref _sequence);
    }
    public bool RequiresFullScan => Volatile.Read(ref _overflow) != 0;
    public bool HasChanges => RequiresFullScan || !_paths.IsEmpty;
    public string[] Drain()
    {
        var entries = _paths.ToArray();
        foreach (var entry in entries) ((ICollection<KeyValuePair<string, long>>)_paths).Remove(entry);
        return entries.Select(e => e.Key).ToArray();
    }
    public void Dispose() => _watcher.Dispose();
}
