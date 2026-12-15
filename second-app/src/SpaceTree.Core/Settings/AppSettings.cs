using SpaceTree.Core.Grouping;
using SpaceTree.Core.Sorting;

namespace SpaceTree.Core.Settings;

/// <summary>Пользовательские настройки приложения.</summary>
public sealed class AppSettings
{
    /// <summary>Светлая или тёмная тема.</summary>
    public string Theme { get; set; } = "Light";

    /// <summary>
    /// Цветовой акцент: единственный вариант — уральский малахит.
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

    public int ScanDepth { get; set; } = 2;

    public string? LastScanPath { get; set; }

    public double WindowWidth { get; set; } = 1280;

    public double WindowHeight { get; set; } = 820;

    public bool WindowMaximized { get; set; }

    public bool ShowTreemap { get; set; } = true;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();

    public void Normalize()
    {
        Theme = string.Equals(Theme, "Dark", StringComparison.OrdinalIgnoreCase) ? "Dark" : "Light";

        // Единственный поддерживаемый вариант: холодный фон + уральский малахит.
        AccentColor = "Green";
        BackgroundStyle = "Cool";

        RecentDays = Math.Clamp(RecentDays, 1, 3650);
        ScanDepth = ScanDepth <= 0 ? 2 : Math.Min(ScanDepth, 32);
        WindowWidth = Math.Clamp(WindowWidth, 900, 4000);
        WindowHeight = Math.Clamp(WindowHeight, 600, 3000);
    }
}
