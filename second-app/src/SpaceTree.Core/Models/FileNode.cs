namespace SpaceTree.Core.Models;

/// <summary>Файл на диске.</summary>
public sealed class FileNode : FileSystemNode
{
    public FileNode(string name, string fullPath, long size, DateTime lastWriteTime)
        : base(NodeKind.File, name, fullPath, size, lastWriteTime)
    {
        LastActivity = lastWriteTime;
    }

    public string Extension
    {
        get
        {
            var extension = Path.GetExtension(Name);
            if (string.IsNullOrEmpty(extension))
            {
                return string.Empty;
            }

            return extension.TrimStart('.').ToLowerInvariant();
        }
    }
}
