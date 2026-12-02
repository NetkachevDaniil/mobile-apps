using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TileMap.Core.Geo;
using TileMap.Core.Rendering;
using TileMap.Desktop.Theme;

namespace TileMap.Desktop.Rendering;

/// <summary>
/// Обводит зону, где поставщик реально отдаёт карту. Граница приблизительная,
/// но сразу видно, за какой линией начнутся пустые квадраты.
/// </summary>
public static class CoveragePainter
{
    /// <summary>Рисует контур зоны покрытия поверх подложки.</summary>
    /// <param name="context">Полотно окна.</param>
    /// <param name="camera">Камера карты.</param>
    /// <param name="outline">Точки контура: широта и долгота.</param>
    /// <param name="caption">Подпись у контура; пусто — без подписи.</param>
    public static void Draw(DrawingContext context, MapCamera camera, IReadOnlyList<GeoPoint> outline, string caption)
    {
        if (outline.Count < 3)
        {
            return;
        }

        Point[] screen = new Point[outline.Count];
        for (int index = 0; index < outline.Count; index++)
        {
            (double x, double y) = camera.ToScreen(outline[index]);
            screen[index] = new Point(x, y);
        }

        SolidColorBrush brush = Palette.Brush(Palette.Current.Accent);
        Pen pen = new(brush, 2.5)
        {
            DashStyle = new DashStyle([7, 4], 0),
            LineJoin = PenLineJoin.Round,
        };

        StreamGeometry geometry = new();
        using (StreamGeometryContext path = geometry.Open())
        {
            path.BeginFigure(screen[0], isFilled: false, isClosed: true);
            path.PolyLineTo(screen[1..], isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();

        // Тёмная подложка: на светлой карте и на снимках линия остаётся видимой.
        Pen halo = new(Palette.Brush(Color.FromRgb(0x1B, 0x1D, 0x21)), 4.5)
        {
            // Тот же пунктир: иначе обводка сливается в сплошную тёмную линию.
            DashStyle = new DashStyle([7, 4], 0),
            LineJoin = PenLineJoin.Round,
        };

        context.DrawGeometry(null, halo, geometry);
        context.DrawGeometry(null, pen, geometry);

        DrawCaption(context, camera, screen, caption, brush);
    }

    /// <summary>
    /// Плашка внизу карты: «здесь этой карты нет». Без неё пустые квадраты
    /// выглядят как поломка, а не как граница покрытия.
    /// </summary>
    /// <param name="context">Полотно окна.</param>
    /// <param name="camera">Камера карты.</param>
    /// <param name="text">Что написать.</param>
    public static void DrawNotice(DrawingContext context, MapCamera camera, string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        FormattedText formatted = new(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(AppFonts.Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            13,
            Palette.Brush(Colors.White),
            1.0);

        const double PaddingX = 14;
        const double PaddingY = 8;
        double width = formatted.Width + (PaddingX * 2);
        double height = formatted.Height + (PaddingY * 2);
        double left = Math.Max(12, (camera.Width - width) / 2);

        // Внизу по центру: верхнюю полосу занимают кнопки и плашка карты.
        const double BottomMargin = 74;
        double top = Math.Max(12, camera.Height - height - BottomMargin);

        Rect pill = new(left, top, width, height);
        context.DrawRoundedRectangle(
            Palette.Brush(Color.FromArgb(0xE0, 0x1B, 0x1D, 0x21)),
            null,
            pill,
            height / 2,
            height / 2);

        context.DrawText(formatted, new Point(left + PaddingX, top + PaddingY));
    }

    /// <summary>Подпись ставится у верхней видимой точки контура.</summary>
    private static void DrawCaption(
        DrawingContext context,
        MapCamera camera,
        Point[] screen,
        string caption,
        Brush brush)
    {
        if (string.IsNullOrEmpty(caption))
        {
            return;
        }

        Point? anchor = null;
        foreach (Point point in screen)
        {
            bool visible = point.X > 40 && point.X < camera.Width - 40 && point.Y > 40 && point.Y < camera.Height - 40;
            if (!visible)
            {
                continue;
            }

            if (anchor is null || point.Y < anchor.Value.Y)
            {
                anchor = point;
            }
        }

        if (anchor is not { } place)
        {
            return;
        }

        FormattedText text = new(
            caption,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(AppFonts.Family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            12,
            brush,
            1.0);

        context.DrawText(text, new Point(place.X + 8, place.Y + 6));
    }
}
