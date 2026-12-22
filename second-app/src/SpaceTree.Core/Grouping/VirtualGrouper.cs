using SpaceTree.Core.Analysis;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Models;
using SpaceTree.Core.Sorting;

namespace SpaceTree.Core.Grouping;

/// <summary>
/// Строит виртуальные группы для содержимого каталога:
/// «Сегодня», «Вчера», «Видео», «Крупные» и т.п. Реальная структура на диске не меняется.
/// </summary>
public static class VirtualGrouper
{
    public static IReadOnlyList<VirtualGroupNode> Group(
        DirectoryNode directory,
        GroupingMode mode,
        DateTime? now = null, bool recursive = false)
    {
        ArgumentNullException.ThrowIfNull(directory);

        if (mode == GroupingMode.None)
        {
            return [];
        }

        var current = now ?? DateTime.Now;
        var members = recursive
            ? Indexing.FileIndex.Walk(directory).OfType<FileNode>().Cast<FileSystemNode>().ToArray()
            : directory.Children.ToArray();
        IReadOnlyList<VirtualGroupNode> groups = mode switch
        {
            GroupingMode.ByDate => GroupByDate(members, current),
            GroupingMode.ByType => GroupByType(members),
            GroupingMode.BySize => GroupBySize(members),
            GroupingMode.ByExtension => GroupByExtension(members),
            _ => []
        };
        foreach (var group in groups)
            group.FullPath = $"virtual://{Uri.EscapeDataString(directory.FullPath)}/{mode}/{recursive}/{Uri.EscapeDataString(group.Key)}";
        return groups;
    }

    private static IReadOnlyList<VirtualGroupNode> GroupByExtension(IEnumerable<FileSystemNode> members)
    {
        return members.GroupBy(n => n is FileNode file
                ? (string.IsNullOrEmpty(file.Extension) ? "Без расширения" : "." + file.Extension)
                : "Папки", StringComparer.OrdinalIgnoreCase)
            .Select(bucket =>
            {
                var group = new VirtualGroupNode(bucket.Key, bucket.Key, GroupingMode.ByExtension, "");
                foreach (var node in bucket) group.AddMember(node);
                group.Complete();
                return group;
            }).ToArray();
    }

    private static IReadOnlyList<VirtualGroupNode> GroupByDate(
        IReadOnlyCollection<FileSystemNode> members,
        DateTime now)
    {
        var definitions = new (string Key, string Title, string Icon)[]
        {
            ("today", "Сегодня", "☀"),
            ("yesterday", "Вчера", "☾"),
            ("week", "За последние 7 дней", "📅"),
            ("month", "За последний месяц", "🗓"),
            ("year", "За последний год", "📆"),
            ("earlier", "Ранее", "🗄"),
            ("unknown", "Без даты", "")
        };

        var buckets = members
            .GroupBy(member => GetDateBucket(member.LastWriteTime, now))
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

        var groups = new List<VirtualGroupNode>();

        foreach (var definition in definitions)
        {
            if (!buckets.TryGetValue(definition.Key, out var bucketMembers))
            {
                continue;
            }

            var group = new VirtualGroupNode(
                definition.Key,
                definition.Title,
                GroupingMode.ByDate,
                definition.Icon,
                "Виртуальная группа по дате изменения");

            foreach (var member in NodeSorter.Sort(bucketMembers, NodeSortMode.SizeDescending))
            {
                group.AddMember(member);
            }

            group.Complete();
            groups.Add(group);
        }

        return groups;
    }

    private static string GetDateBucket(DateTime value, DateTime now)
    {
        if (value == DateTime.MinValue) return "unknown";
        var date = value.Date;

        if (date == now.Date)
        {
            return "today";
        }

        if (date == now.Date.AddDays(-1))
        {
            return "yesterday";
        }

        if (date >= now.Date.AddDays(-7))
        {
            return "week";
        }

        if (date >= now.Date.AddMonths(-1))
        {
            return "month";
        }

        if (date >= now.Date.AddYears(-1))
        {
            return "year";
        }

        return "earlier";
    }

    private static IReadOnlyList<VirtualGroupNode> GroupByType(IReadOnlyCollection<FileSystemNode> members)
    {
        var icons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [FileTypeClassifier.Folders] = "📁",
            [FileTypeClassifier.Images] = "🖼",
            [FileTypeClassifier.Video] = "🎬",
            [FileTypeClassifier.Audio] = "🎵",
            [FileTypeClassifier.Documents] = "📄",
            [FileTypeClassifier.Archives] = "🗜",
            [FileTypeClassifier.Code] = "⌨",
            [FileTypeClassifier.Programs] = "⚙",
            [FileTypeClassifier.Other] = "📦"
        };

        var order = new[]
        {
            FileTypeClassifier.Folders,
            FileTypeClassifier.Images,
            FileTypeClassifier.Video,
            FileTypeClassifier.Audio,
            FileTypeClassifier.Documents,
            FileTypeClassifier.Archives,
            FileTypeClassifier.Code,
            FileTypeClassifier.Programs,
            FileTypeClassifier.Other
        };

        var groups = new List<VirtualGroupNode>();
        var sorted = NodeSorter.Sort(members, NodeSortMode.SizeDescending);

        foreach (var category in order)
        {
            var group = new VirtualGroupNode(
                category,
                category,
                GroupingMode.ByType,
                icons.GetValueOrDefault(category, "📦"),
                "Виртуальная группа по типу файлов");

            foreach (var member in sorted)
            {
                var memberCategory = member is FileNode file
                    ? FileTypeClassifier.GetCategory(file.Extension)
                    : FileTypeClassifier.Folders;

                if (string.Equals(memberCategory, category, StringComparison.OrdinalIgnoreCase))
                {
                    group.AddMember(member);
                }
            }

            if (group.Children.Count > 0)
            {
                group.Complete();
                groups.Add(group);
            }
        }

        return groups;
    }

    private static IReadOnlyList<VirtualGroupNode> GroupBySize(IReadOnlyCollection<FileSystemNode> members)
    {
        const long mb = 1024L * 1024L;
        const long gb = 1024L * mb;

        var definitions = new (string Key, string Title, string Icon, Func<long, bool> Match)[]
        {
            ("huge", "Очень крупные (≥ 1 ГБ)", "🔴", size => size >= gb),
            ("large", "Крупные (100 МБ – 1 ГБ)", "🟠", size => size >= 100 * mb && size < gb),
            ("medium", "Средние (10 – 100 МБ)", "🟡", size => size >= 10 * mb && size < 100 * mb),
            ("small", "Малые (1 – 10 МБ)", "🟢", size => size >= mb && size < 10 * mb),
            ("tiny", "Мелкие (< 1 МБ)", "⚪", size => size < mb)
        };

        var groups = new List<VirtualGroupNode>();
        var sorted = NodeSorter.Sort(members, NodeSortMode.SizeDescending);

        foreach (var definition in definitions)
        {
            var group = new VirtualGroupNode(
                definition.Key,
                definition.Title,
                GroupingMode.BySize,
                definition.Icon,
                "Виртуальная группа по размеру");

            foreach (var member in sorted)
            {
                if (definition.Match(member.Size))
                {
                    group.AddMember(member);
                }
            }

            if (group.Children.Count > 0)
            {
                group.Complete();
                groups.Add(group);
            }
        }

        return groups;
    }

    public static string Describe(VirtualGroupNode group) =>
        $"{group.Children.Count} объектов, {SizeFormatter.Format(group.Size)}";
}
