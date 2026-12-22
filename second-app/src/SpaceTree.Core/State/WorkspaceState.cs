using SpaceTree.Core.Grouping;
using SpaceTree.Core.Models;
using SpaceTree.Core.Settings;
using SpaceTree.Core.Sorting;

namespace SpaceTree.Core.State;

/// <summary>Полный снимок рабочего состояния: дерево, настройки, выбранный и раскрытые узлы.</summary>
public sealed class WorkspaceState
{
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; set; } = CurrentFormatVersion;

    public DateTime SavedAt { get; set; } = DateTime.Now;

    public string RootPath { get; set; } = string.Empty;

    public NodeState? Root { get; set; }

    public AppSettings Settings { get; set; } = new();

    public NodeSortMode SortMode { get; set; } = NodeSortMode.SizeDescending;

    public GroupingMode GroupingMode { get; set; } = GroupingMode.None;

    public int ScanDepth { get; set; } = 2;

    public string? SelectedPath { get; set; }

    public List<string> ExpandedPaths { get; set; } = [];
}

/// <summary>Сериализуемое представление узла дерева.</summary>
public sealed class NodeState
{
    public string Name { get; set; } = string.Empty;

    public string FullPath { get; set; } = string.Empty;

    public NodeKind Kind { get; set; }

    public long Size { get; set; }

    public DateTime LastWriteTime { get; set; }

    public DateTime LastActivity { get; set; }
    public DateTime CreationTime { get; set; }

    public bool IsLoaded { get; set; } = true;

    public long TotalSize { get; set; }

    public long FreeSpace { get; set; }

    public string? Label { get; set; }

    public DriveType DriveType { get; set; } = DriveType.Fixed;

    public List<NodeState> Children { get; set; } = [];
}
