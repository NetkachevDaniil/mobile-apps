namespace TileMap.Core.Geo;

/// <summary>
/// Адрес одного квадратного тайла в мировой сетке XYZ.
/// Именно эти числа подставляются в шаблон адреса поставщика.
/// </summary>
/// <param name="X">Столбец: 0 — левый край карты.</param>
/// <param name="Y">Строка: 0 — верхний край карты.</param>
/// <param name="Zoom">Уровень: на нём сетка состоит из 2^zoom тайлов по каждой оси.</param>
public readonly record struct TileIndex(int X, int Y, int Zoom)
{
    /// <summary>Тайл того же места на уровень выше (родитель).</summary>
    public TileIndex Parent => new(X / 2, Y / 2, Zoom - 1);

    /// <summary>Привычная запись адреса: «12/2476/1280».</summary>
    public override string ToString() => $"{Zoom}/{X}/{Y}";
}
