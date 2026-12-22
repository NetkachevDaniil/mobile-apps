namespace SpaceTree.Core.Management;

/// <summary>Проверки безопасности путей перед удалением.</summary>
public static class PathSafety
{
    private static readonly Environment.SpecialFolder[] CriticalEnvironmentFolders =
    [
        Environment.SpecialFolder.Windows,
        Environment.SpecialFolder.System,
        Environment.SpecialFolder.SystemX86,
        Environment.SpecialFolder.ProgramFiles,
        Environment.SpecialFolder.ProgramFilesX86,
        Environment.SpecialFolder.CommonProgramFiles,
        Environment.SpecialFolder.CommonProgramFilesX86
    ];

    public static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Путь не задан.", nameof(path));
        }

        var fullPath = Path.GetFullPath(path.Trim().Trim('"'));
        return Path.TrimEndingDirectorySeparator(fullPath);
    }

    public static bool IsDriveRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var normalized = Normalize(path);
        var root = Path.TrimEndingDirectorySeparator(Path.GetPathRoot(normalized) ?? string.Empty);
        return root.Length > 0 && string.Equals(normalized, root, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCriticalSystemPath(string path)
    {
        var normalized = Normalize(path);

        if (IsDriveRoot(normalized))
        {
            return true;
        }

        foreach (var specialFolder in CriticalEnvironmentFolders)
        {
            var folder = Environment.GetFolderPath(specialFolder);
            if (string.IsNullOrWhiteSpace(folder))
            {
                continue;
            }

            var normalizedFolder = Normalize(folder);
            if (string.Equals(normalized, normalizedFolder, StringComparison.OrdinalIgnoreCase) ||
                IsInside(normalized, normalizedFolder) || IsInside(normalizedFolder, normalized))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>true, если child находится внутри parent.</summary>
    public static bool IsInside(string child, string parent)
    {
        var normalizedChild = Normalize(child);
        var normalizedParent = Normalize(parent);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(normalizedChild, normalizedParent, comparison)) return true;
        if (!Path.EndsInDirectorySeparator(normalizedParent)) normalizedParent += Path.DirectorySeparatorChar;
        return normalizedChild.StartsWith(normalizedParent, comparison);
    }

    public static void EnsureNoReparsePoints(string path)
    {
        var current = Normalize(path);
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(current) || Directory.Exists(current))
            {
                if (File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidOperationException("Операции через ссылки и точки повторной обработки запрещены.");
            }
            var parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent) || parent == current) break;
            current = parent;
        }
    }

    public static void EnsureSafeToDelete(string path)
    {
        var normalized = Normalize(path);

        if (IsDriveRoot(normalized))
        {
            throw new InvalidOperationException("Нельзя удалить корень диска.");
        }

        if (normalized.Length < 4)
        {
            throw new InvalidOperationException("Путь слишком короткий для безопасного удаления.");
        }

        EnsureNoReparsePoints(normalized);
        if (IsCriticalSystemPath(normalized))
        {
            throw new InvalidOperationException("Этот путь относится к системным каталогам и защищён от удаления.");
        }
    }
}
