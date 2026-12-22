using System;
using System.IO;

namespace SpaceTree.Core.Tests;

internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        RootPath = Path.Combine(
            Path.GetTempPath(),
            "SpaceTreeTests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(RootPath);
    }

    public string RootPath { get; }

    public string CreateDirectory(string relativePath)
    {
        var fullPath = Path.Combine(RootPath, relativePath);
        Directory.CreateDirectory(fullPath);
        return fullPath;
    }

    public string CreateFile(string relativePath, int size, DateTime? lastWriteTime = null)
    {
        var fullPath = Path.Combine(RootPath, relativePath);
        var parent = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        File.WriteAllBytes(fullPath, new byte[size]);

        if (lastWriteTime.HasValue)
        {
            File.SetLastWriteTime(fullPath, lastWriteTime.Value);
        }

        return fullPath;
    }

    public string PathOf(string relativePath) => Path.Combine(RootPath, relativePath);

    public void Dispose()
    {
        try
        {
            Directory.Delete(RootPath, recursive: true);
        }
        catch (IOException)
        {
            // Временный каталог мог быть уже удалён тестом.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
