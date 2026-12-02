namespace TileMap.Core.Tiles;

/// <summary>
/// Пользовательские настройки кеша тайлов.
/// Хранятся в settings.json и передаются в <see cref="TileStore"/>.
/// </summary>
public sealed record TileCacheOptions
{
    /// <summary>Корневая папка кеша.</summary>
    public required string RootDirectory { get; init; }

    /// <summary>Сколько дней тайл считается свежим без проверки на сервере.</summary>
    public int MaxAgeDays { get; init; } = 30;

    /// <summary>Предельный размер кеша в мегабайтах.</summary>
    public int LimitMegabytes { get; init; } = 512;

    /// <summary>Работать только с уже скачанными тайлами.</summary>
    public bool OfflineOnly { get; init; }

    /// <summary>Сколько тайлов скачивать одновременно.</summary>
    public int MaxParallelDownloads { get; init; } = 6;

    /// <summary>Проверяет диапазоны перед использованием.</summary>
    public TileCacheOptions Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(RootDirectory);
        ArgumentOutOfRangeException.ThrowIfNegative(MaxAgeDays);
        ArgumentOutOfRangeException.ThrowIfLessThan(LimitMegabytes, 16);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxParallelDownloads, 1);
        return this;
    }
}
