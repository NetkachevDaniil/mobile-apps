using System.Windows.Media;
using TileMap.Core.Settings;

namespace TileMap.Desktop.Theme;

/// <summary>
/// Цвета оформления. Светлая тема — белые панели на тёплом светлом фоне,
/// тёмная — графит. Акцент один, поэтому интерфейс выглядит спокойно.
/// </summary>
public sealed class Palette
{
    /// <summary>Фон окна вокруг карты и панелей.</summary>
    public required Color Window { get; init; }

    /// <summary>Фон панелей и кнопок.</summary>
    public required Color Surface { get; init; }

    /// <summary>Подсветка кнопки под курсором.</summary>
    public required Color SurfaceHover { get; init; }

    /// <summary>Нажатая кнопка и выбранный элемент.</summary>
    public required Color SurfaceActive { get; init; }

    /// <summary>Тонкие рамки и разделители.</summary>
    public required Color Line { get; init; }

    /// <summary>Основной текст.</summary>
    public required Color Text { get; init; }

    /// <summary>Подписи второго плана.</summary>
    public required Color Muted { get; init; }

    /// <summary>Акцент: выбранный инструмент, ссылки, метки.</summary>
    public required Color Accent { get; init; }

    /// <summary>Текст на акцентном фоне.</summary>
    public required Color AccentText { get; init; }

    /// <summary>Фон там, где тайл ещё не загрузился.</summary>
    public required Color MapBackdrop { get; init; }

    /// <summary>Цвет линии маршрута, если в объекте не задан свой.</summary>
    public required Color Route { get; init; }

    /// <summary>
    /// Затемнение поверх тайлов. В тёмной теме светлая карта иначе бьёт по глазам,
    /// поэтому она чуть приглушается; в светлой темы затемнения нет.
    /// </summary>
    public required Color MapVeil { get; init; }

    /// <summary>Светлая тема.</summary>
    public static Palette Light { get; } = new()
    {
        Window = Color.FromRgb(0xF3, 0xF2, 0xEF),
        Surface = Colors.White,
        SurfaceHover = Color.FromRgb(0xEF, 0xEE, 0xEA),
        SurfaceActive = Color.FromRgb(0xE2, 0xE0, 0xDA),
        Line = Color.FromRgb(0xDB, 0xD9, 0xD3),
        Text = Color.FromRgb(0x1B, 0x1D, 0x21),
        Muted = Color.FromRgb(0x6C, 0x71, 0x76),
        Accent = Color.FromRgb(0x1F, 0x6F, 0xEB),
        AccentText = Colors.White,
        MapBackdrop = Color.FromRgb(0xE7, 0xE5, 0xE0),
        Route = Color.FromRgb(0x1F, 0x6F, 0xEB),
        MapVeil = Color.FromArgb(0x00, 0x00, 0x00, 0x00),
    };

    /// <summary>Тёмная тема.</summary>
    public static Palette Dark { get; } = new()
    {
        Window = Color.FromRgb(0x10, 0x12, 0x16),
        Surface = Color.FromRgb(0x1A, 0x1D, 0x22),
        SurfaceHover = Color.FromRgb(0x23, 0x26, 0x2C),
        SurfaceActive = Color.FromRgb(0x2B, 0x2F, 0x36),
        Line = Color.FromRgb(0x2E, 0x32, 0x3A),
        Text = Color.FromRgb(0xE9, 0xEA, 0xEC),
        Muted = Color.FromRgb(0x93, 0x9A, 0xA4),
        Accent = Color.FromRgb(0x5B, 0x8D, 0xFF),
        AccentText = Color.FromRgb(0x0E, 0x11, 0x16),
        MapBackdrop = Color.FromRgb(0x0C, 0x0E, 0x11),
        Route = Color.FromRgb(0x5B, 0x8D, 0xFF),

        // Карту не приглушаем совсем: на затемнённых тайлах не читаются подписи.
        MapVeil = Color.FromArgb(0x0A, 0x0C, 0x0E, 0x11),
    };

    /// <summary>Текущая палитра приложения.</summary>
    public static Palette Current { get; private set; } = Light;

    /// <summary>Тема сменилась — карту надо перерисовать.</summary>
    public static event EventHandler? Changed;

    /// <summary>Переключает палитру по выбранной теме.</summary>
    public static void Use(AppTheme theme)
    {
        Current = theme == AppTheme.Dark ? Dark : Light;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Замороженная кисть — её можно рисовать из любого места.</summary>
    public static SolidColorBrush Brush(Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>Кисть текущей палитры по имени цвета.</summary>
    public SolidColorBrush Make(Color color) => Brush(color);
}
