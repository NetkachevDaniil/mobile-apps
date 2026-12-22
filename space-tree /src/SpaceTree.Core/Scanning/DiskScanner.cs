using System.Diagnostics;
using System.Security;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Models;

namespace SpaceTree.Core.Scanning;

/// <summary>
/// Сканер файловой системы. Обходит дерево каталогов, считает размеры «снизу вверх»,
/// сообщает о прогрессе и ошибках, поддерживает отмену и ленивую подгрузку каталогов.
/// </summary>
public sealed class DiskScanner
{
    public event EventHandler<ScanProgress>? ProgressChanged;

    public event EventHandler<ScanError>? ErrorOccurred;

    public event EventHandler<ScanSummary>? Completed;

    /// <summary>Полное (или ограниченное по глубине) сканирование пути.</summary>
    public Task<ScanSummary> ScanAsync(
        string path,
        ScanOptions? options = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        options ??= ScanOptions.Quick;
        return Task.Run(
            () => ScanCore(path, options, progress, cancellationToken),
            CancellationToken.None);
    }

    /// <summary>Подгружает содержимое ранее просканированного, но не раскрытого каталога.</summary>
    public Task<ScanSummary> LoadChildrenAsync(
        DirectoryNode directory,
        ScanOptions? options = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(directory);
        options ??= ScanOptions.Quick;

        return Task.Run(
            () => LoadChildrenCore(directory, options, progress, cancellationToken),
            CancellationToken.None);
    }

    private ScanSummary ScanCore(
        string path,
        ScanOptions options,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Путь не задан.", nameof(path));
        }

        var fullPath = Path.GetFullPath(path.Trim().Trim('"'));
        var startedAt = DateTime.Now;

        if (File.Exists(fullPath))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var info = new FileInfo(fullPath);
            var file = new FileNode(info.Name, info.FullName, SafeLength(info), SafeLastWrite(info)) { CreationTime = SafeCreation(info) };
            var fileSummary = new ScanSummary
            {
                Root = file,
                StartedAt = startedAt,
                FinishedAt = DateTime.Now,
                FileCount = 1,
                DirectoryCount = 0,
                TotalBytes = file.Size
            };
            Completed?.Invoke(this, fileSummary);
            return fileSummary;
        }

        if (!Directory.Exists(fullPath))
        {
            throw new DirectoryNotFoundException($"Каталог не найден: {fullPath}");
        }

        var root = CreateRootNode(fullPath);
        var context = new ScanContext(options, progress, cancellationToken, OnProgress, OnError);
        var cancelled = false;
        var maxDepth = Math.Max(1, options.MaxDepth);

        try
        {
            var rootDirectory = new DirectoryInfo(fullPath);
            if (maxDepth == int.MaxValue)
                ScanFullDirectory(rootDirectory, (DirectoryNode)root, context);
            else
                ScanDirectory(rootDirectory, (DirectoryNode)root, 0, maxDepth, context);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
            if (root is DirectoryNode directoryNode)
            {
                directoryNode.IsLoaded = true;
            }
        }
        finally
        {
            context.Report(fullPath, 0, force: true);
        }

        var summary = context.CreateSummary(root, startedAt, cancelled);
        Completed?.Invoke(this, summary);
        return summary;
    }

    private ScanSummary LoadChildrenCore(
        DirectoryNode directory,
        ScanOptions options,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        var startedAt = DateTime.Now;
        var context = new ScanContext(options, progress, cancellationToken, OnProgress, OnError);
        var cancelled = false;

        try
        {
            if (!Directory.Exists(directory.FullPath))
            {
                throw new DirectoryNotFoundException($"Каталог больше не существует: {directory.FullPath}");
            }

            var info = new DirectoryInfo(directory.FullPath);
            var fresh = new DirectoryNode(directory.Name, directory.FullPath, 0, SafeLastWrite(info)) { CreationTime = SafeCreation(info) };
            ScanDirectory(info, fresh, 0, 1, context);
            var delta = fresh.Size - directory.Size;
            directory.LoadChildren(fresh.Children, fresh.Size, fresh.LastWriteTime);
            directory.LastActivity = fresh.LastActivity;
            directory.ParentDirectory?.AddToSize(delta);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }
        finally
        {
            context.Report(directory.FullPath, 0, force: true);
        }

        var summary = context.CreateSummary(directory, startedAt, cancelled);
        Completed?.Invoke(this, summary);
        return summary;
    }

    /// <summary>Итеративный полный обход: один перечислитель на каталог, размеры суммируются снизу вверх.</summary>
    private static void ScanFullDirectory(DirectoryInfo rootInfo, DirectoryNode root, ScanContext context)
    {
        var stack = new Stack<(DirectoryInfo Info, DirectoryNode Node, int Depth, bool Finalize)>();
        stack.Push((rootInfo, root, 0, false));
        try
        {
            while (stack.TryPop(out var frame))
            {
                context.ThrowIfCancellationRequested();
                if (frame.Finalize)
                {
                    FinalizeNode(frame.Node);
                    context.OnDirectoryScanned(frame.Node);
                    context.Report(frame.Node.FullPath, frame.Depth);
                    continue;
                }
                context.EnterDirectory(frame.Info.FullName, frame.Depth);
                stack.Push((frame.Info, frame.Node, frame.Depth, true));
                try
                {
                    foreach (var entry in frame.Info.EnumerateFileSystemInfos("*", context.EnumerationOptions))
                    {
                        context.ThrowIfCancellationRequested();
                        if (entry is FileInfo file)
                            ProcessFile(file, frame.Node, context, true, out _);
                        else if (entry is DirectoryInfo sub && !context.IsExcludedDirectory(sub.Name))
                        {
                            var child = new DirectoryNode(sub.Name, sub.FullName, 0, SafeLastWrite(sub), false)
                                { CreationTime = SafeCreation(sub) };
                            frame.Node.AddChild(child);
                            stack.Push((sub, child, frame.Depth + 1, false));
                        }
                    }
                }
                catch (Exception ex) when (IsRecoverable(ex)) { context.AddError(frame.Info.FullName, ex); }
            }
        }
        catch (OperationCanceledException)
        {
            // Отменённый индекс не используется приложением или кэшем.
            // Для старого API приводим частичный результат к согласованным суммам.
            foreach (var node in Indexing.FileIndex.Walk(root).OfType<DirectoryNode>().Reverse()) FinalizeNode(node);
            throw;
        }

        static void FinalizeNode(DirectoryNode node)
        {
            long size = 0;
            var activity = node.LastWriteTime;
            foreach (var child in node.Children)
            {
                size += child.Size;
                if (child.LastActivity > activity) activity = child.LastActivity;
            }
            node.Size = size;
            node.LastActivity = activity;
            node.IsLoaded = true;
        }
    }

    private void ScanDirectory(
        DirectoryInfo directory,
        DirectoryNode node,
        int depth,
        int maxDepth,
        ScanContext context)
    {
        context.ThrowIfCancellationRequested();
        context.EnterDirectory(directory.FullName, depth);
        node.IsLoaded = true;

        long total = 0;
        var lastActivity = DateTime.MinValue;
        var enumerationOptions = context.EnumerationOptions;

        try
        {
            foreach (var entry in directory.EnumerateFileSystemInfos("*", enumerationOptions))
            {
                context.ThrowIfCancellationRequested();
                if (entry is FileInfo file)
                {
                    total += ProcessFile(file, node, context, attach: true, out var activity);
                    if (activity > lastActivity) lastActivity = activity;
                }
                else if (entry is DirectoryInfo childDirectory && depth < maxDepth &&
                         !context.IsExcludedDirectory(childDirectory.Name))
                {
                    var childNode = new DirectoryNode(childDirectory.Name, childDirectory.FullName,
                        0, SafeLastWrite(childDirectory), isLoaded: false)
                    {
                        CreationTime = SafeCreation(childDirectory)
                    };
                    node.AddChild(childNode);
                    if (depth + 1 < maxDepth)
                        ScanDirectory(childDirectory, childNode, depth + 1, maxDepth, context);
                    else
                        MeasureDirectory(childDirectory, childNode, context);
                    total += childNode.Size;
                    if (childNode.LastActivity > lastActivity) lastActivity = childNode.LastActivity;
                }
            }
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            context.AddError(directory.FullName, ex);
        }
        finally
        {
            // Отмена не должна оставлять накопленные размеры без суммы.
            node.Size = node.Children.Sum(child => child.Size);
            node.LastActivity = node.Children.Select(child => child.LastActivity)
                .DefaultIfEmpty(node.LastWriteTime).Max();
        }

        node.Size = total;
        node.LastActivity = lastActivity == DateTime.MinValue ? node.LastWriteTime : lastActivity;
        node.IsLoaded = true;
        context.OnDirectoryScanned(node);
        context.Report(directory.FullName, depth);
    }

    /// <summary>Считает размер каталога, не сохраняя его содержимое в дереве.</summary>
    private void MeasureDirectory(DirectoryInfo directory, DirectoryNode node, ScanContext context)
    {
        long total = 0;
        var lastActivity = DateTime.MinValue;
        var stack = new Stack<(DirectoryInfo Directory, int Depth)>();
        stack.Push((directory, 0));

        while (stack.Count > 0)
        {
            context.ThrowIfCancellationRequested();
            var (current, depth) = stack.Pop();
            context.EnterDirectory(current.FullName, depth);

            try
            {
                foreach (var entry in current.EnumerateFileSystemInfos("*", context.EnumerationOptions))
                {
                    context.ThrowIfCancellationRequested();
                    if (entry is FileInfo file)
                    {
                        total += ProcessFile(file, null, context, false, out var activity);
                        if (activity > lastActivity) lastActivity = activity;
                    }
                    else if (entry is DirectoryInfo childDirectory &&
                             !context.IsExcludedDirectory(childDirectory.Name))
                        stack.Push((childDirectory, depth + 1));
                }
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                context.AddError(current.FullName, ex);
            }
        }

        node.Size = total;
        node.LastActivity = lastActivity == DateTime.MinValue ? node.LastWriteTime : lastActivity;
        node.MarkNotLoaded();
    }

    private static long ProcessFile(
        FileInfo file,
        DirectoryNode? parent,
        ScanContext context,
        bool attach,
        out DateTime lastActivity)
    {
        long size;
        try
        {
            size = file.Length;
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            context.AddError(file.FullName, ex);
            lastActivity = DateTime.MinValue;
            return 0;
        }

        var node = new FileNode(file.Name, file.FullName, size, SafeLastWrite(file)) { CreationTime = SafeCreation(file) };
        if (attach)
        {
            parent?.AddChild(node);
        }

        context.OnFileScanned(node);
        lastActivity = node.LastActivity;
        return size;
    }

    private static FileSystemNode CreateRootNode(string fullPath)
    {
        var rootPath = Path.GetPathRoot(fullPath);
        var normalized = Path.TrimEndingDirectorySeparator(fullPath);
        var normalizedRoot = rootPath is null ? null : Path.TrimEndingDirectorySeparator(rootPath);
        var isDriveRoot = normalizedRoot is not null &&
                          string.Equals(normalized, normalizedRoot, StringComparison.OrdinalIgnoreCase);

        if (isDriveRoot)
        {
            try
            {
                var driveInfo = new DriveInfo(rootPath!);
                var label = TryGetVolumeLabel(driveInfo);
                return new DriveNode(
                    driveInfo.Name.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    driveInfo.RootDirectory.FullName,
                    driveInfo.TotalSize,
                    driveInfo.TotalFreeSpace,
                    label,
                    driveInfo.DriveType);
            }
            catch (Exception ex) when (IsRecoverable(ex) || ex is ArgumentException)
            {
                // Если данные диска недоступны, работаем как с обычным каталогом.
            }
        }

        var info = new DirectoryInfo(fullPath);
        var name = string.IsNullOrEmpty(info.Name) ? fullPath : info.Name;
        return new DirectoryNode(name, info.FullName, 0, SafeLastWrite(info), isLoaded: false) { CreationTime = SafeCreation(info) };
    }

    private static string? TryGetVolumeLabel(DriveInfo driveInfo)
    {
        try
        {
            return driveInfo.VolumeLabel;
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return null;
        }
    }

    private static long SafeLength(FileInfo info)
    {
        try
        {
            return info.Length;
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return 0;
        }
    }

    private static DateTime SafeLastWrite(FileSystemInfo info) => FileTimestamp.LastWrite(info);
    private static DateTime SafeCreation(FileSystemInfo info) => FileTimestamp.Created(info);

    private static bool IsRecoverable(Exception ex) =>
        ex is UnauthorizedAccessException or IOException or SecurityException || FileTimestamp.IsInvalidFileTime(ex);

    private void OnProgress(ScanProgress progress) => ProgressChanged?.Invoke(this, progress);

    private void OnError(ScanError error) => ErrorOccurred?.Invoke(this, error);

    private sealed class ScanContext
    {
        private readonly Action<ScanProgress> _progressCallback;
        private readonly Action<ScanError> _errorCallback;
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
        private readonly DateTime _now = DateTime.Now;
        private long _lastReportMs;
        private int _lastDepth;
        private string _lastPath = string.Empty;

        public ScanContext(
            ScanOptions options,
            IProgress<ScanProgress>? progress,
            CancellationToken cancellationToken,
            Action<ScanProgress> progressCallback,
            Action<ScanError> errorCallback)
        {
            Options = options;
            CancellationToken = cancellationToken;
            _progressCallback = progressCallback;
            _errorCallback = errorCallback;
            Progress = progress;
            Collector = new TrackedFileCollector(options, _now);
            EnumerationOptions = BuildEnumerationOptions(options);
        }

        public ScanOptions Options { get; }

        public CancellationToken CancellationToken { get; }

        public IProgress<ScanProgress>? Progress { get; }

        public EnumerationOptions EnumerationOptions { get; }

        public TrackedFileCollector Collector { get; }

        public long FilesScanned { get; private set; }

        public long DirectoriesScanned { get; private set; }

        public long BytesScanned { get; private set; }

        public List<ScanError> Errors { get; } = [];
        public long ErrorCount { get; private set; }

        public void ThrowIfCancellationRequested() => CancellationToken.ThrowIfCancellationRequested();

        public void OnFileScanned(FileNode file)
        {
            FilesScanned++;
            BytesScanned += file.Size;
            if (Options.TrackRecentAndLargest) Collector.Add(file);

            if (_stopwatch.ElapsedMilliseconds - _lastReportMs >= Options.ProgressIntervalMs ||
                (FilesScanned + DirectoriesScanned) % 512 == 0)
            {
                Report(file.FullPath, _lastDepth);
            }
        }

        public void OnDirectoryScanned(DirectoryNode directory)
        {
            if (Options.TrackRecentAndLargest) Collector.AddDirectory(directory);
        }

        public void EnterDirectory(string path, int depth)
        {
            DirectoriesScanned++;
            _lastPath = path;
            _lastDepth = depth;

            if (_stopwatch.ElapsedMilliseconds - _lastReportMs >= Options.ProgressIntervalMs)
            {
                Report(path, depth);
            }
        }

        public void Report(string path, int depth, bool force = false)
        {
            if (!force && _stopwatch.ElapsedMilliseconds - _lastReportMs < Options.ProgressIntervalMs)
            {
                return;
            }

            _lastReportMs = _stopwatch.ElapsedMilliseconds;
            _lastPath = path;
            _lastDepth = depth;
            var snapshot = new ScanProgress(path, FilesScanned, DirectoriesScanned, BytesScanned, depth);
            Progress?.Report(snapshot);
            _progressCallback(snapshot);
        }

        public void AddError(string path, Exception exception)
        {
            ErrorCount++;
            if (Errors.Count >= 200)
            {
                return;
            }

            var error = new ScanError(
                path,
                exception.Message,
                exception is UnauthorizedAccessException or SecurityException);

            Errors.Add(error);
            _errorCallback(error);
        }

        public bool IsExcludedDirectory(string name) =>
            Options.ExcludedDirectoryNames.Any(excluded =>
                string.Equals(excluded, name, StringComparison.OrdinalIgnoreCase));

        public ScanSummary CreateSummary(FileSystemNode root, DateTime startedAt, bool cancelled) =>
            new()
            {
                Root = root,
                StartedAt = startedAt,
                FinishedAt = DateTime.Now,
                FileCount = FilesScanned,
                DirectoryCount = DirectoriesScanned,
                TotalBytes = BytesScanned,
                WasCancelled = cancelled,
                Errors = Errors.ToArray(),
                ErrorCount = ErrorCount,
                RecentFiles = Collector.RecentFiles,
                RecentDirectories = Collector.RecentDirectories,
                LargestFiles = Collector.LargestFiles
            };

        private static EnumerationOptions BuildEnumerationOptions(ScanOptions options)
        {
            var attributesToSkip = FileAttributes.ReparsePoint;

            if (!options.IncludeHidden)
            {
                attributesToSkip |= FileAttributes.Hidden;
            }

            if (!options.IncludeSystem)
            {
                attributesToSkip |= FileAttributes.System;
            }

            return new EnumerationOptions
            {
                AttributesToSkip = attributesToSkip,
                IgnoreInaccessible = false,
                RecurseSubdirectories = false,
                ReturnSpecialDirectories = false,
                MatchType = MatchType.Simple
            };
        }
    }
}
