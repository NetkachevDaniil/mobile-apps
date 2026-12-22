using SpaceTree.Core.Models;

namespace SpaceTree.Core.Scanning;

/// <summary>Итоги одного сканирования.</summary>
public sealed class ScanSummary
{
    public required FileSystemNode Root { get; init; }

    public DateTime StartedAt { get; init; }

    public DateTime FinishedAt { get; init; }

    public TimeSpan Duration => FinishedAt - StartedAt;

    public long FileCount { get; init; }

    public long DirectoryCount { get; init; }

    public long TotalBytes { get; init; }

    public long ErrorCount { get; init; }

    public bool WasCancelled { get; init; }

    public IReadOnlyList<ScanError> Errors { get; init; } = [];

    public IReadOnlyList<FileNode> RecentFiles { get; init; } = [];

    public IReadOnlyList<DirectoryNode> RecentDirectories { get; init; } = [];

    public IReadOnlyList<FileNode> LargestFiles { get; init; } = [];

    public string RootPath => Root.FullPath;

    public string ElapsedText => Duration.TotalSeconds < 1
        ? $"{Duration.TotalMilliseconds:0} мс"
        : $"{Duration.TotalSeconds:0.0} с";
}
