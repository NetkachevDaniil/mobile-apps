using System.Windows;
using System.Windows.Media;
using TileMap.Core.Geo;
using TileMap.Core.Rendering;
using TileMap.Core.Tiles;
using TileMap.Desktop.Services;
using TileMap.Desktop.Theme;

namespace TileMap.Desktop.Rendering;

/// <summary>
/// Рисование подложки: квадраты тайлов, сетка и «заплатки» вместо ещё
/// не загруженных тайлов. Пока нужный тайл не пришёл, показывается его
/// родитель — карта размывается, но не рассыпается на пустые клетки.
/// </summary>
public static class TilePainter
{
    /// <summary>Сколько уровней вверх искать готовый тайл.</summary>
    private const int MaxAncestorLevels = 4;

    /// <summary>Рисует все видимые тайлы.</summary>
    public static void Draw(
        DrawingContext context,
        MapCamera camera,
        TileImageCache tiles,
        TileStore store,
        string language,
        bool showGrid,
        Color backdrop,
        Color veil,
        TileImageCache? overlay = null,
        TileStore? overlayStore = null)
    {
        context.DrawRectangle(Palette.Brush(backdrop), null, new Rect(0, 0, camera.Width, camera.Height));

        // У эллипсоидального Меркатора (Яндекс) строки не совпадают с нашей
        // сеткой на долю тайла: поднимаем всю подложку, иначе место уезжает.
        double shift = store.Source.ProjectionShift(camera.Center.Latitude, camera.RenderZoom);
        bool lifted = shift > 0.0001;

        if (lifted)
        {
            context.PushClip(new RectangleGeometry(new Rect(0, 0, camera.Width, camera.Height)));
        }

        foreach (TileIndex tile in VisibleTiles(camera, lifted))
        {
            Rect rect = ScreenRect(camera, tile);

            if (tiles.TryGet(tile) is { } image)
            {
                context.DrawImage(image, Inflate(Lift(rect, shift)));
                DrawOverlay(context, overlay, overlayStore, tile, rect, shift, language);
                continue;
            }

            tiles.Request(store, tile, language);
            DrawFromAncestor(context, camera, tiles, tile, rect, shift);
        }

        if (lifted)
        {
            context.Pop();
        }

        if (veil.A > 0)
        {
            // Тёмная тема: приглушаем светлую карту, иначе она бьёт по глазам.
            context.DrawRectangle(Palette.Brush(veil), null, new Rect(0, 0, camera.Width, camera.Height));
        }

        if (showGrid)
        {
            DrawGrid(context, camera);
        }
    }

    /// <summary>
    /// Прямоугольник тайла на экране. Считается по долям мира, поэтому
    /// работает и для тайлов другого уровня.
    /// </summary>
    public static Rect ScreenRect(MapCamera camera, TileIndex tile) =>
        ScreenRect(camera, tile.X, tile.Y, tile.Zoom);

    private static Rect ScreenRect(MapCamera camera, int x, int y, int zoom)
    {
        int renderZoom = camera.RenderZoom;
        double world = TileMath.WorldSize(renderZoom);
        double unit = world / Math.Pow(2, zoom);
        (double centerX, double centerY) = TileMath.GeoToPixel(camera.Center, renderZoom);

        double dx = (x * unit) - centerX;
        if (dx > world / 2)
        {
            dx -= world;
        }
        else if (dx < -world / 2)
        {
            dx += world;
        }

        double dy = (y * unit) - centerY;
        double size = unit * camera.Scale;

        return new Rect(
            (camera.Width / 2) + (dx * camera.Scale),
            (camera.Height / 2) + (dy * camera.Scale),
            size,
            size);
    }

    /// <summary>
    /// Видимые тайлы, а для поднятой подложки — ещё и строка снизу: она
    /// закрывает полосу, которую освободил сдвиг.
    /// </summary>
    private static IReadOnlyList<TileIndex> VisibleTiles(MapCamera camera, bool lifted)
    {
        IReadOnlyList<TileIndex> visible = camera.VisibleTiles();
        if (!lifted)
        {
            return visible;
        }

        int perAxis = TileMath.TilesPerAxis(camera.RenderZoom);
        int bottom = visible.Max(tile => tile.Y);
        if (bottom + 1 >= perAxis)
        {
            return visible;
        }

        List<TileIndex> extended = [.. visible];
        foreach (TileIndex tile in visible.Where(tile => tile.Y == bottom))
        {
            extended.Add(new TileIndex(tile.X, bottom + 1, tile.Zoom));
        }

        return extended;
    }

    /// <summary>
    /// Второй слой поверх основного: прозрачные подписи и дороги гибрида.
    /// Пока он не пришёл, карта просто остаётся без подписей.
    /// </summary>
    private static void DrawOverlay(
        DrawingContext context,
        TileImageCache? overlay,
        TileStore? overlayStore,
        TileIndex tile,
        Rect rect,
        double shift,
        string language)
    {
        if (overlay is null || overlayStore is null)
        {
            return;
        }

        if (overlay.TryGet(tile) is { } labels)
        {
            context.DrawImage(labels, Inflate(Lift(rect, shift)));
            return;
        }

        overlay.Request(overlayStore, tile, language);
    }

    /// <summary>
    /// Рисует вместо пустого тайла его родителя, обрезанного по границам клетки.
    /// </summary>
    private static void DrawFromAncestor(
        DrawingContext context,
        MapCamera camera,
        TileImageCache tiles,
        TileIndex tile,
        Rect tileRect,
        double shift)
    {
        TileIndex ancestor = tile;

        for (int level = 1; level <= MaxAncestorLevels; level++)
        {
            ancestor = ancestor.Parent;
            if (ancestor.Zoom < 0)
            {
                return;
            }

            if (tiles.TryGet(ancestor) is not { } image)
            {
                continue;
            }

            context.PushClip(new RectangleGeometry(tileRect));
            context.DrawImage(image, Inflate(Lift(ScreenRect(camera, ancestor), shift)));
            context.Pop();
            return;
        }
    }

    private static void DrawGrid(DrawingContext context, MapCamera camera)
    {
        Pen pen = new(Palette.Brush(Color.FromArgb(0x40, 0x80, 0x80, 0x80)), 1);
        double step = camera.TileDisplaySize;

        // Начинаем с границы первого видимого тайла, чтобы линии шли по сетке.
        double startX = camera.Width / 2 - step * Math.Ceiling(camera.Width / 2 / step);
        double startY = camera.Height / 2 - step * Math.Ceiling(camera.Height / 2 / step);

        for (double x = startX; x < camera.Width; x += step)
        {
            context.DrawLine(pen, new Point(x, 0), new Point(x, camera.Height));
        }

        for (double y = startY; y < camera.Height; y += step)
        {
            context.DrawLine(pen, new Point(0, y), new Point(camera.Width, y));
        }
    }

    /// <summary>Поднимает картинку на долю тайла: так её строки совпадают с нашей сеткой.</summary>
    private static Rect Lift(Rect rect, double shift) =>
        shift <= 0 ? rect : new Rect(rect.X, rect.Y - (shift * rect.Height), rect.Width, rect.Height);

    /// <summary>Чуть увеличивает прямоугольник: иначе между тайлами видна щель.</summary>
    private static Rect Inflate(Rect rect) =>
        new(rect.X, rect.Y, rect.Width + 0.6, rect.Height + 0.6);
}
