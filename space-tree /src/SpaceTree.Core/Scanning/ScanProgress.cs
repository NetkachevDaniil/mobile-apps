namespace SpaceTree.Core.Scanning;

/// <summary>Снимок прогресса сканирования.</summary>
public sealed record ScanProgress(
    string CurrentPath,
    long FilesScanned,
    long DirectoriesScanned,
    long BytesScanned,
    int Depth)
{
    public string BytesText => Formatting.SizeFormatter.Format(BytesScanned);
}

/// <summary>Ошибка доступа или ввода-вывода при сканировании.</summary>
public sealed record ScanError(string Path, string Message, bool IsAccessDenied = false);
