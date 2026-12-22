using System.Security;

namespace SpaceTree.Core.Scanning;

/// <summary>Даты — необязательные метаданные. Неисправный Win32 FILETIME не должен
/// скрывать объект, и тем более останавливать анализ всего тома.</summary>
internal static class FileTimestamp
{
    internal static bool IsInvalidFileTime(Exception exception) =>
        exception is ArgumentException { ParamName: "fileTime" };

    // Статические делегаты в местах вызова не выделяют замыкание на каждый файл.
    internal static DateTime Read<T>(T source, Func<T, DateTime> read)
    {
        try { return read(source); }
        catch (Exception ex) when (IsInvalidFileTime(ex) ||
            ex is IOException or UnauthorizedAccessException or SecurityException)
        { return DateTime.MinValue; }
    }

    internal static DateTime LastWrite(FileSystemInfo info) => Read(info, static f => f.LastWriteTime);
    internal static DateTime Created(FileSystemInfo info) => Read(info, static f => f.CreationTime);
    internal static DateTime LastWriteUtc(FileSystemInfo info) => Read(info, static f => f.LastWriteTimeUtc);
}
