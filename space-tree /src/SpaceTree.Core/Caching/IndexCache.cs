using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Models;
using SpaceTree.Core.Scanning;

namespace SpaceTree.Core.Caching;

/// <summary>Плоский снимок индекса, сжатый gzip. Атомарная замена; снимок всегда считается устаревшим при загрузке.</summary>
public sealed class IndexCache
{
    private readonly string _directory;
    public IndexCache(string? directory = null) => _directory = directory ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpaceTree", "cache");

    public string DirectoryPath => _directory;

    public string CachePath(string root, ScanOptions options)
    {
        var normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (OperatingSystem.IsWindows()) normalized = normalized.ToUpperInvariant();
        var key = normalized + "|" + options.IncludeHidden + "|" + options.IncludeSystem +
            "|" + string.Join("|", options.ExcludedDirectoryNames.Order());
        return Path.Combine(_directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".stcache");
    }

    public async Task SaveAsync(FileIndex index, ScanOptions options, CancellationToken token = default)
    {
        var path = CachePath(index.Root.FullPath, options);
        await SaveFileAsync(path, index, token).ConfigureAwait(false);
        // Keep newest snapshot even if larger than budget; remove only old app-generated cache files.
        long total = 0;
        var count = 0;
        foreach (var file in new DirectoryInfo(_directory).EnumerateFiles("*.stcache").OrderByDescending(f => FileTimestamp.LastWriteUtc(f)))
        {
            total += file.Length; count++;
            if (!FileIndex.PathComparer.Equals(file.FullName, path) && (count > 6 || total > 512L * 1024 * 1024))
            {
                try { file.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }

    public void Clear()
    {
        if (!Directory.Exists(_directory)) return;
        foreach (var file in new DirectoryInfo(_directory).EnumerateFiles("*.stcache"))
            file.Delete();
    }

    public async Task<FileIndex?> TryLoadAsync(string root, ScanOptions options, CancellationToken token = default)
    {
        try
        {
            var path = CachePath(root, options);
            if (!File.Exists(path)) return null;
            var index = await LoadFileAsync(path, token).ConfigureAwait(false);
            return FileIndex.PathComparer.Equals(index.Root.FullPath,
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))) ? index : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        { return null; }
    }

    /// <summary>Сравнивает новый индекс с сохранённым снимком потоково, не загружая второе дерево в память.</summary>
    public async Task<Dictionary<FileSystemNode, long>?> CompareWithCachedAsync(string root, ScanOptions options,
        FileIndex current, CancellationToken token = default)
    {
        try
        {
            var path = CachePath(root, options);
            if (!File.Exists(path)) return null;
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
            await using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip, Encoding.UTF8, false, 65536);
            var first = await reader.ReadLineAsync(token);
            var header = first is null ? null : JsonSerializer.Deserialize<Header>(first);
            if (header is null || header.Version != 2 || header.Count < 1 ||
                !FileIndex.PathComparer.Equals(header.Root, current.Root.FullPath)) return null;
            var seen = new HashSet<FileSystemNode>();
            var growth = new Dictionary<FileSystemNode, long>();
            var count = 0;
            while (await reader.ReadLineAsync(token) is { } line)
            {
                token.ThrowIfCancellationRequested();
                var e = JsonSerializer.Deserialize<Entry>(line);
                if (e is null || e.Size < 0 || !Path.IsPathFullyQualified(e.Path) ||
                    e.Kind is not (NodeKind.Directory or NodeKind.Drive or NodeKind.File) ||
                    ++count > header.Count || (count == 1 && !FileIndex.PathComparer.Equals(e.Path, header.Root))) return null;
                if (current.Find(e.Path) is not { } node) continue;
                if (!seen.Add(node)) return null;
                if (node.Size > e.Size) growth[node] = node.Size - e.Size;
            }
            if (count != header.Count) return null;
            foreach (var node in current.Nodes)
            {
                token.ThrowIfCancellationRequested();
                if (node.Size > 0 && !seen.Contains(node)) growth[node] = node.Size;
            }
            return growth;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        { return null; }
    }

    public static async Task SaveFileAsync(string path, FileIndex index, CancellationToken token = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            await using (var zipped = new GZipStream(file, CompressionLevel.Fastest))
            {
                await JsonSerializer.SerializeAsync(zipped, new Header(2, index.Root.FullPath, index.ScannedAt,
                    index.ErrorCount, index.VolumeCapacity, index.VolumeUsed, index.Count), cancellationToken: token);
                await zipped.WriteAsync(new byte[] { 10 }, token);
                // NDJSON: one line per entry, parent always before child; bounded serialization memory.
                await using var writer = new StreamWriter(zipped, new UTF8Encoding(false), 65536, leaveOpen: true);
                foreach (var node in FileIndex.Walk(index.Root))
                {
                    token.ThrowIfCancellationRequested();
                    var row = new Entry(node.Name, node.FullPath, node.Kind, node.Size, node.LastWriteTime,
                        node.CreationTime, node.LastActivity);
                    await writer.WriteLineAsync(JsonSerializer.Serialize(row).AsMemory(), token);
                }
            }
            File.Move(temp, path, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public static async Task<FileIndex> LoadFileAsync(string path, CancellationToken token = default)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
        await using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8, false, 65536);
        var first = await reader.ReadLineAsync(token) ?? throw new InvalidDataException("Пустой снимок.");
        var header = JsonSerializer.Deserialize<Header>(first) ?? throw new InvalidDataException("Нет заголовка.");
        if (header.Version != 2 || header.Count < 1) throw new InvalidDataException("Неверная версия или число записей.");
        var nodes = new Dictionary<string, FileSystemNode>(FileIndex.PathComparer);
        FileSystemNode? root = null;
        while (await reader.ReadLineAsync(token) is { } line)
        {
            token.ThrowIfCancellationRequested();
            var e = JsonSerializer.Deserialize<Entry>(line) ?? throw new InvalidDataException("Неверная запись.");
            if (!Path.IsPathFullyQualified(e.Path) || e.Kind == NodeKind.VirtualGroup || e.Size < 0 ||
                !FileIndex.PathComparer.Equals(Path.GetFullPath(e.Path), e.Path))
                throw new InvalidDataException("Недопустимый путь или тип.");
            FileSystemNode node = e.Kind switch
            {
                NodeKind.File => new FileNode(e.Name, e.Path, e.Size, e.Modified),
                NodeKind.Drive => new DriveNode(e.Name, e.Path, header.VolumeCapacity,
                    Math.Max(0, header.VolumeCapacity - header.VolumeUsed), null, DriveType.Fixed),
                NodeKind.Directory => new DirectoryNode(e.Name, e.Path, e.Size, e.Modified),
                _ => throw new InvalidDataException("Некорректный тип.")
            };
            node.Size = e.Size;
            node.LastWriteTime = e.Modified;
            node.CreationTime = e.Created;
            node.LastActivity = e.Activity;
            if (root is null)
            {
                if (!FileIndex.PathComparer.Equals(header.Root, node.FullPath)) throw new InvalidDataException("Корень не совпадает.");
                root = node;
            }
            else
            {
                var parentPath = Path.GetDirectoryName(e.Path) ?? "";
                if (!nodes.TryGetValue(parentPath, out var parent) || parent is not DirectoryNode dir)
                    throw new InvalidDataException("Отсутствует родитель.");
                dir.AddChild(node);
            }
            if (!nodes.TryAdd(e.Path, node)) throw new InvalidDataException("Повтор записи.");
        }
        if (root is null || nodes.Count != header.Count) throw new InvalidDataException("Неполный снимок.");
        var index = new FileIndex(root, header.ScannedAt, header.ErrorCount);
        index.MarkStale();
        return index;
    }

    private sealed record Header(int Version, string Root, DateTime ScannedAt, long ErrorCount,
        long VolumeCapacity, long VolumeUsed, int Count);
    private sealed record Entry(string Name, string Path, NodeKind Kind, long Size,
        DateTime Modified, DateTime Created, DateTime Activity);
}
