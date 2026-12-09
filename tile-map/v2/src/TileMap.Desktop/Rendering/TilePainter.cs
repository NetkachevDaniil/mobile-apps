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

        TileSource source = store.Source;

        foreach (TileIndex tile in VisibleTiles(camera, source))
        {
            Rect rect = ScreenRect(camera, source, tile);

            if (tiles.TryGet(tile) is { } image)
            {
                context.DrawImage(image, Inflate(rect));
                DrawOverlay(context, overlay, overlayStore, tile, rect, language);
                continue;
            }

            tiles.Request(store, tile, language);
            DrawFromAncestor(context, camera, tiles, source, tile, rect);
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
    /// Прямоугольник тайла на экране. У Яндекса строка сетки своя, поэтому
    /// высота берётся не из общего шага, а из широт этой конкретной строки.
    /// </summary>
    private static Rect ScreenRect(MapCamera camera, TileSource source, TileIndex tile)
    {
        Rect sheet = SheetRect(camera, tile.X, tile.Y, tile.Zoom);
        if (source.Projection != TileProjection.EllipsoidalMercator)
        {
            return sheet;
        }

        // Картинка Яндекса нарезана по эллипсоидальной сетке: ставим её ровно
        // между широтами своей строки. Тогда соседние строки стыкуются пиксель
        // в пиксель, и никакой дробной поправки на долю тайла не нужно —
        // именно она оставляла горизонтальные линии на стыках.
        double longitude = TileMath.TileToGeo(tile).Longitude;
        double top = camera
            .ToScreen(new GeoPoint(TileMath.EllipsoidalRowLatitude(tile.Y, tile.Zoom), longitude)).Y;
        double bottom = camera
            .ToScreen(new GeoPoint(TileMath.EllipsoidalRowLatitude(tile.Y + 1, tile.Zoom), longitude)).Y;

        return new Rect(sheet.X, top, sheet.Width, bottom - top);
    }

    /// <summary>
    /// Квадрат тайла по долям мира: считается без учёта проекции поставщика,
    /// поэтому годится и для картинки другого уровня.
    /// </summary>
    private static Rect SheetRect(MapCamera camera, int x, int y, int zoom)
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
    /// Видимые тайлы. Для карт в эллипсоидальном Меркаторе строки считаются
    /// прямо в сетке поставщика: иначе на стыке двух строк не хватает тайла.
    /// </summary>
    private static IReadOnlyList<TileIndex> VisibleTiles(MapCamera camera, TileSource source)
    {
        IReadOnlyList<TileIndex> visible = camera.VisibleTiles();
        if (source.Projection != TileProjection.EllipsoidalMercator)
        {
            return visible;
        }

        int zoom = camera.RenderZoom;
        int perAxis = TileMath.TilesPerAxis(zoom);
        int firstRow = Math.Clamp(TileMath.EllipsoidalRow(camera.ToGeo(0, 0).Latitude, zoom), 0, perAxis - 1);
        int lastRow = Math.Clamp(
            TileMath.EllipsoidalRow(camera.ToGeo(0, camera.Height).Latitude, zoom),
            0,
            perAxis - 1);

        List<TileIndex> rows = [];
        foreach (int column in visible.Select(tile => tile.X).Distinct())
        {
            for (int row = firstRow; row <= lastRow; row++)
            {
                rows.Add(new TileIndex(column, row, zoom));
            }
        }

        return rows;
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
        string language)
    {
        if (overlay is null || overlayStore is null)
        {
            return;
        }

        if (overlay.TryGet(tile) is { } labels)
        {
            context.DrawImage(labels, Inflate(rect));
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
        TileSource source,
        TileIndex tile,
        Rect tileRect)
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
            context.DrawImage(image, Inflate(ScreenRect(camera, source, ancestor)));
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

    /// <summary>Чуть увеличивает прямоугольник: иначе между тайлами видна щель.</summary>
    private static Rect Inflate(Rect rect) =>
        new(rect.X, rect.Y, rect.Width + 0.6, rect.Height + 0.6);
}
