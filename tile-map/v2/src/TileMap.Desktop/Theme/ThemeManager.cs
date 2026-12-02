using System.Windows;
using System.Windows.Media;
using TileMap.Core.Settings;

namespace TileMap.Desktop.Theme;

/// <summary>
/// Переключение темы: меняет палитру и подставляет кисти в ресурсы окна.
/// Все стили в Styles.xaml берут цвета через DynamicResource, поэтому
/// интерфейс перекрашивается сразу, без перезапуска.
/// </summary>
public static class ThemeManager
{
    /// <summary>Применяет тему ко всему приложению.</summary>
    public static void Apply(AppTheme theme)
    {
        Palette.Use(theme);

        if (Application.Current is not { } application)
        {
            return;
        }

        Palette palette = Palette.Current;
        ResourceDictionary resources = application.Resources;

        resources["Brush.Window"] = Palette.Brush(palette.Window);
        resources["Brush.Surface"] = Palette.Brush(palette.Surface);
        resources["Brush.SurfaceHover"] = Palette.Brush(palette.SurfaceHover);
        resources["Brush.SurfaceActive"] = Palette.Brush(palette.SurfaceActive);
        resources["Brush.Line"] = Palette.Brush(palette.Line);
        resources["Brush.Text"] = Palette.Brush(palette.Text);
        resources["Brush.Muted"] = Palette.Brush(palette.Muted);
        resources["Brush.Accent"] = Palette.Brush(palette.Accent);
        resources["Brush.AccentText"] = Palette.Brush(palette.AccentText);
        resources["Brush.Backdrop"] = Palette.Brush(palette.MapBackdrop);
    }

    /// <summary>Цвет текста текущей палитры — для значков.</summary>
    public static SolidColorBrush TextBrush => Palette.Brush(Palette.Current.Text);

    /// <summary>Цвет подписи второго плана — для неактивных значков.</summary>
    public static SolidColorBrush MutedBrush => Palette.Brush(Palette.Current.Muted);

    /// <summary>Цвет на акцентном фоне — для значков активных кнопок.</summary>
    public static SolidColorBrush AccentTextBrush => Palette.Brush(Palette.Current.AccentText);
}
