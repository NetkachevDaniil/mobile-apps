using SpaceTree.Core.Models;

namespace SpaceTree.Core.Management;

public enum DeletionMode
{
    RecycleBin,
    Permanent
}

public sealed class DeletionEventArgs(FileSystemNode node, DeletionMode mode) : EventArgs
{
    public FileSystemNode Node { get; } = node;
    public DeletionMode Mode { get; } = mode;
    public bool Cancel { get; set; }
}

public sealed class DeletionResult
{
    public DeletionResult(bool success, string path, DeletionMode mode, string? error = null)
    {
        Success = success;
        Path = path;
        Mode = mode;
        Error = error;
    }

    public bool Success { get; }
    public string Path { get; }
    public DeletionMode Mode { get; }
    public string? Error { get; }
}

/// <summary>Сервис удаления файлов и каталогов.</summary>
public interface IDeletionService
{
    event EventHandler<DeletionEventArgs>? Deleting;
    event EventHandler<DeletionEventArgs>? Deleted;
    event EventHandler<DeletionEventArgs>? DeleteFailed;

    DeletionResult Delete(FileSystemNode node, DeletionMode mode);
}

/// <summary>
/// Удаляет файлы и каталоги в корзину (Windows) или безвозвратно.
/// Перед удалением выполняются проверки безопасности путей.
/// </summary>
public sealed class FileDeletionService : IDeletionService
{
    public event EventHandler<DeletionEventArgs>? Deleting;
    public event EventHandler<DeletionEventArgs>? Deleted;
    public event EventHandler<DeletionEventArgs>? DeleteFailed;

    public DeletionResult Delete(FileSystemNode node, DeletionMode mode)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (node.IsVirtual)
        {
            return Failure(node, mode, "Виртуальную группу нельзя удалить. Выберите файл или папку внутри неё.");
        }

        string path;
        try
        {
            path = PathSafety.Normalize(node.FullPath);
            PathSafety.EnsureSafeToDelete(path);
        }
        catch (Exception ex)
        {
            return Failure(node, mode, ex.Message);
        }

        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return Failure(node, mode, "Объект уже не существует на диске.");
        }

        var args = new DeletionEventArgs(node, mode);
        Deleting?.Invoke(this, args);

        if (args.Cancel)
        {
            return Failure(node, mode, "Удаление отменено.");
        }

        try
        {
            var isDirectory = Directory.Exists(path);

            if (mode == DeletionMode.RecycleBin)
            {
                if (!OperatingSystem.IsWindows()) return Failure(node, mode, "Корзина Windows недоступна; безвозвратное удаление не выполнялось.");
                DeleteToRecycleBin(path, isDirectory);
            }
            else
            {
                DeletePermanently(path, isDirectory);
            }

            node.DetachFromParent();
            Deleted?.Invoke(this, args);
            return new DeletionResult(true, path, mode);
        }
        catch (Exception ex)
        {
            DeleteFailed?.Invoke(this, args);
            return Failure(node, mode, ex.Message);
        }
    }

    private static void DeleteToRecycleBin(string path, bool isDirectory)
    {
        if (isDirectory)
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                path,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,
                Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
        }
        else
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                path,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,
                Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
        }
    }

    private static void DeletePermanently(string path, bool isDirectory)
    {
        if (isDirectory)
        {
            Directory.Delete(path, recursive: true);
        }
        else
        {
            File.Delete(path);
        }
    }

    private static DeletionResult Failure(FileSystemNode node, DeletionMode mode, string message) =>
        new(false, node.FullPath, mode, message);
}
