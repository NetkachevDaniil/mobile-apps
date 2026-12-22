using SpaceTree.Core.Grouping;
using SpaceTree.Core.Sorting;

namespace SpaceTree.Core.Settings;

/// <summary>Пользовательские настройки приложения.</summary>
public sealed class AppSettings
{
    /// <summary>Тёмная тема; поле сохранено для совместимости.</summary>
    public string Theme { get; set; } = "Dark";

    /// <summary>
    /// Устаревший идентификатор цвета для совместимости. Интерфейс использует свою тёмную палитру.
    /// Поле сохранено для совместимости с форматом настроек/состояния.
    /// </summary>
    public string AccentColor { get; set; } = "Green";

    /// <summary>Стиль фона: единственный вариант — холодный.</summary>
    public string BackgroundStyle { get; set; } = "Cool";

    public NodeSortMode SortMode { get; set; } = NodeSortMode.SizeDescending;

    public GroupingMode GroupingMode { get; set; } = GroupingMode.None;

    public bool IncludeHidden { get; set; }

    public bool IncludeSystem { get; set; }

    public bool ConfirmDeletion { get; set; } = true;

    public bool UseRecycleBin { get; set; } = true;

    public int RecentDays { get; set; } = 30;

    // ScanDepth retained only for old state/test compatibility. Desktop always indexes all levels.
    public int ScanDepth { get; set; } = 2;
    public long RecentMinMegabytes { get; set; } = 100;
    public bool CacheEnabled { get; set; } = true;
    public bool RecursiveGrouping { get; set; }
    public bool ShowVolumeUsedShare { get; set; }
    public bool ShowParentShare { get; set; }
    public bool ShowDate { get; set; } = true;
    public bool ShowCount { get; set; }
    public List<SavedAnalysisFilter> SavedFilters { get; set; } = [];

    public string? LastScanPath { get; set; }

    public double WindowWidth { get; set; } = 1280;

    public double WindowHeight { get; set; } = 820;

    public bool WindowMaximized { get; set; }

    public bool ShowTreemap { get; set; } = true;

    public AppSettings Clone() { var clone = (AppSettings)MemberwiseClone(); clone.SavedFilters = SavedFilters.ToList(); return clone; }

    public void Normalize()
    {
        Theme = "Dark";

        // Сохраняем идентификаторы старого формата; UI не использует эти значения.
        AccentColor = "Green";
        BackgroundStyle = "Cool";

        SavedFilters ??= [];
        RecentMinMegabytes = Math.Clamp(RecentMinMegabytes, 0, 1000000000);
        RecentDays = Math.Clamp(RecentDays, 1, 3650);
        ScanDepth = ScanDepth <= 0 ? 2 : Math.Min(ScanDepth, 32);
        WindowWidth = Math.Clamp(WindowWidth, 900, 4000);
        WindowHeight = Math.Clamp(WindowHeight, 600, 3000);
    }
}

public sealed record SavedAnalysisFilter(string Name, Analysis.AnalysisMode Mode, int Days, long MinMegabytes, string Pattern = "");
