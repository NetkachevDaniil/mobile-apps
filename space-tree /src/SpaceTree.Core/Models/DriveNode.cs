namespace SpaceTree.Core.Models;

/// <summary>Корень диска с данными о полном объёме и свободном месте.</summary>
public sealed class DriveNode : DirectoryNode
{
    public DriveNode(
        string name,
        string fullPath,
        long totalSize,
        long freeSpace,
        string? label,
        DriveType driveType)
        : base(NodeKind.Drive, name, fullPath, totalSize - freeSpace, DateTime.Now, isLoaded: false)
    {
        TotalSize = Math.Max(0, totalSize);
        FreeSpace = Math.Max(0, freeSpace);
        Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
        DriveType = driveType;
    }

    public string? Label { get; }

    public DriveType DriveType { get; }

    public long TotalSize { get; internal set; }

    public long FreeSpace { get; internal set; }

    public long UsedSize => Math.Max(0, TotalSize - FreeSpace);

    public double UsedFraction =>
        TotalSize > 0 ? Math.Clamp((double)UsedSize / TotalSize, 0d, 1d) : 0d;

    public string DisplayName => string.IsNullOrWhiteSpace(Label)
        ? $"{Name} ({DriveTypeName})"
        : $"{Name} — {Label}";

    public string DriveTypeName => DriveType switch
    {
        DriveType.Fixed => "локальный диск",
        DriveType.Removable => "съёмный диск",
        DriveType.Network => "сетевой диск",
        DriveType.CDRom => "оптический диск",
        DriveType.Ram => "RAM-диск",
        _ => "диск"
    };
}
