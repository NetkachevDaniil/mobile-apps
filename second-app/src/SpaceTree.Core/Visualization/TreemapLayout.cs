namespace SpaceTree.Core.Visualization;

/// <summary>Карта без прокрутки: прямоугольники полностью заполняют видимую область.
/// Геометрия и поиск участка не зависят от WPF.</summary>
public sealed class TreemapLayout
{
    private readonly record struct Strip(int First, int Count, double X, double Y,
        double Width, double Height, bool Vertical);
    private readonly Strip[] _strips;
    private static readonly TreemapLayout Empty = new([], [], 0, 0, 0);
    public IReadOnlyList<SpaceRectangle> Tiles { get; }
    public double Width { get; }
    public double Height { get; }
    public double TotalBytes { get; }

    private TreemapLayout(SpaceRectangle[] tiles, Strip[] strips, double width, double height, double totalBytes)
    {
        Tiles = tiles; _strips = strips; Width = width; Height = height; TotalBytes = totalBytes;
    }

    public static TreemapLayout Build(IReadOnlyList<SpaceSlice> items, double width, double height, bool readable = true, SpaceSlice? labelPriority = null, double priorityMinArea = 0, double? scalePivot = null)
    {
        if (items.Count == 0 || !double.IsFinite(width) || !double.IsFinite(height) ||
            width <= 0 || height <= 0 || !double.IsFinite(width * height)) return Empty;
        IReadOnlyList<SpaceSlice> sorted = items;
        if (!readable)
            sorted = items.Where(i => i.Bytes > 0).OrderByDescending(i => i.Bytes).ToArray();
        else
            for (var i = 1; i < items.Count; i++)
                if (items[i - 1].Bytes < items[i].Bytes)
                { sorted = items.OrderByDescending(i => i.Bytes).ToArray(); break; }
        var count = sorted.Count;
        if (count == 0) return Empty;
        var totalBytes = sorted.Sum(i => (double)Math.Max(0, i.Bytes));
        var totalArea = width * height;
        var areas = new double[count];
        if (readable)
        {
            var positives = 0;
            while (positives < count && sorted[positives].Bytes > 0) positives++;
            // Медиана положительных размеров задаёт масштаб. Это выделяет различия внутри
            // группы маленьких файлов даже рядом с одним объектом значительно большего размера.
            var pivot = scalePivot is > 0 ? scalePivot.Value : positives > 0 ? (double)sorted[(positives - 1) / 2].Bytes : 1;
            var sum = 0d;
            for (var i = 0; i < count; i++)
            {
                var ratio = Math.Max(0L, sorted[i].Bytes) / pivot;
                // При очень малом отношении избежать округления 1 + ratio до единицы.
                areas[i] = ratio < 1e-5 ? ratio : Math.Log(1 + ratio);
                sum += areas[i];
            }
            // Добавляем минимум, а не обрезаем все малые значения до одинакового порога.
            // На плотной карте бюджет минимума ограничен 20% площади, чтобы вошли все объекты.
            var floor = Math.Min(7200d, totalArea * .20 / count);
            var proportionalArea = totalArea - floor * count;
            for (var i = 0; i < count; i++)
                areas[i] = sum > 0 ? floor + proportionalArea * areas[i] / sum : totalArea / count;
            // Виртуальная группа может состоять только из нулевых файлов. Отдельно
            // резервируем место под её подпись, не подменяя её фактические байты.
            if (labelPriority is not null && count > 1)
            {
                var wanted = Math.Min(totalArea * .45, Math.Max(priorityMinArea,
                    Math.Min(width, ReadableTreemap.MinimumGroupWidth) *
                    Math.Min(height, ReadableTreemap.MinimumGroupHeight) * 1.8));
                for (var i = 0; i < count; i++)
                {
                    if (!ReferenceEquals(sorted[i], labelPriority) || areas[i] >= wanted) continue;
                    var factor = (totalArea - wanted) / (totalArea - areas[i]);
                    for (var j = 0; j < count; j++) if (i != j) areas[j] *= factor;
                    areas[i] = wanted;
                    break;
                }
            }
        }
        else
        {
            if (totalBytes <= 0) return Empty;
            for (var i = 0; i < count; i++) areas[i] = sorted[i].Bytes / totalBytes * totalArea;
        }

        // Squarified treemap. Для каждой полосы поддерживаем сумму, минимум и максимум
        // без повторного перебора списка: O(n) после сортировки.
        static double Worst(double sum, double min, double max, double side)
        {
            if (sum <= 0 || min <= 0 || side <= 0) return double.PositiveInfinity;
            var factor = side * side / (sum * sum);
            return Math.Max(factor * max, 1 / (factor * min));
        }
        var tiles = new SpaceRectangle[count];
        var strips = new List<Strip>();
        var x = 0d; var y = 0d; var w = width; var h = height;
        for (var first = 0; first < count;)
        {
            var end = first + 1;
            var side = Math.Min(w, h);
            var sum = areas[first]; var min = sum; var max = sum;
            while (end < count)
            {
                var candidate = areas[end];
                var nextSum = sum + candidate;
                var nextMin = Math.Min(min, candidate);
                var nextMax = Math.Max(max, candidate);
                if (Worst(nextSum, nextMin, nextMax, side) > Worst(sum, min, max, side)) break;
                sum = nextSum; min = nextMin; max = nextMax;
                end++;
            }
            var vertical = w >= h;
            var thickness = vertical
                ? (end == count ? w : Math.Min(w, sum / h))
                : (end == count ? h : Math.Min(h, sum / w));
            strips.Add(new(first, end - first, x, y, vertical ? thickness : w, vertical ? h : thickness, vertical));
            var offset = vertical ? y : x;
            var limit = vertical ? y + h : x + w;
            var length = vertical ? h : w;
            for (var i = first; i < end; i++)
            {
                // Последний участок полосы достигает границы точно, без щелей от округления.
                var next = i == end - 1 ? limit : Math.Min(limit, offset + length * areas[i] / sum);
                tiles[i] = vertical
                    ? new(sorted[i], x, offset, thickness, Math.Max(0, next - offset))
                    : new(sorted[i], offset, y, Math.Max(0, next - offset), thickness);
                offset = next;
            }
            if (vertical) { x += thickness; w = Math.Max(0, width - x); }
            else { y += thickness; h = Math.Max(0, height - y); }
            first = end;
        }
        return new(tiles, strips.ToArray(), width, height, totalBytes);
    }

    public int HitTest(double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || x < 0 || y < 0 || x >= Width || y >= Height) return -1;
        foreach (var strip in _strips)
        {
            if (x < strip.X || x >= strip.X + strip.Width || y < strip.Y || y >= strip.Y + strip.Height) continue;
            var lo = strip.First; var hi = lo + strip.Count;
            while (lo < hi)
            {
                var mid = lo + (hi - lo) / 2;
                var t = Tiles[mid];
                if ((strip.Vertical ? t.Y + t.Height : t.X + t.Width) <= (strip.Vertical ? y : x)) lo = mid + 1;
                else hi = mid;
            }
            return lo < strip.First + strip.Count ? lo : -1;
        }
        return -1;
    }
}
