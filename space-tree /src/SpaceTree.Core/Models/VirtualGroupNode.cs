using SpaceTree.Core.Grouping;

namespace SpaceTree.Core.Models;

/// <summary>
/// Виртуальная группа файлов (например, «Сегодня», «Видео», «Крупные»).
/// Физически на диске не существует и не изменяет реальную структуру каталогов.
/// </summary>
public sealed class VirtualGroupNode : DirectoryNode
{
    public VirtualGroupNode(
        string key,
        string title,
        GroupingMode mode,
        string icon,
        string? description = null)
        : base(
            NodeKind.VirtualGroup,
            title,
            $"virtual://{mode.ToString().ToLowerInvariant()}/{Uri.EscapeDataString(key)}",
            0,
            DateTime.Now,
            isLoaded: true)
    {
        Key = key;
        Mode = mode;
        Icon = icon;
        Description = description;
    }

    public string Key { get; }

    public GroupingMode Mode { get; }

    public string Icon { get; }

    public string? Description { get; }

    /// <summary>Добавляет участника группы, НЕ меняя его реального родителя.</summary>
    public void AddMember(FileSystemNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        AddChild(node, setParent: false);
    }

    public void Complete()
    {
        Size = Children.Sum(child => child.Size);
        RecalculateCounts();
        if (Children.Count > 0)
        {
            LastWriteTime = Children.Max(child => child.LastWriteTime);
            LastActivity = Children.Max(child => child.LastActivity);
        }
    }
}
