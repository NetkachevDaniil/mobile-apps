using System.IO;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Models;

namespace SpaceTree.Desktop.ViewModels;

/// <summary>Строка списка «недавние крупные объекты».</summary>
public sealed class RecentFileViewModel
{
    public RecentFileViewModel(FileSystemNode node)
    {
        Node = node;
    }

    public FileSystemNode Node { get; }

    public string Name => Node.Name;

    public string SizeText => SizeFormatter.Format(Node.Size);

    public string DateText => Node.LastActivity.ToString("dd.MM.yyyy HH:mm");

    public string Folder => Path.GetDirectoryName(Node.FullPath) ?? string.Empty;

    public string FullPath => Node.FullPath;

    public bool IsDirectory => Node.IsDirectory;
}
