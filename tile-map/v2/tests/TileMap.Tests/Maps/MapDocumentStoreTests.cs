using TileMap.Core.Geo;
using TileMap.Core.Maps;

namespace TileMap.Tests.Maps;

/// <summary>Проверки сохранения карты в файл и обратной загрузки.</summary>
public sealed class MapDocumentStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tilemap-doc-" + Guid.NewGuid().ToString("N")[..8]);

    private string NewFile()
    {
        Directory.CreateDirectory(_folder);
        return Path.Combine(_folder, "map.tilemap.json");
    }

    [Fact]
    public async Task Save_And_Load_Keeps_All_Objects()
    {
        MapDocument document = new() { Center = new GeoPoint(59.93, 30.31), Zoom = 11.5, SourceId = "osm" };
        document.Add(new MapMarker { Name = "Дом", Location = new GeoPoint(59.93, 30.31) });
        document.Add(new MapPolyline
        {
            Name = "Маршрут",
            Points = [new GeoPoint(59.93, 30.31), new GeoPoint(59.94, 30.33)],
        });
        document.Add(new MapPhoto
        {
            Name = "Фото",
            ImagePath = @"C:\photo.jpg",
            Location = new GeoPoint(59.92, 30.30),
        });

        string path = NewFile();
        await MapDocumentStore.SaveAsync(document, path);
        MapDocument loaded = await MapDocumentStore.LoadAsync(path);

        Assert.Equal(3, loaded.Features.Count);
        Assert.IsType<MapMarker>(loaded.Features[0]);
        Assert.IsType<MapPolyline>(loaded.Features[1]);
        Assert.IsType<MapPhoto>(loaded.Features[2]);
        Assert.Equal(11.5, loaded.Zoom, 3);
        Assert.Equal("osm", loaded.SourceId);
    }

    [Fact]
    public async Task Saved_File_Is_Readable_Json()
    {
        MapDocument document = new();
        document.Add(new MapMarker { Name = "Точка", Location = new GeoPoint(1, 2) });
        string path = NewFile();

        await MapDocumentStore.SaveAsync(document, path);
        string text = await File.ReadAllTextAsync(path);

        Assert.Contains("\"marker\"", text);
        Assert.Contains("Точка", text);
    }

    [Fact]
    public async Task Broken_File_Throws_Clear_Error()
    {
        string path = NewFile();
        await File.WriteAllTextAsync(path, "{ это не json }");

        await Assert.ThrowsAsync<InvalidDataException>(() => MapDocumentStore.LoadAsync(path));
    }

    [Fact]
    public async Task Line_With_Single_Point_Is_Rejected()
    {
        MapDocument document = new();
        document.Add(new MapPolyline { Name = "Одна точка", Points = [new GeoPoint(1, 2)] });
        string path = NewFile();

        await Assert.ThrowsAsync<InvalidDataException>(() => MapDocumentStore.SaveAsync(document, path));
    }

    [Fact]
    public void Rename_And_Remove_Work_By_Id()
    {
        MapDocument document = new();
        MapMarker marker = new() { Name = "Старое", Location = new GeoPoint(10, 20) };
        document.Add(marker);

        Assert.True(document.Rename(marker.Id, "Новое"));
        Assert.Equal("Новое", document.Find(marker.Id)?.Name);

        Assert.True(document.Remove(marker.Id));
        Assert.Empty(document.Features);
    }

    [Fact]
    public void Changed_Event_Fires_On_Every_Edit()
    {
        MapDocument document = new();
        int changes = 0;
        document.Changed += (_, _) => changes++;

        MapMarker marker = new() { Name = "Точка", Location = new GeoPoint(0, 0) };
        document.Add(marker);
        document.Rename(marker.Id, "Другое");
        document.Remove(marker.Id);

        Assert.Equal(3, changes);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
