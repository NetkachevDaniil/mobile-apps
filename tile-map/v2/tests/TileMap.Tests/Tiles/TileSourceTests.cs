using TileMap.Core.Geo;
using TileMap.Core.Tiles;

namespace TileMap.Tests.Tiles;

/// <summary>Проверки сборки адресов тайлов для разных карт.</summary>
public class TileSourceTests
{
    /// <summary>Карта, которой для работы нужен ключ: собрана прямо в тесте.</summary>
    private static TileSource Keyed => new()
    {
        Id = "keyed",
        Name = "Keyed",
        UrlTemplate = "https://tiles.example.com/{z}/{x}/{y}.png?key={key}",
        Attribution = "© Example",
        MaxZoom = 19,
    };

    private static TileSource Osm => TileSource.CreateDefaults().First(source => source.Id == "osm");
    private static TileSource Yandex => TileSource.CreateDefaults().First(source => source.Id == "yandex");
    private static TileSource YandexSat => TileSource.CreateDefaults().First(source => source.Id == "yandex-sat");
    private static TileSource Google => TileSource.CreateDefaults().First(source => source.Id == "google");

    /// <summary>Карта с буквенными поддоменами — таких в списке больше нет, собираем в тесте.</summary>
    private static TileSource Lettered => new()
    {
        Id = "lettered",
        Name = "Lettered",
        UrlTemplate = "https://{s}.example.com/{z}/{x}/{y}.png",
        Attribution = "© Example",
        Subdomains = "abcd",
        MaxZoom = 19,
    };

    [Fact]
    public void Osm_Address_Is_Plain_Zxy()
    {
        Uri uri = Osm.GetTileUri(new TileIndex(2476, 1280, 12));

        Assert.Equal("https://tile.openstreetmap.org/12/2476/1280.png", uri.AbsoluteUri);
    }

    [Fact]
    public void Subdomain_Template_Uses_One_Of_Given_Letters()
    {
        Uri uri = Lettered.GetTileUri(new TileIndex(10, 20, 5));

        // Поддомен выбирается из "abcd" по адресу тайла: важен сам факт подстановки.
        Assert.Matches("https://[a-d]\\.example\\.com/5/10/20\\.png", uri.AbsoluteUri);
        Assert.DoesNotContain("{s}", uri.AbsoluteUri);
    }

    [Fact]
    public void Yandex_Asks_For_High_Resolution_Tiles()
    {
        Uri uri = Yandex.GetTileUri(new TileIndex(10, 20, 5));

        // scale=2 — тайлы 512 px: на экране они вдвое чётче обычных.
        Assert.Contains("scale=2", uri.AbsoluteUri);
        Assert.Equal(512, Yandex.TilePixels);
    }

    [Fact]
    public void Google_Address_Uses_Numeric_Subdomain()
    {
        Uri uri = Google.GetTileUri(new TileIndex(10, 20, 5));

        Assert.Matches("https://mt[0-3]\\.google\\.com/vt/lyrs=m&x=10&y=20&z=5", uri.AbsoluteUri);
        Assert.DoesNotContain("{s}", uri.AbsoluteUri);
    }

    [Fact]
    public void Language_Template_Changes_With_Interface_Language()
    {
        string russian = Yandex.GetTileUri(new TileIndex(2476, 1280, 12), "ru").AbsoluteUri;
        string english = Yandex.GetTileUri(new TileIndex(2476, 1280, 12), "en").AbsoluteUri;

        Assert.Contains("lang=ru_RU", russian);
        Assert.Contains("lang=en_US", english);
    }

    [Fact]
    public void Yandex_Row_Is_Converted_Before_The_Address_Is_Built()
    {
        // Москва, 16-й уровень: сферическая строка 20488, эллипсоидальная 20545.
        // Если отправить сферическую, Яндекс покажет другое место.
        TileIndex source = Yandex.ToSourceTile(new TileIndex(39616, 20488, 16));
        Uri uri = Yandex.GetTileUri(source);

        Assert.Equal(new TileIndex(39616, 20545, 16), source);
        Assert.Contains("x=39616", uri.AbsoluteUri);
        Assert.Contains("y=20545", uri.AbsoluteUri);
        Assert.Equal(TileProjection.EllipsoidalMercator, Yandex.Projection);
    }

    [Fact]
    public void Spherical_Source_Keeps_The_Tile_As_Is()
    {
        TileIndex tile = new(39616, 20488, 16);

        Assert.Equal(tile, Osm.ToSourceTile(tile));
    }

    [Fact]
    public void Osm_Address_Keeps_Spherical_Row()
    {
        Uri uri = Osm.GetTileUri(new TileIndex(39616, 20488, 16));

        Assert.Contains("16/39616/20488.png", uri.AbsoluteUri);
    }

    [Fact]
    public void Yandex_Satellite_Comes_From_Satellite_Host()
    {
        // На core-renderer слой l=sat отдаёт 404: отсюда и был чёрный экран.
        Uri uri = YandexSat.GetTileUri(new TileIndex(39616, 20488, 16));

        Assert.Contains("core-sat.maps.yandex.net", uri.AbsoluteUri);
        Assert.Contains("l=sat", uri.AbsoluteUri);
    }

    [Fact]
    public void Source_With_Key_Is_Not_Configured_Without_Key()
    {
        Assert.True(Keyed.NeedsKey);
        Assert.False(Keyed.IsConfigured);
        Assert.Throws<InvalidOperationException>(() => Keyed.GetTileUri(new TileIndex(1, 1, 3)));
    }

    [Fact]
    public void Key_Is_Inserted_Into_Address()
    {
        TileSource keyed = Keyed with { ApiKey = "ABC-123" };

        Uri uri = keyed.GetTileUri(new TileIndex(1, 1, 3));

        Assert.True(keyed.IsConfigured);
        Assert.Contains("key=ABC-123", uri.AbsoluteUri);
    }

    [Fact]
    public void CacheSlug_Changes_With_Key_And_Stays_Same_Otherwise()
    {
        Assert.Equal(Keyed.CacheSlug, Keyed.CacheSlug);
        Assert.NotEqual(Keyed.CacheSlug, (Keyed with { ApiKey = "one" }).CacheSlug);
        Assert.NotEqual((Keyed with { ApiKey = "one" }).CacheSlug, (Keyed with { ApiKey = "two" }).CacheSlug);
    }

    [Fact]
    public void Zoom_Outside_Source_Range_Is_Rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Osm.GetTileUri(new TileIndex(1, 1, 20)));
    }

    [Fact]
    public void Defaults_Contain_Only_Working_Maps()
    {
        string[] ids = [.. TileSource.CreateDefaults().Select(source => source.Id)];

        Assert.Contains("osm", ids);
        Assert.Contains("topo", ids);
        Assert.Contains("yandex", ids);
        Assert.Contains("yandex-sat", ids);
        Assert.Contains("yandex-hyb", ids);
        Assert.Contains("google", ids);
        Assert.Contains("google-sat", ids);
        Assert.Contains("google-hyb", ids);
        Assert.Contains("google-ter", ids);
        Assert.Contains("sat", ids);

        // CARTO отдавал пустые квадраты, 2ГИС убран из приложения — обоих нет.
        Assert.DoesNotContain("light", ids);
        Assert.DoesNotContain("dark", ids);
        Assert.DoesNotContain("2gis", ids);
    }

    [Fact]
    public void Every_Style_Knows_Its_Family()
    {
        IReadOnlyList<TileSource> defaults = TileSource.CreateDefaults();

        Assert.Equal(3, defaults.Count(source => source.FamilyId == "yandex"));
        Assert.Equal(4, defaults.Count(source => source.FamilyId == "google"));

        foreach (TileSource source in defaults)
        {
            Assert.False(string.IsNullOrWhiteSpace(source.StyleName));
            Assert.False(string.IsNullOrWhiteSpace(source.ProviderName));
        }
    }
}
