using System.Windows;
using System.Windows.Media;

namespace TileMap.Desktop.Theme;

/// <summary>
/// Векторные значки. Рисунки заданы в сетке 24×24 и заливаются цветом интерфейса,
/// поэтому значки остаются резкими на любом масштабе экрана.
/// Никаких эмодзи и картинок — только геометрия.
/// </summary>
public static class Icons
{
    /// <summary>Плюс — приблизить.</summary>
    public const string Plus = "M10.6 4h2.8v6.6H20v2.8h-6.6V20h-2.8v-6.6H4v-2.8h6.6z";

    /// <summary>Минус — отдалить.</summary>
    public const string Minus = "M4 10.6h16v2.8H4z";

    /// <summary>Метка-булавка.</summary>
    public const string Pin =
        "M12 2C8.7 2 6 4.7 6 8c0 4.6 6 12 6 12s6-7.4 6-12c0-3.3-2.7-6-6-6z" +
        "M12 10.4A2.4 2.4 0 1 1 12 5.6a2.4 2.4 0 0 1 0 4.8z";

    /// <summary>Линейка с делениями.</summary>
    public const string Ruler =
        "M2 8.6h20v6.8H2z" +
        "M5 12h1.6v3.4H5zM8.3 12h1.6v3.4H8.3zM11.6 12h1.6v3.4h-1.6z" +
        "M14.9 12h1.6v3.4h-1.6zM18.2 12h1.6v3.4h-1.6z";

    /// <summary>Слои — выбор подложки.</summary>
    public const string Layers =
        "M12 3 2 8.6 12 14.2l10-5.6z" +
        "M12 16.4 4.3 12.1 2 13.4 12 19l10-5.6-2.3-1.3z";

    /// <summary>Ползунки — настройки.</summary>
    public const string Tune =
        "M3 7.4h7.4v1.7H3zM11.2 5.1h3.3v6.3h-3.3zM15.6 7.4H21v1.7h-5.4z" +
        "M3 15.4h2.7v1.7H3zM6.9 13.1h3.3v6.3H6.9zM11.3 15.4H21v1.7H11.3z";

    /// <summary>Фотоаппарат — импорт фотографий.</summary>
    public const string Camera =
        "M3.4 7.4h3.3L8.4 5h7.2l1.7 2.4h3.3v11.2H3.4z" +
        "M12 9.6A3.2 3.2 0 1 1 11.99 9.6z";

    /// <summary>Глаз — показать объекты.</summary>
    public const string Eye =
        "M12 5.2C7.4 5.2 3.6 8.8 2 12c1.6 3.2 5.4 6.8 10 6.8s8.4-3.6 10-6.8c-1.6-3.2-5.4-6.8-10-6.8z" +
        "M12 8.3A3.7 3.7 0 1 1 11.99 8.3z";

    /// <summary>Перечёркнутый глаз — объекты скрыты.</summary>
    public const string EyeOff =
        "M12 5.2C7.4 5.2 3.6 8.8 2 12c1.6 3.2 5.4 6.8 10 6.8s8.4-3.6 10-6.8c-1.6-3.2-5.4-6.8-10-6.8z" +
        "M12 8.3A3.7 3.7 0 1 1 11.99 8.3z" +
        "M4.6 19.4 19.4 4.6l1.5 1.5L6.1 20.9z";

    /// <summary>Крестик — закрыть.</summary>
    public const string Close =
        "M6.2 4.8 4.8 6.2 10.6 12 4.8 17.8l1.4 1.4L12 13.4l5.8 5.8 1.4-1.4L13.4 12l5.8-5.8-1.4-1.4L12 10.6z";

    /// <summary>Стрелка вправо — раскрыть строку.</summary>
    public const string ChevronRight = "M9.3 5.6 7.9 7l5 5-5 5 1.4 1.4 6.4-6.4z";

    /// <summary>Стрелка влево — закрыть панель.</summary>
    public const string ChevronLeft = "M14.7 5.6 16.1 7l-5 5 5 5-1.4 1.4L8.3 12z";

    /// <summary>Корзина — удалить.</summary>
    public const string Trash =
        "M9.2 3h5.6l1 2h4.2v2.2H4V5h4.2z" +
        "M5.6 8.4h12.8l-1 12.2H6.6z";

    /// <summary>Галочка — подтвердить.</summary>
    public const string Check = "M9.2 16.4 4.8 12 3.4 13.4l5.8 5.8L20.6 8.2 19.2 6.8z";

    /// <summary>Прицел — показать, где я.</summary>
    public const string Crosshair =
        "M11 2h2v3.1h-2zM11 18.9h2V22h-2zM2 11h3.1v2H2zM18.9 11H22v2h-3.1z" +
        "M12 6.4A5.6 5.6 0 1 1 11.99 6.4z" +
        "M12 9.3a2.7 2.7 0 1 1-.01 0z";

    /// <summary>Диск — сохранить.</summary>
    public const string Save =
        "M4 4h12.2L20 7.8V20H4z" +
        "M7 4h8.4v5.2H7z" +
        "M7.6 13.2h8.8V20H7.6z";

    /// <summary>Папка — открыть.</summary>
    public const string Folder =
        "M3 5.4h6.2l2 2.4H21V19H3z";

    /// <summary>Геометрия значка по имени. Разбор кэшируется.</summary>
    public static Geometry Geometry(string pathData)
    {
        if (!Cache.TryGetValue(pathData, out Geometry? geometry))
        {
            geometry = System.Windows.Media.Geometry.Parse(pathData);
            geometry.Freeze();
            Cache[pathData] = geometry;
        }

        return geometry;
    }

    /// <summary>Готовый значок нужного размера и цвета.</summary>
    public static System.Windows.Shapes.Path Make(string pathData, double size, Brush fill)
    {
        return new System.Windows.Shapes.Path
        {
            Data = Geometry(pathData),
            Fill = fill,
            Stretch = Stretch.Uniform,
            Width = size,
            Height = size,
            SnapsToDevicePixels = true,
        };
    }

    private static readonly Dictionary<string, Geometry> Cache = [];
}
