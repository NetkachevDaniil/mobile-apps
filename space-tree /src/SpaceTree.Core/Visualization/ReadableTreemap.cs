namespace SpaceTree.Core.Visualization;

/// <summary>Виртуальная группа только для карты. У неё нет пути на диске;
/// участники ссылаются на исходные записи индекса и не перемещаются.</summary>
public sealed record TreemapRemainder(SpaceSlice Slice, IReadOnlyList<SpaceSlice> Members);

/// <summary>Адаптивная проекция: на карте остаются только участки с местом под подпись.
/// Остальные объекты доступны через единственный виртуальный участок.</summary>
public sealed record ReadableTreemap(TreemapLayout Layout, TreemapRemainder? Remainder)
{
    public const double MinimumWidth = 76;
    public const double MinimumHeight = 44;
    public const double MinimumGroupWidth = 120;
    public const double MinimumGroupHeight = 64;

    // Длинным именам позволяем многоточие, но не несколько случайных букв.
    // Это не зависит от конкретного шрифта и размера DPI.
    public static double RequiredWidth(SpaceSlice slice) => Math.Clamp(
        22 + Math.Min(12, slice.Name.Length) * 5.4, MinimumWidth, 90);

    public static bool CanLabel(SpaceRectangle tile, double width, double height, bool group = false) =>
        tile.Width + 1e-7 >= Math.Min(width, group ? MinimumGroupWidth : RequiredWidth(tile.Slice)) &&
        tile.Height + 1e-7 >= Math.Min(height, group ? MinimumGroupHeight : MinimumHeight);

    public static ReadableTreemap Build(IReadOnlyList<SpaceSlice> source, double width, double height)
    {
        if (source.Count == 0 || !double.IsFinite(width) || !double.IsFinite(height) ||
            width <= 0 || height <= 0 || !double.IsFinite(width * height))
            return new(TreemapLayout.Build([], width, height), null);

        // Исходная проекция обычно отсортирована уже в фоновом потоке.
        IReadOnlyList<SpaceSlice> sorted = source;
        for (var i = 1; i < source.Count; i++)
            if (source[i - 1].Bytes < source[i].Bytes)
            { sorted = source.OrderByDescending(s => s.Bytes).ToArray(); break; }

        // Не менять масштаб при каждом объединении. Иначе после исчезновения мелких
        // файлов медиана растёт, следующие файлы сжимаются и возникает каскад группировки.
        var positives = 0;
        while (positives < sorted.Count && sorted[positives].Bytes > 0) positives++;
        var pivot = positives > 0 ? (double)sorted[(positives - 1) / 2].Bytes : 1;

        // Верхняя оценка количества читаемых участков; не создаём геометрию
        // сотен тысяч файлов, если окно физически не вмещает столько подписей.
        var maxTiles = (int)Math.Clamp(Math.Floor(width * height /
            (Math.Min(width, MinimumWidth) * Math.Min(height, MinimumHeight))), 1, Math.Min(source.Count, 4096));
        var keepCount = sorted.Count > maxTiles ? maxTiles - 1 : sorted.Count;
        var kept = Enumerable.Range(0, keepCount).ToList();
        var hiddenCount = sorted.Count - keepCount;
        long hiddenBytes = 0;
        for (var i = keepCount; i < sorted.Count; i++) hiddenBytes += Math.Max(0, sorted[i].Bytes);

        double priorityArea = 0;
        var retries = 0;
        while (true)
        {
            var other = hiddenCount > 0 ? new SpaceSlice("Остальные", hiddenBytes, null) : null;
            var candidates = new List<SpaceSlice>(kept.Count + (other is null ? 0 : 1));
            foreach (var rank in kept) candidates.Add(sorted[rank]);
            if (other is not null) candidates.Add(other);

            var map = TreemapLayout.Build(candidates, width, height, labelPriority: other, priorityMinArea: priorityArea, scalePivot: pivot);
            var tooSmall = new HashSet<SpaceSlice>(ReferenceEqualityComparer.Instance);
            var groupTooSmall = false;
            SpaceRectangle? groupTile = null;
            foreach (var tile in map.Tiles)
            {
                if (ReferenceEquals(tile.Slice, other))
                {
                    groupTile = tile;
                    groupTooSmall = !CanLabel(tile, width, height, group: true);
                }
                else if (!CanLabel(tile, width, height))
                    tooSmall.Add(tile.Slice);
            }
            if (tooSmall.Count == 0 && !groupTooSmall)
            {
                if (other is null) return new(map, null);
                var keptRanks = new HashSet<int>(kept);
                var members = new SpaceSlice[hiddenCount];
                var j = 0;
                for (var i = 0; i < sorted.Count; i++)
                    if (!keptRanks.Contains(i)) members[j++] = sorted[i];
                return new(map, new(other, members));
            }

            // Если подпись не помещается только у группы, сначала расширяем её.
            // Это сохраняет крупные читаемые файлы, не поглощая их ради малой группы.
            if (tooSmall.Count == 0 && groupTooSmall && groupTile is { } g &&
                kept.Count > 0 && retries < 5)
            {
                var factor = Math.Max(Math.Min(width, MinimumGroupWidth) / Math.Max(1e-8, g.Width),
                    Math.Min(height, MinimumGroupHeight) / Math.Max(1e-8, g.Height));
                var target = Math.Min(width * height * .45,
                    Math.Max(priorityArea * 1.1 + 1, g.Width * g.Height * Math.Max(1.2, factor * 1.08)));
                if (target > priorityArea + .1)
                {
                    priorityArea = target; retries++;
                    continue;
                }
            }

            // Если подпись всё ещё не помещается, объединяем дополнительные объекты.
            // После ограниченного числа попыток каждая итерация уменьшает число участков.
            retries = 0;
            priorityArea = 0;
            if (tooSmall.Count == 0 && kept.Count > 0) tooSmall.Add(sorted[kept[^1]]);
            for (var i = kept.Count - 1; i >= 0; i--)
            {
                var slice = sorted[kept[i]];
                if (!tooSmall.Contains(slice)) continue;
                hiddenCount++;
                hiddenBytes += Math.Max(0, slice.Bytes);
                kept.RemoveAt(i);
            }
        }
    }
}
