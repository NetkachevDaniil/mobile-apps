namespace TileMap.Core.Tiles;

/// <summary>
/// Состояние предварительной загрузки области: сколько тайлов уже готово
/// и сколько всего запланировано. Показывается полоской в настройках.
/// </summary>
/// <param name="Done">Готово тайлов.</param>
/// <param name="Total">Всего в плане.</param>
public readonly record struct PrefetchProgress(int Done, int Total)
{
    /// <summary>Доля выполнения от 0 до 1.</summary>
    public double Fraction => Total <= 0 ? 0 : Math.Clamp((double)Done / Total, 0, 1);

    /// <summary>Всё запланированное скачано.</summary>
    public bool IsComplete => Done >= Total;

    /// <summary>Текст для интерфейса: «120 из 400».</summary>
    public override string ToString() => $"{Done} / {Total}";
}
