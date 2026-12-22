using SpaceTree.Core.Models;

namespace SpaceTree.Core.Scanning;

/// <summary>Ограниченные по размеру коллекции «недавних» и «крупнейших» объектов.</summary>
internal sealed class TrackedFileCollector
{
    private readonly int _capacity;
    private readonly DateTime _recentCutoff;
    private readonly long _minSize;
    private readonly PriorityQueue<FileNode, DateTime> _recent = new();
    private readonly PriorityQueue<FileNode, long> _largest = new();
    private readonly PriorityQueue<DirectoryNode, DateTime> _recentDirectories = new();

    public TrackedFileCollector(ScanOptions options, DateTime now)
    {
        _capacity = Math.Max(1, options.MaxTrackedFiles);
        _recentCutoff = now.AddDays(-Math.Max(0, options.RecentFileDays));
        _minSize = Math.Max(0, options.RecentFileMinSizeBytes);
    }

    public void Add(FileNode file)
    {
        if (file.LastActivity >= _recentCutoff && file.Size >= _minSize)
        {
            _recent.Enqueue(file, file.LastActivity);
            if (_recent.Count > _capacity)
            {
                _recent.Dequeue();
            }
        }

        _largest.Enqueue(file, file.Size);
        if (_largest.Count > _capacity)
        {
            _largest.Dequeue();
        }
    }

    public void AddDirectory(DirectoryNode directory)
    {
        if (directory.LastActivity < _recentCutoff || directory.Size < _minSize)
        {
            return;
        }

        _recentDirectories.Enqueue(directory, directory.LastActivity);
        if (_recentDirectories.Count > _capacity)
        {
            _recentDirectories.Dequeue();
        }
    }

    public IReadOnlyList<FileNode> RecentFiles => _recent.UnorderedItems
        .Select(item => item.Element)
        .OrderByDescending(file => file.LastActivity)
        .ToArray();

    public IReadOnlyList<DirectoryNode> RecentDirectories => _recentDirectories.UnorderedItems
        .Select(item => item.Element)
        .OrderByDescending(directory => directory.LastActivity)
        .ToArray();

    public IReadOnlyList<FileNode> LargestFiles => _largest.UnorderedItems
        .Select(item => item.Element)
        .OrderByDescending(file => file.Size)
        .ToArray();
}
