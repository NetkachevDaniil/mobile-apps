using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SpaceTree.Core.Models;

/// <summary>Каталог на диске. Может быть загружен полностью или только частично (ленивая загрузка).</summary>
public class DirectoryNode : FileSystemNode, INotifyPropertyChanged
{
    private bool _isLoaded;
    private long _fileCount;
    private long _folderCount;
    public override long FilesInSubtree => _fileCount;
    public override long FoldersInSubtree => _folderCount;

    internal void RecalculateCounts()
    {
        _fileCount = 0; _folderCount = 0;
        foreach (var child in Children)
        {
            _fileCount += child.FilesInSubtree;
            _folderCount += child.FoldersInSubtree + (child.Kind == NodeKind.Directory ? 1 : 0);
        }
    }

    public DirectoryNode(
        string name,
        string fullPath,
        long size,
        DateTime lastWriteTime,
        bool isLoaded = true)
        : base(NodeKind.Directory, name, fullPath, size, lastWriteTime)
    {
        _isLoaded = isLoaded;
    }

    protected DirectoryNode(
        NodeKind kind,
        string name,
        string fullPath,
        long size,
        DateTime lastWriteTime,
        bool isLoaded = true)
        : base(kind, name, fullPath, size, lastWriteTime)
    {
        _isLoaded = isLoaded;
    }

    /// <summary>
    /// true, если содержимое каталога уже построено. Для «незагруженных» узлов
    /// размер известен, а дети подгружаются при раскрытии в интерфейсе.
    /// </summary>
    public bool IsLoaded
    {
        get => _isLoaded;
        internal set
        {
            if (_isLoaded == value)
            {
                return;
            }

            _isLoaded = value;
            OnPropertyChanged();
        }
    }

    public bool HasChildren => ChildCount > 0;

    public void LoadChildren(IEnumerable<FileSystemNode> children, long totalSize, DateTime lastWriteTime)
    {
        ArgumentNullException.ThrowIfNull(children);
        ClearChildren();

        foreach (var child in children)
        {
            AddChild(child);
        }

        Size = totalSize;
        LastWriteTime = lastWriteTime;
        IsLoaded = true;
    }

    /// <summary>Помечает каталог как незагруженный, сохраняя его размер.</summary>
    public void MarkNotLoaded()
    {
        ClearChildren();
        IsLoaded = false;
    }
}
