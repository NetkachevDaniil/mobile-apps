using System.Windows;
using System.Windows.Media;
using SpaceTree.Core.Settings;

namespace SpaceTree.Desktop.Services;

/// <summary>
/// Применение светлой темы к ресурсам приложения.
/// Тёмная тема удалена по требованию — интерфейс всегда светлый.
/// </summary>
public static class ThemeManager
{
    private sealed record Palette(
        Color Window,
        Color Panel,
        Color PanelAlt,
        Color Text,
        Color Subtle,
        Color Border,
        Color Track,
        Color Accent,
        Color AccentSoft,
        Color AccentText,
        Color Danger,
        Color Success,
        Color Warning,
        Color Folder,
        Color File);

    public static void Apply(AppSettings settings)
    {
        if (Application.Current is null)
        {
            return;
        }

        var palette = BuildPalette(settings);
        Set("WindowBackgroundBrush", palette.Window);
        Set("PanelBrush", palette.Panel);
        Set("PanelAltBrush", palette.PanelAlt);
        Set("TextBrush", palette.Text);
        Set("SubtleTextBrush", palette.Subtle);
        Set("BorderBrush", palette.Border);
        Set("BarTrackBrush", palette.Track);
        Set("BarFillBrush", palette.Accent);
        Set("AccentBrush", palette.Accent);
        Set("AccentSoftBrush", palette.AccentSoft);
        Set("AccentTextBrush", palette.AccentText);
        Set("DangerBrush", palette.Danger);
        Set("SuccessBrush", palette.Success);
        Set("WarningBrush", palette.Warning);
        Set("FolderBrush", palette.Folder);
        Set("FileBrush", palette.File);

        SetSystem(SystemColors.WindowBrushKey, palette.Panel);
        SetSystem(SystemColors.WindowTextBrushKey, palette.Text);
        SetSystem(SystemColors.ControlBrushKey, palette.PanelAlt);
        SetSystem(SystemColors.ControlTextBrushKey, palette.Text);
        SetSystem(SystemColors.ControlLightBrushKey, palette.Border);
        SetSystem(SystemColors.ControlDarkBrushKey, palette.Border);
        SetSystem(SystemColors.HighlightBrushKey, palette.Accent);
        SetSystem(SystemColors.HighlightTextBrushKey, palette.AccentText);
        SetSystem(SystemColors.InactiveSelectionHighlightBrushKey, palette.AccentSoft);
        SetSystem(SystemColors.InactiveSelectionHighlightTextBrushKey, palette.Text);
        SetSystem(SystemColors.GrayTextBrushKey, palette.Subtle);
        SetSystem(SystemColors.MenuBrushKey, palette.Panel);
        SetSystem(SystemColors.MenuBarBrushKey, palette.Panel);
        SetSystem(SystemColors.MenuTextBrushKey, palette.Text);
        SetSystem(SystemColors.MenuHighlightBrushKey, palette.Accent);
        SetSystem(SystemColors.AppWorkspaceBrushKey, palette.Window);
        SetSystem(SystemColors.ScrollBarBrushKey, palette.PanelAlt);
        SetSystem(SystemColors.ActiveBorderBrushKey, palette.Border);
        SetSystem(SystemColors.InactiveBorderBrushKey, palette.Border);
    }

    public static Color GetAccentColor(string accent) => RussiaPalette.GetAccent(accent);

    private static Palette BuildPalette(AppSettings settings)
    {
        // Единственная тема: холодный фон + уральский малахит.
        _ = settings;
        var accent = RussiaPalette.Malachite;
        var accentText = RussiaPalette.Contrast(accent);

        var surface = new Surface(
            Color.FromRgb(0xEE, 0xF5, 0xF9),
            Color.FromRgb(0xFB, 0xFD, 0xFF),
            Color.FromRgb(0xE1, 0xEE, 0xF5),
            Color.FromRgb(0x10, 0x26, 0x31),
            Color.FromRgb(0x55, 0x70, 0x7C),
            Color.FromRgb(0xCD, 0xDF, 0xE8),
            Color.FromRgb(0xDC, 0xEA, 0xF1));

        return new Palette(
            surface.Window,
            surface.Panel,
            surface.PanelAlt,
            surface.Text,
            surface.Subtle,
            surface.Border,
            surface.Track,
            accent,
            RussiaPalette.Blend(accent, surface.Panel, 0.16),
            accentText,
            RussiaPalette.Carnation,
            RussiaPalette.Malachite,
            RussiaPalette.Tiger,
            Color.FromRgb(0xD9, 0x9A, 0x45),
            RussiaPalette.Blend(RussiaPalette.Aivazovsky, surface.Subtle, 0.55));
    }

    private sealed record Surface(
        Color Window,
        Color Panel,
        Color PanelAlt,
        Color Text,
        Color Subtle,
        Color Border,
        Color Track);

    private static void Set(string key, Color color)
    {
        Application.Current!.Resources[key] = RussiaPalette.Brush(color);
    }

    private static void SetSystem(ResourceKey key, Color color)
    {
        Application.Current!.Resources[key] = RussiaPalette.Brush(color);
    }
}
