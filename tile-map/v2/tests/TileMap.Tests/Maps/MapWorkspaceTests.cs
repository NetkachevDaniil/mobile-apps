using TileMap.Core.Geo;
using TileMap.Core.Maps;
using TileMap.Core.Settings;
using TileMap.Core.Storage;
using TileMap.Core.Workspace;

namespace TileMap.Tests.Maps;

/// <summary>Проверки рабочего состояния: сохранение и открытие карты, смена подложки.</summary>
public sealed class MapWorkspaceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tilemap-ws-" + Guid.NewGuid().ToString("N")[..8]);

    private MapWorkspace NewWorkspace()
    {
        AppSettings settings = new();
        settings.EnsureDefaultSources();
        return new MapWorkspace(new AppPaths(_folder), settings);
    }

    [Fact]
    public async Task Save_Then_Load_Restores_View_Objects_And_File()
    {
        string path = Path.Combine(_folder, "map.tilemap.json");

        using (MapWorkspace saved = NewWorkspace())
        {
            saved.Camera.Resize(1200, 800);
            saved.Camera.SetView(new GeoPoint(59.93, 30.31), 11.5);
            saved.Document.Add(new MapMarker { Name = "Дом", Location = new GeoPoint(59.93, 30.31) });

            await saved.SaveMapAsync(path);
            Assert.Equal(path, saved.CurrentMapFile);
        }

        using MapWorkspace loaded = NewWorkspace();
        await loaded.LoadMapAsync(path);

        Assert.Equal(path, loaded.CurrentMapFile);
        Assert.Equal(11.5, loaded.Camera.Zoom, 3);
        Assert.Equal(59.93, loaded.Camera.Center.Latitude, 4);
        Assert.Equal(30.31, loaded.Camera.Center.Longitude, 4);
        Assert.Single(loaded.Document.Features);
        Assert.Equal("Дом", loaded.Document.Features[0].Name);
        Assert.Equal("osm", loaded.Source.Id);
    }

    [Fact]
    public async Task Load_Missing_File_Throws()
    {
        using MapWorkspace workspace = NewWorkspace();
        string missing = Path.Combine(_folder, "none.tilemap.json");

        await Assert.ThrowsAsync<FileNotFoundException>(() => workspace.LoadMapAsync(missing));
    }

    [Fact]
    public void UseSource_Switches_Store_And_Raises_Event()
    {
        using MapWorkspace workspace = NewWorkspace();
        int raised = 0;
        workspace.SourceChanged += (_, _) => raised++;

        workspace.UseSource("yandex-sat");

        Assert.Equal("yandex-sat", workspace.Source.Id);
        Assert.Equal("Спутник", workspace.Source.StyleName);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void UseSource_Unknown_Map_Throws_Clear_Error()
    {
        using MapWorkspace workspace = NewWorkspace();

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => workspace.UseSource("no-such-map"));
        Assert.Contains("не найдена", error.Message);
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
