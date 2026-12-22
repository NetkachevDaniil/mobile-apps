using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SpaceTree.Core.Models;

/// <summary>
/// Базовый класс узла дерева. Хранит имя, путь, размер, дату изменения и дочернюю коллекцию.
/// Наследники: <see cref="FileNode"/>, <see cref="DirectoryNode"/>, <see cref="DriveNode"/>,
/// <see cref="VirtualGroupNode"/>.
/// </summary>
public abstract class FileSystemNode : IFileSystemNode, INotifyPropertyChanged
{
    private List<FileSystemNode>? _children;
    private long _size;
    private DateTime _lastWriteTime;
    private DateTime _lastActivity;

    protected FileSystemNode(
        NodeKind kind,
        string name,
        string fullPath,
        long size,
        DateTime lastWriteTime)
    {
        Kind = kind;
        Name = name;
        FullPath = fullPath;
        _size = Math.Max(0, size);
        _lastWriteTime = lastWriteTime;
    }

    public NodeKind Kind { get; }

    public string Name { get; internal set; }

    private string? _fullPath;
    public string FullPath
    {
        get => _fullPath ?? Path.Combine(ParentDirectory!.FullPath, Name);
        internal set => _fullPath = value;
    }

    // В индексе обычному файлу достаточно имени и ссылки на родительский каталог.
    // Для корня и нестандартных путей сохраняется исходная строка.
    internal bool CompactFilePath()
    {
        if (Kind != NodeKind.File || ParentDirectory is null) return false;
        if (_fullPath is null) return true;
        // Проверяем канонический путь без создания второй полной строки.
        var parent = ParentDirectory.FullPath.AsSpan();
        var full = _fullPath.AsSpan();
        if (parent.IsEmpty || Path.IsPathRooted(Name) || !full.StartsWith(parent, StringComparison.Ordinal)) return false;
        var tail = full[parent.Length..];
        if (!Path.EndsInDirectorySeparator(parent))
        {
            if (tail.IsEmpty || tail[0] != Path.DirectorySeparatorChar) return false;
            tail = tail[1..];
        }
        if (!tail.SequenceEqual(Name.AsSpan())) return false;
        _fullPath = null;
        return true;
    }

    public long Size
    {
        get => _size;
        internal set
        {
            var clamped = Math.Max(0, value);
            if (_size == clamped)
            {
                return;
            }

            var old = _size;
            _size = clamped;
            OnPropertyChanged();
            SizeChanged?.Invoke(this, new FileSystemNodeChangedEventArgs(this, nameof(Size), old, clamped));
        }
    }

    public DateTime LastWriteTime
    {
        get => _lastWriteTime;
        internal set
        {
            if (_lastWriteTime == value)
            {
                return;
            }

            _lastWriteTime = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Самая свежая активность внутри узла: для файла — его дата изменения,
    /// для папки — максимум по вложенным файлам и подпапкам.
    /// </summary>
    public DateTime CreationTime { get; internal set; } = DateTime.MinValue;

    public DateTime LastActivity
    {
        get => _lastActivity;
        internal set => _lastActivity = value;
    }

    public virtual bool IsDirectory => Kind != NodeKind.File;

    public bool IsVirtual => Kind == NodeKind.VirtualGroup;

    public DirectoryNode? ParentDirectory { get; internal set; }

    IFileSystemNode? IFileSystemNode.Parent => ParentDirectory;

    public IReadOnlyList<FileSystemNode> Children => _children is null ? Array.Empty<FileSystemNode>() : _children;

    /// <summary>Число непосредственных дочерних узлов.</summary>
    public int ChildCount => _children?.Count ?? 0;
    public virtual long FilesInSubtree => Kind == NodeKind.File ? 1 : 0;
    public virtual long FoldersInSubtree => 0;

    /// <summary>Доля узла в объёме родителя (0..1).</summary>
    public double FractionOfParent =>
        ParentDirectory is { Size: > 0 } parent
            ? Math.Clamp((double)Size / parent.Size, 0d, 1d)
            : 0d;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Возникает при добавлении дочернего узла.</summary>
    public event EventHandler<FileSystemNodeEventArgs>? ChildAdded;

    /// <summary>Возникает при удалении дочернего узла.</summary>
    public event EventHandler<FileSystemNodeEventArgs>? ChildRemoved;

    /// <summary>Возникает при изменении размера узла.</summary>
    public event EventHandler<FileSystemNodeChangedEventArgs>? SizeChanged;

    public IEnumerable<FileSystemNode> Descendants()
    {
        foreach (var child in Children)
        {
            yield return child;

            foreach (var descendant in child.Descendants())
            {
                yield return descendant;
            }
        }
    }

    public IEnumerable<FileSystemNode> Ancestors()
    {
        var current = ParentDirectory;
        while (current is not null)
        {
            yield return current;
            current = current.ParentDirectory;
        }
    }

    public IEnumerable<FileSystemNode> SelfAndAncestors()
    {
        yield return this;

        foreach (var ancestor in Ancestors())
        {
            yield return ancestor;
        }
    }

    internal void AddChild(FileSystemNode child, bool setParent = true)
    {
        ArgumentNullException.ThrowIfNull(child);

        if (setParent)
        {
            child.ParentDirectory = this as DirectoryNode;
        }

        (_children ??= new()).Add(child);
        ChildAdded?.Invoke(this, new FileSystemNodeEventArgs(child));
    }

    internal bool RemoveChild(FileSystemNode child)
    {
        var removed = _children?.Remove(child) ?? false;
        if (removed)
        {
            ChildRemoved?.Invoke(this, new FileSystemNodeEventArgs(child));
        }

        return removed;
    }

    internal void ClearChildren()
    {
        _children?.Clear();
    }

    /// <summary>Изменяет размер узла и всех его родителей (используется при удалении).</summary>
    internal void AddToSize(long delta)
    {
        if (delta == 0)
        {
            return;
        }

        Size += delta;
        ParentDirectory?.AddToSize(delta);
    }

    /// <summary>Удаляет узел из родительской коллекции и вычитает его размер из родителей.</summary>
    public bool DetachFromParent()
    {
        if (ParentDirectory is null)
        {
            return false;
        }

        var removed = ParentDirectory.RemoveChild(this);
        if (!removed)
        {
            return false;
        }

        ParentDirectory.AddToSize(-Size);
        _fullPath ??= FullPath;
        ParentDirectory = null;
        return true;
    }

    /// <summary>Пересчитывает размер каталога как сумму размеров детей.</summary>
    public long RecalculateSize()
    {
        if (!IsDirectory)
        {
            return Size;
        }

        Size = Children.Sum(child => child.Size);
        return Size;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public override string ToString() => $"{Name} ({Size} B)";
}
