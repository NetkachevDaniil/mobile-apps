using SpaceTree.Core.Formatting;

namespace SpaceTree.Core.Analysis;

/// <summary>Сведения о диске для списка в UI и CLI.</summary>
public sealed record DriveDescriptor(
    string Name,
    string RootPath,
    string? Label,
    DriveType DriveType,
    long TotalSize,
    long FreeSpace)
{
    public long UsedSize => Math.Max(0, TotalSize - FreeSpace);

    public double UsedFraction => TotalSize > 0 ? Math.Clamp((double)UsedSize / TotalSize, 0d, 1d) : 0d;

    public string DisplayName => string.IsNullOrWhiteSpace(Label)
        ? $"{Name} — {DriveTypeName}"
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

    public string FreeText => TotalSize > 0 ? $"{SizeFormatter.Format(FreeSpace)} свободно" : "Нет данных о ёмкости";

    public string UsageText =>
        $"{SizeFormatter.Format(UsedSize)} из {SizeFormatter.Format(TotalSize)} занято, " +
        $"{SizeFormatter.Format(FreeSpace)} свободно";
}

public static class DiskInfoProvider
{
    public static IReadOnlyList<DriveDescriptor> GetDrives(bool includeNotReady = false)
    {
        var result = new List<DriveDescriptor>();

        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady && !includeNotReady)
                {
                    continue;
                }

                result.Add(new DriveDescriptor(
                    drive.Name.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    drive.RootDirectory.FullName,
                    string.IsNullOrWhiteSpace(drive.VolumeLabel) ? null : drive.VolumeLabel,
                    drive.DriveType,
                    drive.IsReady ? drive.TotalSize : 0,
                    drive.IsReady ? drive.TotalFreeSpace : 0));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Диск может быть недоступен — пропускаем.
            }
        }

        return result
            .OrderBy(descriptor => descriptor.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static DriveDescriptor? FindDrive(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }

        var root = Path.GetPathRoot(fullPath);
        if (string.IsNullOrWhiteSpace(root))
        {
            return null;
        }

        return GetDrives(includeNotReady: true)
            .FirstOrDefault(drive =>
                string.Equals(
                    Path.TrimEndingDirectorySeparator(drive.RootPath),
                    Path.TrimEndingDirectorySeparator(root),
                    StringComparison.OrdinalIgnoreCase));
    }
}
