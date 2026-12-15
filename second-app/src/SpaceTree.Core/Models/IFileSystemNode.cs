namespace SpaceTree.Core.Models;

/// <summary>
/// Общий контракт узла дерева. Позволяет UI и отчётам работать с деревом,
/// не завися от конкретных классов (файл, каталог, диск, виртуальная группа).
/// </summary>
public interface IFileSystemNode
{
    string Name { get; }
    string FullPath { get; }
    long Size { get; }
    DateTime LastWriteTime { get; }
    bool IsDirectory { get; }
    bool IsVirtual { get; }
    NodeKind Kind { get; }
    IFileSystemNode? Parent { get; }
    IReadOnlyList<FileSystemNode> Children { get; }
}
