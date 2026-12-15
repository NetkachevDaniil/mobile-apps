using System.Windows.Media;

namespace SpaceTree.Desktop.Services;

/// <summary>
/// Национальная палитра «Цвета России — 2027» и базовые нейтральные цвета,
/// дополняющие её для интерфейса. Официальные оттенки:
/// Гвоздика Победы #DC052D, Амурский тигр #DF8E4C, Уральский малахит #005F53,
/// Синий Айвазовского #5E848C, Русская Арктика #D5E3EB.
/// </summary>
public static class RussiaPalette
{
    public static readonly Color Carnation = Color.FromRgb(0xDC, 0x05, 0x2D);
    public static readonly Color Tiger = Color.FromRgb(0xDF, 0x8E, 0x4C);
    public static readonly Color Malachite = Color.FromRgb(0x00, 0x5F, 0x53);
    public static readonly Color Aivazovsky = Color.FromRgb(0x5E, 0x84, 0x8C);
    public static readonly Color Arctic = Color.FromRgb(0xD5, 0xE3, 0xEB);

    /// <summary>Базовые цвета: снег, графит, туман и лёд.</summary>
    public static readonly Color Snow = Color.FromRgb(0xFF, 0xFF, 0xFF);
    public static readonly Color Graphite = Color.FromRgb(0x13, 0x20, 0x26);
    public static readonly Color Mist = Color.FromRgb(0xF2, 0xF6, 0xF8);
    public static readonly Color Ice = Color.FromRgb(0xC9, 0xD9, 0xE1);

    public static IReadOnlyList<Color> Main { get; } =
    [
        Carnation,
        Tiger,
        Malachite,
        Aivazovsky,
        Arctic
    ];

    public static IReadOnlyList<(string Name, Color Color)> Named { get; } =
    [
        ("Гвоздика Победы", Carnation),
        ("Амурский тигр", Tiger),
        ("Уральский малахит", Malachite),
        ("Синий Айвазовского", Aivazovsky),
        ("Русская Арктика", Arctic)
    ];

    public static Color GetAccent(string accent) => accent.ToLowerInvariant() switch
    {
        "red" => Carnation,
        "orange" => Tiger,
        "green" => Malachite,
        "arctic" => Arctic,
        "purple" => Aivazovsky,
        _ => Aivazovsky
    };

    public static string GetAccentName(string accent) => accent.ToLowerInvariant() switch
    {
        "red" => "Гвоздика Победы",
        "orange" => "Амурский тигр",
        "green" => "Уральский малахит",
        "arctic" => "Русская Арктика",
        _ => "Синий Айвазовского"
    };

    /// <summary>Возвращает белый или графитовый цвет в зависимости от яркости фона.</summary>
    public static Color Contrast(Color background) =>
        Luminance(background) > 0.58 ? Graphite : Snow;

    /// <summary>Смешивает два цвета: weight — доля foreground.</summary>
    public static Color Blend(Color foreground, Color background, double weight)
    {
        var ratio = Math.Clamp(weight, 0d, 1d);
        return Color.FromRgb(
            (byte)Math.Round(foreground.R * ratio + background.R * (1 - ratio)),
            (byte)Math.Round(foreground.G * ratio + background.G * (1 - ratio)),
            (byte)Math.Round(foreground.B * ratio + background.B * (1 - ratio)));
    }

    public static double Luminance(Color color) =>
        (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255d;

    public static SolidColorBrush Brush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
