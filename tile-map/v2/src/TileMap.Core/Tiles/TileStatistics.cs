namespace TileMap.Core.Tiles;

/// <summary>
/// Счётчики работы с тайлами: показываются в панели настроек,
/// чтобы было видно, что кеш действительно работает.
/// </summary>
public sealed class TileStatistics
{
    private int _cacheHits;
    private int _downloads;
    private int _failures;
    private int _notModified;

    /// <summary>Событие для интерфейса: счётчики изменились.</summary>
    public event EventHandler? Changed;

    /// <summary>Сколько тайлов взято с диска без сети.</summary>
    public int CacheHits => _cacheHits;

    /// <summary>Сколько тайлов скачано.</summary>
    public int Downloads => _downloads;

    /// <summary>Сколько загрузок завершилось ошибкой.</summary>
    public int Failures => _failures;

    /// <summary>Сколько раз сервер ответил «не изменилось».</summary>
    public int NotModified => _notModified;

    /// <summary>Размер кеша на диске в байтах.</summary>
    public long DiskBytes { get; private set; }

    /// <summary>Число файлов тайлов в кеше.</summary>
    public long DiskTiles { get; private set; }

    internal void RecordCacheHit()
    {
        _cacheHits++;
        RaiseChanged();
    }

    internal void RecordDownload()
    {
        _downloads++;
        RaiseChanged();
    }

    internal void RecordFailure()
    {
        _failures++;
        RaiseChanged();
    }

    internal void RecordNotModified()
    {
        _notModified++;
        RaiseChanged();
    }

    /// <summary>Запоминает измеренный размер кеша.</summary>
    public void SetDiskUsage(long bytes, long tiles)
    {
        DiskBytes = bytes;
        DiskTiles = tiles;
        RaiseChanged();
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
