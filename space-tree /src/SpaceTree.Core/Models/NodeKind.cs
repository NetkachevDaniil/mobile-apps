namespace SpaceTree.Core.Models;

/// <summary>Тип узла дерева файловой системы.</summary>
public enum NodeKind
{
    Drive,
    Directory,
    File,
    /// <summary>Виртуальная группа, которой нет на диске.</summary>
    VirtualGroup
}
