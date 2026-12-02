using TileMap.Core.Geo;

namespace TileMap.Core.Tiles;

/// <summary>
/// Один участок, где поставщик отдаёт карту: контур и подпись.
/// Контуров бывает несколько — например, у России и Калининградской области
/// они не связаны между собой.
/// </summary>
/// <param name="Name">Короткое название участка.</param>
/// <param name="Outline">Точки контура: широта и долгота.</param>
public sealed record CoverageZone(string Name, IReadOnlyList<GeoPoint> Outline);

/// <summary>
/// Границы зон, где поставщик реально отдаёт карту. Контур обводит страны
/// и регионы, а не каждый город: внутри зоны подробная карта есть не везде,
/// и это отдельно проверяется по самим тайлам (см. <see cref="TileDetailTracker"/>).
/// </summary>
public static class CoverageArea
{
    /// <summary>
    /// Материковая часть: Россия и страны СНГ. Западная граница проходит
    /// по западной границе Беларуси и Украины, поэтому Львов и Кишинёв
    /// попадают внутрь, а Варшава и Бухарест — уже нет.
    /// </summary>
    private static readonly GeoPoint[] Mainland =
    [
        // Северо-запад: Кольский полуостров, Карелия, граница с Прибалтикой.
        new(69.6, 32.8),
        new(66.5, 30.5),
        new(63.0, 30.0),
        new(60.5, 28.5),
        new(59.0, 27.8),
        new(57.8, 27.8),
        new(56.0, 28.0),

        // Беларусь и запад Украины: без них за границей оставались Минск и Львов.
        new(54.5, 26.5),
        new(53.0, 23.5),
        new(51.5, 23.2),
        new(50.0, 22.6),
        new(48.5, 22.2),

        // Молдова и низовья Дуная.
        new(47.5, 26.0),
        new(46.0, 28.0),
        new(45.4, 28.2),
        new(45.5, 29.7),

        // Черноморское побережье: Одесса, Крым, Азов, Ростов.
        new(46.6, 30.7),
        new(46.5, 32.5),
        new(45.4, 32.5),
        new(44.4, 33.5),
        new(44.5, 35.0),
        new(45.0, 36.5),
        new(45.5, 36.6),
        new(47.0, 39.2),

        // Кавказ: Сочи, Грузия, Армения, Азербайджан до Талышских гор.
        new(45.4, 39.0),
        new(43.6, 39.9),
        new(42.5, 41.5),
        new(41.6, 41.6),
        new(41.1, 43.5),
        new(41.2, 44.8),
        new(40.0, 43.5),
        new(38.8, 44.5),
        new(39.0, 46.2),
        new(38.4, 48.9),
        new(39.5, 49.3),
        new(40.4, 49.9),
        new(41.5, 50.0),

        // Каспий и запад Казахстана.
        new(43.5, 51.5),
        new(45.0, 52.0),
        new(46.5, 53.0),
        new(47.5, 53.5),
        new(50.5, 51.5),
        new(51.5, 53.0),
        new(51.0, 56.0),
        new(50.5, 58.0),
        new(51.0, 60.0),
        new(52.0, 62.0),

        // Север Казахстана и граница с Россией до Алтая.
        new(54.0, 65.0),
        new(55.0, 68.0),
        new(54.5, 71.0),
        new(53.5, 73.0),
        new(52.5, 76.0),
        new(51.0, 78.0),
        new(50.0, 80.0),
        new(49.0, 84.0),
        new(49.5, 87.5),

        // Средняя Азия: Узбекистан, Киргизия, Таджикистан, Туркменистан.
        new(45.0, 52.0),
        new(42.0, 52.0),
        new(40.0, 53.5),
        new(38.0, 55.0),
        new(36.5, 58.0),
        new(35.2, 61.5),
        new(37.2, 66.5),
        new(36.7, 69.0),
        new(36.7, 71.5),
        new(39.2, 72.0),
        new(40.5, 74.0),
        new(42.0, 76.0),
        new(43.0, 79.0),

        // Граница с Китаем и Монголией.
        new(43.5, 80.0),
        new(47.0, 85.0),
        new(49.5, 89.0),
        new(50.5, 98.0),
        new(49.5, 108.0),
        new(49.9, 116.0),
        new(50.0, 120.0),
        new(53.5, 120.5),
        new(53.0, 123.0),
        new(49.0, 127.5),

        // Дальний Восток: граница с Китаем и Кореей, Сахалин, Курилы, Камчатка.
        new(48.0, 130.8),
        new(45.0, 131.3),
        new(42.4, 130.7),
        new(42.6, 133.0),
        new(46.0, 137.0),
        new(48.5, 140.0),
        new(46.0, 143.0),
        new(45.0, 146.5),
        new(46.0, 150.0),
        new(50.5, 155.3),
        new(56.0, 162.0),
        new(60.0, 170.0),
        new(64.5, 179.0),
        new(66.0, 180.0),

        // Побережье Северного Ледовитого океана: с востока на запад.
        new(68.5, 180.0),
        new(69.5, 170.0),
        new(69.7, 160.0),
        new(70.5, 150.0),
        new(72.0, 140.0),
        new(73.5, 127.0),
        new(76.0, 113.0),
        new(77.5, 105.0),
        new(76.0, 95.0),
        new(74.5, 86.0),
        new(73.0, 80.0),
        new(72.0, 72.0),
        new(71.5, 70.0),
        new(68.5, 73.0),
        new(68.0, 60.0),
        new(68.5, 53.0),
        new(67.5, 44.0),
        new(66.4, 41.0),
        new(65.0, 39.0),
        new(66.2, 33.5),
    ];

    /// <summary>
    /// Калининградская область: от основной территории отделена Литвой,
    /// поэтому это отдельный маленький контур, а не выступ большой зоны.
    /// </summary>
    private static readonly GeoPoint[] Kaliningrad =
    [
        new(55.3, 20.9),
        new(55.3, 22.9),
        new(54.3, 22.8),
        new(54.3, 19.6),
        new(55.0, 19.4),
    ];

    private static readonly CoverageZone[] TwoGisZones =
    [
        new("Россия и СНГ", Mainland),
        new("Калининградская область", Kaliningrad),
    ];

    /// <summary>Все участки покрытия для семейства карт; пусто — покрытие мировое.</summary>
    /// <param name="familyId">Семейство карт, например "2gis".</param>
    public static IReadOnlyList<CoverageZone> Zones(string familyId) =>
        IsTwoGis(familyId) ? TwoGisZones : [];

    /// <summary>Основной контур зоны; пусто — покрытие мировое.</summary>
    /// <param name="familyId">Семейство карт, например "2gis".</param>
    public static IReadOnlyList<GeoPoint> For(string familyId)
    {
        IReadOnlyList<CoverageZone> zones = Zones(familyId);
        return zones.Count == 0 ? [] : zones[0].Outline;
    }

    /// <summary>У карты есть ограниченное покрытие: для неё есть контуры.</summary>
    /// <param name="familyId">Семейство карт.</param>
    public static bool HasZones(string familyId) => Zones(familyId).Count > 0;

    /// <summary>
    /// Попадает ли точка в зону покрытия. Нужно, чтобы честно сказать
    /// «здесь карты нет», а не показывать пустое место молча.
    /// </summary>
    /// <param name="familyId">Семейство карт.</param>
    /// <param name="point">Проверяемая координата.</param>
    public static bool Contains(string familyId, GeoPoint point)
    {
        IReadOnlyList<CoverageZone> zones = Zones(familyId);
        if (zones.Count == 0)
        {
            // Покрытие мировое: вне зоны не бывает.
            return true;
        }

        foreach (CoverageZone zone in zones)
        {
            if (IsInside(zone.Outline, point))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTwoGis(string familyId) =>
        string.Equals(familyId, "2gis", StringComparison.OrdinalIgnoreCase);

    /// <summary>Классический луч вправо: считаем пересечения рёбер контура.</summary>
    private static bool IsInside(IReadOnlyList<GeoPoint> outline, GeoPoint point)
    {
        if (outline.Count < 3)
        {
            return false;
        }

        bool inside = false;
        for (int current = 0, previous = outline.Count - 1; current < outline.Count; previous = current++)
        {
            GeoPoint a = outline[current];
            GeoPoint b = outline[previous];

            bool crosses = (a.Latitude > point.Latitude) != (b.Latitude > point.Latitude);
            if (!crosses)
            {
                continue;
            }

            double ratio = (point.Latitude - a.Latitude) / (b.Latitude - a.Latitude);
            double longitude = a.Longitude + (ratio * (b.Longitude - a.Longitude));
            if (point.Longitude < longitude)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
