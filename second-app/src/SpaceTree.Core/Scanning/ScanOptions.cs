namespace SpaceTree.Core.Scanning;

/// <summary>Параметры сканирования файловой системы.</summary>
public sealed record ScanOptions
{
    /// <summary>Включать скрытые файлы и каталоги.</summary>
    public bool IncludeHidden { get; init; }

    /// <summary>Включать системные файлы и каталоги.</summary>
    public bool IncludeSystem { get; init; }

    /// <summary>Переходить по символическим ссылкам и junction-точкам.</summary>
    public bool FollowReparsePoints { get; init; }

    /// <summary>
    /// Сколько уровней дерева строить в памяти ниже корня.
    /// 2 — корень и два уровня детей (быстро), int.MaxValue — всё дерево.
    /// Размеры каталогов при этом всё равно считаются рекурсивно.
    /// </summary>
    public int MaxDepth { get; init; } = 2;

    /// <summary>Интервал обновления прогресса, мс.</summary>
    public int ProgressIntervalMs { get; init; } = 150;

    /// <summary>Файлы не старше этого числа дней попадают в «недавние».</summary>
    public int RecentFileDays { get; init; } = 30;

    /// <summary>
    /// Минимальный размер «недавнего крупного» объекта. Если 0 — порог
    /// вычисляется от контекста сканирования (диск/папка).
    /// </summary>
    public long RecentFileMinSizeBytes { get; init; }

    /// <summary>Сколько «недавних» и «крупнейших» файлов запоминать.</summary>
    public int MaxTrackedFiles { get; init; } = 100;

    /// <summary>Имена каталогов, которые не нужно сканировать.</summary>
    public IReadOnlyCollection<string> ExcludedDirectoryNames { get; init; } =
        ["$Recycle.Bin", "System Volume Information", "$RECYCLE.BIN", "Recovery"];

    public static ScanOptions Quick { get; } = new() { MaxDepth = 2 };

    public static ScanOptions Deep { get; } = new() { MaxDepth = int.MaxValue };

    public ScanOptions ForDepth(int depth) => this with { MaxDepth = Math.Max(1, depth) };

    /// <summary>
    /// Относительный порог «крупного» объекта: 1 ГБ при сканировании корня диска,
    /// 100 МБ для обычной папки.
    /// </summary>
    public static long RelativeRecentMinSizeBytes(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            return 100L * 1024 * 1024;
        }

        var fullPath = Path.GetFullPath(rootPath.Trim().Trim('"'));
        var root = Path.GetPathRoot(fullPath);
        var isDriveRoot = root is not null &&
                          string.Equals(
                              Path.TrimEndingDirectorySeparator(fullPath),
                              Path.TrimEndingDirectorySeparator(root),
                              StringComparison.OrdinalIgnoreCase);

        return isDriveRoot ? 1024L * 1024 * 1024 : 100L * 1024 * 1024;
    }
}
