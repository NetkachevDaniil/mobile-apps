using SpaceTree.Core.Indexing;
using SpaceTree.Core.Models;
using SpaceTree.Core.Scanning;

namespace SpaceTree.Core.Management;

public enum FileAction { Copy, Move, Delete }
public sealed record FileActionResult(string Path, bool Success, string? Error = null);

/// <summary>Операции над реальными объектами. Коллизии не перезаписываются. Индекс обновляется только после операции.</summary>
public sealed class IndexFileOperations(FileIndex index, ScanOptions options)
{
    private static void CheckName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.EndsWith(' ') ||
            name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.IndexOfAny(['\\', '/', ':', '*', '?', '"', '<', '>', '|']) >= 0)
            throw new ArgumentException("Некорректное имя.");
        if (OperatingSystem.IsWindows())
        {
            var stem = name.Split('.')[0].ToUpperInvariant();
            if (stem is "CON" or "PRN" or "AUX" or "NUL" ||
                (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) &&
                 stem[3] is >= '1' and <= '9'))
                throw new ArgumentException("Имя зарезервировано Windows.");
        }
    }

    private void CheckFresh()
    {
        if (index.IsStale) throw new InvalidOperationException("Сначала обновите устаревшие данные.");
    }

    private FileSystemNode Resolve(string path)
    {
        var node = index.Find(path) ?? throw new InvalidOperationException("Объект не входит в актуальный индекс.");
        if (node.IsVirtual || ReferenceEquals(node, index.Root))
            throw new InvalidOperationException("Операция с корнем или виртуальной папкой запрещена.");
        if (node.IsDirectory ? !Directory.Exists(path) : !File.Exists(path))
            throw new IOException("Объект изменился или исчез. Обновите данные.");
        PathSafety.EnsureNoReparsePoints(path);
        // Старый результат сканирования не должен удалять новый файл с тем же именем.
        if (OperatingSystem.IsWindows() && node.CreationTime != DateTime.MinValue &&
            File.GetCreationTime(path) != node.CreationTime)
            throw new IOException("Объект был заменён после анализа. Обновите данные.");
        if (node is FileNode)
        {
            var actual = new FileInfo(path);
            if (actual.Length != node.Size || actual.LastWriteTime != node.LastWriteTime)
                throw new IOException("Файл изменился после анализа. Обновите данные.");
        }
        return node;
    }

    private string Destination(string folder, string name, bool existsAllowed = false)
    {
        CheckName(name);
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
        PathSafety.EnsureNoReparsePoints(folder);
        var path = Path.Combine(folder, name);
        PathSafety.EnsureSafeToDelete(path); // проверяет системные папки и ссылки, ничего не удаляет
        if (!existsAllowed && (File.Exists(path) || Directory.Exists(path)))
            throw new IOException("Объект с таким именем уже существует.");
        return path;
    }

    public async Task<string> CreateAsync(string folder, string name, bool directory, CancellationToken token = default)
    {
        CheckFresh();
        var path = Destination(folder, name);
        token.ThrowIfCancellationRequested();
        if (directory) Directory.CreateDirectory(path);
        else using (new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        await index.RefreshEntryAsync(path, options, CancellationToken.None);
        index.RefreshVolume();
        return path;
    }

    public async Task<string> RenameAsync(string path, string name, CancellationToken token = default)
    {
        CheckFresh();
        var node = Resolve(path);
        PathSafety.EnsureSafeToDelete(path);
        var folder = Path.GetDirectoryName(path)!;
        var target = Destination(folder, name, existsAllowed: FileIndex.PathComparer.Equals(path, Path.Combine(folder, name)));
        if (string.Equals(path, target, StringComparison.Ordinal)) return path;
        token.ThrowIfCancellationRequested();
        if (node.IsDirectory) Directory.Move(path, target);
        else File.Move(path, target);
        if (!index.Relocate(path, target))
        {
            index.Remove(path);
            await index.RefreshEntryAsync(target, options);
        }
        return target;
    }

    public async Task<IReadOnlyList<FileActionResult>> ExecuteAsync(IEnumerable<string> paths,
        FileAction action, string? destination = null, DeletionMode deletionMode = DeletionMode.RecycleBin,
        CancellationToken token = default)
    {
        CheckFresh();
        var all = paths.Distinct(FileIndex.PathComparer).ToArray();
        // При выделении родителя и потомка выполняется только операция над родителем.
        var selected = all.Where(p => !all.Any(q => !FileIndex.PathComparer.Equals(p, q) &&
            index.Find(q)?.IsDirectory == true && PathSafety.IsInside(p, q))).ToArray();
        var results = new List<FileActionResult>();
        foreach (var source in selected)
        {
            if (token.IsCancellationRequested) break;
            string? target = null;
            try
            {
                var node = Resolve(source);
                if (action == FileAction.Delete)
                {
                    // Сервис удаления работает с отдельной моделью, чтобы не менять индекс обходным путём.
                    FileSystemNode detached = node.IsDirectory
                        ? new DirectoryNode(node.Name, source, node.Size, node.LastWriteTime)
                        : new FileNode(node.Name, source, node.Size, node.LastWriteTime);
                    var result = new FileDeletionService().Delete(detached, deletionMode);
                    if (!result.Success) throw new IOException(result.Error);
                    index.Remove(source);
                }
                else
                {
                    target = Destination(destination ?? throw new ArgumentException("Укажите папку назначения."), node.Name);
                    if (node.IsDirectory && PathSafety.IsInside(target, source))
                        throw new IOException("Нельзя поместить папку внутрь себя.");
                    if (action == FileAction.Move)
                    {
                        PathSafety.EnsureSafeToDelete(source);
                        if (node.IsDirectory) Directory.Move(source, target);
                        else File.Move(source, target);
                        if (!index.Relocate(source, target)) { index.Remove(source); await index.RefreshEntryAsync(target, options); }
                    }
                    else
                    {
                        await CopyAsync(source, target, node.IsDirectory, token);
                        await index.RefreshEntryAsync(target, options);
                    }
                }
                results.Add(new(source, true));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or OperationCanceledException)
            {
                // Частичная копия может остаться на диске: не удаляем её автоматически.
                if (target is not null && (File.Exists(target) || Directory.Exists(target)))
                {
                    try { await index.RefreshEntryAsync(target, options); }
                    catch { index.MarkStale(); }
                }
                results.Add(new(source, false, ex.Message));
            }
        }
        index.RefreshVolume();
        return results;
    }

    private static async Task CopyAsync(string source, string destination, bool directory, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        PathSafety.EnsureNoReparsePoints(source);
        if (!directory)
        {
            await using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true))
            await using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
                await input.CopyToAsync(output, token);
            File.SetLastWriteTime(destination, File.GetLastWriteTime(source));
            return;
        }
        Directory.CreateDirectory(destination);
        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Копирование ссылок и junction-папок не поддерживается.");
            await CopyAsync(entry.FullName, Path.Combine(destination, entry.Name), entry is DirectoryInfo, token);
        }
        Directory.SetLastWriteTime(destination, Directory.GetLastWriteTime(source));
    }
}
