using TileMap.Core.Settings;
using TileMap.Core.Tiles;

namespace TileMap.Tests.Settings;

/// <summary>Проверки файла настроек: значения по умолчанию, сохранение, исправление мусора.</summary>
public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tilemap-settings-" + Guid.NewGuid().ToString("N")[..8]);

    private string FilePath
    {
        get
        {
            Directory.CreateDirectory(_folder);
            return Path.Combine(_folder, "settings.json");
        }
    }

    [Fact]
    public async Task Missing_File_Gives_Defaults()
    {
        AppSettings settings = await SettingsStore.LoadAsync(FilePath);

        Assert.Equal("osm", settings.SourceId);
        Assert.Equal("ru", settings.Language);
        Assert.Equal(AppTheme.Light, settings.Theme);
        Assert.NotEmpty(settings.Sources);
    }

    [Fact]
    public async Task Saved_Settings_Are_Loaded_Back()
    {
        string path = FilePath;
        AppSettings settings = new()
        {
            SourceId = "yandex",
            Language = "en",
            Theme = AppTheme.Dark,
            CacheLimitMegabytes = 900,
            ShowTileGrid = true,
        };

        await SettingsStore.SaveAsync(settings, path);
        AppSettings loaded = await SettingsStore.LoadAsync(path);

        Assert.Equal("yandex", loaded.SourceId);
        Assert.Equal("en", loaded.Language);
        Assert.Equal(AppTheme.Dark, loaded.Theme);
        Assert.Equal(900, loaded.CacheLimitMegabytes);
        Assert.True(loaded.ShowTileGrid);
    }

    [Fact]
    public async Task Api_Key_Survives_Save_And_Load()
    {
        string path = FilePath;
        AppSettings settings = new();
        settings.Sources.Add(KeyedSource() with { ApiKey = "SECRET" });

        await SettingsStore.SaveAsync(settings, path);
        AppSettings loaded = await SettingsStore.LoadAsync(path);

        Assert.Equal("SECRET", loaded.FindSource("keyed")?.ApiKey);
        Assert.True(loaded.FindSource("keyed")?.IsConfigured);
    }

    /// <summary>Карта, которой нужен ключ: встроенные карты ключей не требуют.</summary>
    private static TileSource KeyedSource() => new()
    {
        Id = "keyed",
        Name = "Keyed",
        UrlTemplate = "https://tiles.example.com/{z}/{x}/{y}.png?key={key}",
        Attribution = "© Example",
        MaxZoom = 19,
    };

    [Fact]
    public void Normalize_Fixes_Out_Of_Range_Values()
    {
        AppSettings settings = new()
        {
            Language = "fr",
            CacheLimitMegabytes = 1,
            ParallelDownloads = 90,
            PrefetchMinZoom = 14,
            PrefetchMaxZoom = 3,
        };

        SettingsStore.Normalize(settings);

        Assert.Equal("ru", settings.Language);
        Assert.Equal(16, settings.CacheLimitMegabytes);
        Assert.Equal(12, settings.ParallelDownloads);
        Assert.True(settings.PrefetchMaxZoom >= settings.PrefetchMinZoom);
    }

    [Fact]
    public void Active_Source_Falls_Back_When_Selected_Needs_Key()
    {
        AppSettings settings = new() { SourceId = "keyed" };
        settings.Sources.Add(KeyedSource());

        TileSource active = settings.GetActiveSource();

        Assert.NotEqual("keyed", active.Id);
        Assert.True(active.IsConfigured);
    }

    [Fact]
    public void Removed_Source_Disappears_From_Old_Settings()
    {
        AppSettings settings = new() { SourceId = "light" };
        settings.Sources.Add(TileSource.CreateDefaults()[0] with { Id = "light", Name = "Carto Light" });

        settings.EnsureDefaultSources();

        Assert.Null(settings.FindSource("light"));
        Assert.NotEqual("light", settings.SourceId);
    }

    [Fact]
    public void Old_Source_Keeps_Its_Key_After_Update()
    {
        AppSettings settings = new();
        int index = settings.Sources.FindIndex(source => source.Id == "google");
        settings.Sources[index] = settings.Sources[index] with
        {
            ApiKey = "KEY-1",
            StyleName = string.Empty,
            Family = string.Empty,
        };

        settings.EnsureDefaultSources();

        TileSource updated = settings.FindSource("google")!;
        Assert.Equal("KEY-1", updated.ApiKey);
        Assert.Equal("Схема", updated.StyleName);
        Assert.Equal("google", updated.FamilyId);
    }

    [Fact]
    public async Task Broken_File_Throws_Clear_Error()
    {
        string path = FilePath;
        await File.WriteAllTextAsync(path, "{ сломано }");

        await Assert.ThrowsAsync<InvalidDataException>(() => SettingsStore.LoadAsync(path));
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
