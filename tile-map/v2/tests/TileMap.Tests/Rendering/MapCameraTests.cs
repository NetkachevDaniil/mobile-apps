using TileMap.Core.Geo;
using TileMap.Core.Rendering;

namespace TileMap.Tests.Rendering;

/// <summary>Проверки камеры: всё, что делает навигацию по карте.</summary>
public class MapCameraTests
{
    private static MapCamera CreateCamera()
    {
        MapCamera camera = new() { MaxZoom = 19 };
        camera.Resize(800, 600);
        camera.SetView(new GeoPoint(55.7539, 37.6208), 12);
        return camera;
    }

    [Fact]
    public void Center_Is_In_The_Middle_Of_The_Screen()
    {
        MapCamera camera = CreateCamera();

        (double x, double y) = camera.ToScreen(camera.Center);

        Assert.Equal(400, x, 3);
        Assert.Equal(300, y, 3);
    }

    [Fact]
    public void Screen_Center_Converts_Back_To_Center()
    {
        MapCamera camera = CreateCamera();

        GeoPoint point = camera.ToGeo(400, 300);

        Assert.Equal(camera.Center.Latitude, point.Latitude, 6);
        Assert.Equal(camera.Center.Longitude, point.Longitude, 6);
    }

    [Fact]
    public void Dragging_Right_Moves_Map_West()
    {
        MapCamera camera = CreateCamera();
        double before = camera.Center.Longitude;

        camera.PanBy(200, 0);

        Assert.True(camera.Center.Longitude < before);
    }

    [Fact]
    public void Zoom_Keeps_Point_Under_Cursor()
    {
        MapCamera camera = CreateCamera();
        GeoPoint anchor = camera.ToGeo(150, 420);

        camera.ZoomAt(150, 420, 1.5);

        (double x, double y) = camera.ToScreen(anchor);
        Assert.Equal(150, x, 1);
        Assert.Equal(420, y, 1);
    }

    [Fact]
    public void Zoom_Is_Limited_By_Source()
    {
        MapCamera camera = CreateCamera();

        camera.Zoom = 40;
        Assert.Equal(19, camera.Zoom, 6);

        // Отдалять бесконечно нельзя: в окно должно влезать не больше 1000 км.
        camera.Zoom = 0;
        Assert.Equal(camera.MinZoomLimit, camera.Zoom, 6);
        Assert.True(camera.MetersPerPixel * camera.Width <= MapCamera.MaxVisibleWidthMeters + 1);
    }

    [Fact]
    public void Visible_Tiles_Cover_The_Whole_Viewport()
    {
        MapCamera camera = CreateCamera();
        IReadOnlyList<TileIndex> tiles = camera.VisibleTiles();

        double size = camera.TileDisplaySize;
        double left = tiles.Min(tile => camera.ToScreen(TileMath.TileToGeo(tile)).X);
        double top = tiles.Min(tile => camera.ToScreen(TileMath.TileToGeo(tile)).Y);
        double right = tiles.Max(tile => camera.ToScreen(TileMath.TileToGeo(tile)).X) + size;
        double bottom = tiles.Max(tile => camera.ToScreen(TileMath.TileToGeo(tile)).Y) + size;

        Assert.True(left <= 0);
        Assert.True(top <= 0);
        Assert.True(right >= 800);
        Assert.True(bottom >= 600);
    }

    [Fact]
    public void Fractional_Zoom_Stretches_Tiles()
    {
        MapCamera camera = CreateCamera();
        camera.Zoom = 12.5;

        Assert.Equal(12, camera.RenderZoom);
        Assert.True(camera.TileDisplaySize > TileMath.TileSize);
    }

    [Fact]
    public void Visible_Bounds_Contain_Center()
    {
        MapCamera camera = CreateCamera();

        GeoBounds bounds = camera.VisibleBounds();

        Assert.True(bounds.IsValid);
        Assert.True(bounds.Contains(camera.Center));
    }

    [Fact]
    public void Zoom_Cannot_Show_More_Than_Thousand_Kilometers()
    {
        MapCamera camera = CreateCamera();
        camera.Resize(1600, 1200);

        camera.Zoom = 1;

        // Дальше 1000 км по ширине экрана карта не отдаляется.
        double widthMeters = camera.MetersPerPixel * camera.Width;
        Assert.True(widthMeters <= MapCamera.MaxVisibleWidthMeters * 1.01, $"видно {widthMeters / 1000:F0} км");
        Assert.Equal(camera.MinZoomLimit, camera.Zoom, 6);
    }

    [Fact]
    public void Growing_Window_Keeps_The_Same_Area_Visible()
    {
        MapCamera camera = CreateCamera();
        camera.Resize(800, 600);
        camera.Zoom = 6;

        camera.Resize(4000, 3000);

        Assert.True(Math.Pow(2, camera.Zoom) * TileMath.TileSize >= 4000);
        Assert.True(camera.MetersPerPixel * camera.Width <= MapCamera.MaxVisibleWidthMeters * 1.01);
    }
}
