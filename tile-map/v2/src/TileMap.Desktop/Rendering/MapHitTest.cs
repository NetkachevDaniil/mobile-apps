using System.Windows;
using TileMap.Core.Geo;
using TileMap.Core.Maps;
using TileMap.Core.Rendering;

namespace TileMap.Desktop.Rendering;

/// <summary>
/// Поиск объекта под курсором. Нужен, чтобы касание метки открывало карточку,
/// а не ставило новую метку поверх.
/// </summary>
public static class MapHitTest
{
    /// <summary>Насколько близко нужно попасть в объект, пикселей.</summary>
    private const double MarkerRadius = 13;
    private const double LineRadius = 8;

    /// <summary>Идентификатор объекта под точкой или <c>null</c>.</summary>
    public static string? Find(MapCamera camera, IReadOnlyList<MapFeature> features, Point screen)
    {
        // Просматриваем сверху вниз: последний нарисованный объект важнее.
        for (int index = features.Count - 1; index >= 0; index--)
        {
            if (IsHit(camera, features[index], screen))
            {
                return features[index].Id;
            }
        }

        return null;
    }

    private static bool IsHit(MapCamera camera, MapFeature feature, Point screen)
    {
        switch (feature)
        {
            case MapMarker marker:
                return Distance(camera.ToScreen(marker.Location), screen) <= MarkerRadius;
            case MapPhoto photo:
                return Distance(camera.ToScreen(photo.Location), screen) <= MarkerRadius;
            case MapPolyline line:
                return HitLine(camera, line, screen);
            default:
                return false;
        }
    }

    private static bool HitLine(MapCamera camera, MapPolyline line, Point screen)
    {
        for (int index = 1; index < line.Points.Count; index++)
        {
            (double x1, double y1) = camera.ToScreen(line.Points[index - 1]);
            (double x2, double y2) = camera.ToScreen(line.Points[index]);

            if (DistanceToSegment(screen, new Point(x1, y1), new Point(x2, y2)) <= LineRadius)
            {
                return true;
            }
        }

        return false;
    }

    private static double Distance((double X, double Y) point, Point target) =>
        Math.Sqrt(Math.Pow(point.X - target.X, 2) + Math.Pow(point.Y - target.Y, 2));

    private static double DistanceToSegment(Point point, Point start, Point end)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double length = (dx * dx) + (dy * dy);

        if (length < 0.0001)
        {
            return (point - start).Length;
        }

        double t = Math.Clamp((((point.X - start.X) * dx) + ((point.Y - start.Y) * dy)) / length, 0, 1);
        Point nearest = new(start.X + (t * dx), start.Y + (t * dy));
        return (point - nearest).Length;
    }
}
