using System.Windows;
using System.Windows.Media;

namespace TileMap.Desktop.Theme;

/// <summary>
/// Шрифт приложения — Jost. Это перерисовка Futura 1927 года: строгая
/// геометрия, а кириллица в нём нарисована той же рукой, что и латиница,
/// поэтому переключение языка не меняет вид.
/// </summary>
public static class AppFonts
{
    /// <summary>Путь к шрифту внутри сборки: файлы лежат в Assets/Fonts.</summary>
    private const string Path = "./Assets/Fonts/#Jost";

    /// <summary>Семейство шрифта для XAML и для рисования текста на карте.</summary>
    public static FontFamily Family { get; } = new(new Uri("pack://application:,,,/"), Path);

    /// <summary>Обычное начертание.</summary>
    public static Typeface Regular { get; } = new(Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    /// <summary>Среднее начертание — подписи на карте.</summary>
    public static Typeface Medium { get; } = new(Family, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);

    /// <summary>Полужирное — заголовки.</summary>
    public static Typeface SemiBold { get; } = new(Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
}
