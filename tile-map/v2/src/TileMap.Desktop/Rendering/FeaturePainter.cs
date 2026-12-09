using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TileMap.Core.Geo;
using TileMap.Core.Maps;
using TileMap.Core.Rendering;
using TileMap.Desktop.Localization;
using TileMap.Desktop.Theme;

namespace TileMap.Desktop.Rendering;

/// <summary>
/// Рисование объектов поверх карты: метки, линии с подписью длины, фотографии
/// и линия, которую пользователь рисует прямо сейчас.
/// </summary>
public static class FeaturePainter
{
    /// <summary>С какого уровня подписывать метки, чтобы не было тесно.</summary>
    private const double LabelZoom = 12.5;

    /// <summary>Рисует объекты карты и строящуюся линию.</summary>
    public static void Draw(
        DrawingContext context,
        MapCamera camera,
        IReadOnlyList<MapFeature> features,
        bool showFeatures,
        string? selectedId,
        IReadOnlyList<GeoPoint> draft,
        double pixelsPerDip)
    {
        Palette palette = Palette.Current;

        if (showFeatures)
        {
            foreach (MapFeature feature in features)
            {
                bool selected = feature.Id == selectedId;

                switch (feature)
                {
                    case MapPolyline route:
                        DrawRoute(context, camera, route, selected, palette, pixelsPerDip);
                        break;
                    case MapMarker marker:
                        DrawMarker(context, camera, marker, selected, palette, pixelsPerDip);
                        break;
                    case MapPhoto photo:
                        DrawPhoto(context, camera, photo, selected, palette, pixelsPerDip);
                        break;
                }
            }
        }

        if (draft.Count > 0)
        {
            DrawDraft(context, camera, draft, palette, pixelsPerDip);
        }
    }

    /// <summary>Линия маршрута с подписью длины посередине.</summary>
    private static void DrawRoute(
        DrawingContext context,
        MapCamera camera,
        MapPolyline route,
        bool selected,
        Palette palette,
        double pixelsPerDip)
    {
        if (route.Points.Count < 2)
        {
            return;
        }

        StreamGeometry geometry = new();
        using (StreamGeometryContext path = geometry.Open())
        {
            path.BeginFigure(ToPoint(camera.ToScreen(route.Points[0])), isFilled: false, isClosed: false);
            for (int index = 1; index < route.Points.Count; index++)
            {
                path.LineTo(ToPoint(camera.ToScreen(route.Points[index])), isStroked: true, isSmoothJoin: false);
            }
        }

        geometry.Freeze();

        Color color = ParseColor(route.Stroke) ?? palette.Route;
        Pen outline = MakePen(Color.FromArgb(0x55, 0x00, 0x00, 0x00), selected ? 8 : 7);
        Pen line = MakePen(color, selected ? 4 : 3);

        context.DrawGeometry(null, outline, geometry);
        context.DrawGeometry(null, line, geometry);

        DrawChip(
            context,
            ToPoint(camera.ToScreen(route.Middle)),
            GeoDistance.Format(route.LengthMeters, Loc.IsRussian),
            palette,
            pixelsPerDip);
    }

    /// <summary>
    /// Точка «Вы здесь»: синий кружок с белым кольцом и ореолом. Её всегда
    /// видно, даже когда обычные подписи ещё скрыты из-за мелкого масштаба.
    /// </summary>
    private static void DrawUserLocation(
        DrawingContext context,
        MapCamera camera,
        MapMarker marker,
        Palette palette,
        double pixelsPerDip)
    {
        Point point = ToPoint(camera.ToScreen(marker.Location));
        SolidColorBrush haloTint = Palette.Brush(Color.FromArgb(0x33, LocationBlue.R, LocationBlue.G, LocationBlue.B));

        context.DrawEllipse(haloTint, null, point, 15, 15);
        context.DrawEllipse(Palette.Brush(Colors.White), null, point, 8.5, 8.5);
        context.DrawEllipse(Palette.Brush(LocationBlue), null, point, 5.5, 5.5);

        // Координаты рядом: видно, в какую именно точку попал поиск.
        if (camera.Zoom >= LabelZoom)
        {
            DrawChip(context, point, marker.Location.ToDisplayString(), palette, pixelsPerDip);
        }
    }

    /// <summary>Цвет точки «Вы здесь»: один и тот же на светлой и тёмной карте.</summary>
    private static readonly Color LocationBlue = Color.FromRgb(0x1E, 0x74, 0xE8);

    /// <summary>Метка: точка с белой окантовкой и подписью рядом.</summary>
    private static void DrawMarker(
        DrawingContext context,
        MapCamera camera,
        MapMarker marker,
        bool selected,
        Palette palette,
        double pixelsPerDip)
    {
        if (marker.IsUserLocation)
        {
            DrawUserLocation(context, camera, marker, palette, pixelsPerDip);
            return;
        }

        Point point = ToPoint(camera.ToScreen(marker.Location));
        double radius = selected ? 8.5 : 6.5;

        context.DrawEllipse(Palette.Brush(palette.Surface), null, point, radius + 2.5, radius + 2.5);
        context.DrawEllipse(Palette.Brush(palette.Accent), null, point, radius, radius);

        if (selected)
        {
            context.DrawEllipse(null, MakePen(palette.Accent, 1.6), point, radius + 6, radius + 6);
        }

        if (camera.Zoom >= LabelZoom && !string.IsNullOrWhiteSpace(marker.Name))
        {
            DrawChip(context, point, marker.Name, palette, pixelsPerDip);
        }
    }

    /// <summary>Фотография: квадратик со значком кадра.</summary>
    private static void DrawPhoto(
        DrawingContext context,
        MapCamera camera,
        MapPhoto photo,
        bool selected,
        Palette palette,
        double pixelsPerDip)
    {
        Point point = ToPoint(camera.ToScreen(photo.Location));
        Rect box = new(point.X - 10, point.Y - 10, 20, 20);

        context.DrawRoundedRectangle(
            Palette.Brush(palette.Surface),
            MakePen(selected ? palette.Accent : palette.Muted, selected ? 2 : 1.4),
            box,
            4,
            4);

        SolidColorBrush ink = Palette.Brush(palette.Accent);
        StreamGeometry hill = new();
        using (StreamGeometryContext path = hill.Open())
        {
            path.BeginFigure(new Point(box.X + 4, box.Bottom - 4), isFilled: true, isClosed: true);
            path.LineTo(new Point(box.X + 9, box.Y + 8), isStroked: true, isSmoothJoin: false);
            path.LineTo(new Point(box.X + 15, box.Bottom - 4), isStroked: true, isSmoothJoin: false);
        }

        hill.Freeze();
        context.DrawGeometry(ink, null, hill);
        context.DrawEllipse(ink, null, new Point(box.X + 14.5, box.Y + 6.5), 1.6, 1.6);

        if (camera.Zoom >= LabelZoom)
        {
            DrawChip(context, point, photo.Name, palette, pixelsPerDip);
        }
    }

    /// <summary>Линия, которую рисуют прямо сейчас: точки и текущая длина.</summary>
    private static void DrawDraft(
        DrawingContext context,
        MapCamera camera,
        IReadOnlyList<GeoPoint> draft,
        Palette palette,
        double pixelsPerDip)
    {
        Pen pen = MakePen(palette.Accent, 2.4);
        pen.DashStyle = new DashStyle([4, 3], 0);

        for (int index = 1; index < draft.Count; index++)
        {
            context.DrawLine(pen, ToPoint(camera.ToScreen(draft[index - 1])), ToPoint(camera.ToScreen(draft[index])));
        }

        foreach (GeoPoint point in draft)
        {
            Point screen = ToPoint(camera.ToScreen(point));
            context.DrawEllipse(Palette.Brush(palette.Accent), MakePen(palette.Surface, 2), screen, 5, 5);
        }

        if (draft.Count > 1)
        {
            Point last = ToPoint(camera.ToScreen(draft[^1]));
            DrawChip(context, last, GeoDistance.Format(GeoDistance.PolylineMeters(draft), Loc.IsRussian), palette, pixelsPerDip);
        }
    }

    /// <summary>Плашка с текстом над точкой.</summary>
    private static void DrawChip(
        DrawingContext context,
        Point anchor,
        string text,
        Palette palette,
        double pixelsPerDip)
    {
        FormattedText formatted = new(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            AppFonts.Medium,
            11.5,
            Palette.Brush(palette.Text),
            pixelsPerDip);

        double width = formatted.Width + 12;
        double height = formatted.Height + 5;
        Rect box = new(anchor.X - (width / 2), anchor.Y - height - 12, width, height);

        context.DrawRoundedRectangle(Palette.Brush(palette.Surface), MakePen(palette.Line, 1), box, 5, 5);
        context.DrawText(formatted, new Point(box.X + 6, box.Y + 2));
    }

    /// <summary>Кисть цвета из записи «#RRGGBB»; при ошибке — <c>null</c>.</summary>
    public static Color? ParseColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return null;
        }

        string digits = hex.TrimStart('#');
        if (digits.Length != 6 ||
            !int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value))
        {
            return null;
        }

        return Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    private static Pen MakePen(Color color, double thickness)
    {
        Pen pen = new(Palette.Brush(color), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };

        return pen;
    }

    private static Point ToPoint((double X, double Y) pair) => new(pair.X, pair.Y);
}
