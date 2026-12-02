using TileMap.Core.Geo;
using TileMap.Core.Media;

namespace TileMap.Tests.Media;

/// <summary>Проверки чтения координат из фотографии.</summary>
public class ExifGpsReaderTests
{
    [Fact]
    public void Sample_Photo_Gives_Moscow_Coordinates()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "sample-gps.jpg");

        Assert.True(File.Exists(path), "тестовый файл с GPS не найден");
        Assert.True(ExifGpsReader.TryReadFile(path, out GeoPoint location));

        Assert.Equal(55.7539, location.Latitude, 3);
        Assert.Equal(37.6208, location.Longitude, 3);
    }

    [Fact]
    public void File_Without_Exif_Is_Rejected()
    {
        byte[] pngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

        Assert.False(ExifGpsReader.TryRead(pngHeader, out _));
    }

    [Fact]
    public void Missing_File_Is_Not_An_Error()
    {
        Assert.False(ExifGpsReader.TryReadFile(@"C:\no-such-photo.jpg", out _));
    }
}
