using SpaceTree.Core.Models;

namespace SpaceTree.Core.Visualization;

public sealed record SpaceSlice(string Name, long Bytes, FileSystemNode? Node, IReadOnlyList<SpaceSlice>? Members = null);
public sealed record PieSector(SpaceSlice Slice, double StartAngle, double SweepAngle);
public readonly record struct SpaceRectangle(SpaceSlice Slice, double X, double Y, double Width, double Height);

/// <summary>Математика визуализации: не зависит от WPF и не создаёт визуальные элементы.</summary>
public static class SpaceLayout
{
    public static IReadOnlyList<SpaceSlice> Prepare(IEnumerable<FileSystemNode> nodes, int maxItems = 80)
    {
        maxItems = Math.Max(2, maxItems);
        var sorted = nodes.Where(n => n.Size > 0).OrderByDescending(n => n.Size).ToArray();
        if (sorted.Length <= maxItems) return sorted.Select(n => new SpaceSlice(n.Name, n.Size, n)).ToArray();
        var result = sorted.Take(maxItems - 1).Select(n => new SpaceSlice(n.Name, n.Size, n)).ToList();
        var remaining = sorted.Skip(maxItems - 1).ToArray();
        result.Add(new SpaceSlice($"Остальные ({remaining.Length:N0})", remaining.Sum(n => n.Size), null,
            remaining.Select(n => new SpaceSlice(n.Name, n.Size, n)).ToArray()));
        return result;
    }

    /// <summary>Каждый объект карты остаётся самостоятельным, включая объекты размером 0 Б.</summary>
    public static IReadOnlyList<SpaceSlice> PrepareAll(IEnumerable<FileSystemNode> nodes) =>
        nodes.OrderByDescending(n => n.Size).Select(n => new SpaceSlice(n.Name, n.Size, n)).ToArray();

    /// <summary>Минимальный угол сохраняет видимость маленьких секторов; байты не изменяются.</summary>
    public static IReadOnlyList<PieSector> Pie(IReadOnlyList<SpaceSlice> items)
    {
        var positive = items.Where(i => i.Bytes > 0).ToArray();
        var sum = positive.Sum(i => (double)i.Bytes);
        if (sum <= 0) return [];
        // Не более четверти окружности отдаём минимумам, даже при большом числе секторов.
        // Остальная часть распределяется пропорционально: разные размеры не превращаются в одинаковые.
        var minimum = Math.Min(4.5, 90d / positive.Length);
        var remaining = 360 - minimum * positive.Length;
        var start = 0d;
        var sectors = new List<PieSector>(positive.Length);
        for (var i = 0; i < positive.Length; i++)
        {
            var item = positive[i];
            var sweep = i == positive.Length - 1 ? 360 - start : minimum + remaining * item.Bytes / sum;
            sectors.Add(new(item, start, sweep));
            start += sweep;
        }
        return sectors;
    }

    /// <summary>Строго пропорциональная карта (без увеличения малых объектов), для расчётов.</summary>
    public static IReadOnlyList<SpaceRectangle> Treemap(IReadOnlyList<SpaceSlice> items, double width, double height) =>
        TreemapLayout.Build(items, width, height, readable: false).Tiles;
}
