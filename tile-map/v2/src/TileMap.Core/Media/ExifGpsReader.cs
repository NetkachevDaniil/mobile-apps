using TileMap.Core.Geo;

namespace TileMap.Core.Media;

/// <summary>
/// Достаёт координаты съёмки из JPEG: читает теги GPS в сегменте EXIF.
/// Класс не зависит от платформы, поэтому фотографии находятся
/// и на Windows, и в консольной версии.
/// </summary>
public static class ExifGpsReader
{
    private const ushort TagGpsPointer = 0x8825;
    private const ushort TagLatitudeRef = 0x0001;
    private const ushort TagLatitude = 0x0002;
    private const ushort TagLongitudeRef = 0x0003;
    private const ushort TagLongitude = 0x0004;

    /// <summary>Пробует прочитать координаты из файла.</summary>
    /// <param name="path">Путь к JPEG.</param>
    /// <param name="location">Координата съёмки.</param>
    public static bool TryReadFile(string path, out GeoPoint location)
    {
        location = default;
        try
        {
            return TryRead(File.ReadAllBytes(path), out location);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Пробует прочитать координаты из содержимого файла.</summary>
    public static bool TryRead(ReadOnlySpan<byte> jpeg, out GeoPoint location)
    {
        location = default;

        int tiffStart = FindTiffStart(jpeg);
        if (tiffStart < 0)
        {
            return false;
        }

        ReadOnlySpan<byte> tiff = jpeg[tiffStart..];
        if (tiff.Length < 8)
        {
            return false;
        }

        bool littleEndian = tiff[0] == 'I' && tiff[1] == 'I';
        bool bigEndian = tiff[0] == 'M' && tiff[1] == 'M';
        if (!littleEndian && !bigEndian)
        {
            return false;
        }

        if (!TryGetEntries(tiff, ReadUInt32(tiff, 4, littleEndian), out int count, out int start, littleEndian))
        {
            return false;
        }

        uint gpsOffset = 0;
        for (int index = 0; index < count; index++)
        {
            int entry = start + (index * 12);
            if (ReadUInt16(tiff, entry, littleEndian) == TagGpsPointer)
            {
                gpsOffset = ReadUInt32(tiff, entry + 8, littleEndian);
                break;
            }
        }

        if (gpsOffset == 0 || !TryGetEntries(tiff, gpsOffset, out int gpsCount, out int gpsStart, littleEndian))
        {
            return false;
        }

        double? latitude = null;
        double? longitude = null;
        char latitudeRef = 'N';
        char longitudeRef = 'E';

        for (int index = 0; index < gpsCount; index++)
        {
            int entry = gpsStart + (index * 12);
            switch (ReadUInt16(tiff, entry, littleEndian))
            {
                case TagLatitudeRef:
                    latitudeRef = ReadAscii(tiff, entry, littleEndian);
                    break;
                case TagLongitudeRef:
                    longitudeRef = ReadAscii(tiff, entry, littleEndian);
                    break;
                case TagLatitude:
                    latitude = ReadDegrees(tiff, entry, littleEndian);
                    break;
                case TagLongitude:
                    longitude = ReadDegrees(tiff, entry, littleEndian);
                    break;
            }
        }

        if (latitude is null || longitude is null)
        {
            return false;
        }

        double signedLatitude = char.ToUpperInvariant(latitudeRef) == 'S' ? -latitude.Value : latitude.Value;
        double signedLongitude = char.ToUpperInvariant(longitudeRef) == 'W' ? -longitude.Value : longitude.Value;

        GeoPoint result = new(Math.Round(signedLatitude, 6), TileMath.NormalizeLongitude(Math.Round(signedLongitude, 6)));
        if (!result.IsValid)
        {
            return false;
        }

        location = result;
        return true;
    }

    /// <summary>Ищет начало TIFF-данных внутри сегмента APP1.</summary>
    private static int FindTiffStart(ReadOnlySpan<byte> jpeg)
    {
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8)
        {
            return -1;
        }

        int position = 2;
        while (position + 4 <= jpeg.Length)
        {
            if (jpeg[position] != 0xFF)
            {
                return -1;
            }

            byte marker = jpeg[position + 1];
            if (marker is 0xD9 or 0xDA)
            {
                return -1;
            }

            int length = (jpeg[position + 2] << 8) | jpeg[position + 3];
            if (length < 2 || position + 2 + length > jpeg.Length)
            {
                return -1;
            }

            bool isExif = marker == 0xE1 &&
                          length >= 8 &&
                          jpeg[position + 4] == 'E' && jpeg[position + 5] == 'x' &&
                          jpeg[position + 6] == 'i' && jpeg[position + 7] == 'f';

            if (isExif)
            {
                return position + 10;
            }

            position += 2 + length;
        }

        return -1;
    }

    /// <summary>Проверяет границы каталога и возвращает число записей.</summary>
    private static bool TryGetEntries(ReadOnlySpan<byte> tiff, uint offset, out int count, out int start, bool littleEndian)
    {
        count = 0;
        start = 0;
        if (offset + 2 > tiff.Length)
        {
            return false;
        }

        start = (int)offset + 2;
        count = ReadUInt16(tiff, (int)offset, littleEndian);
        return count is > 0 and <= 512 && start + (count * 12) <= tiff.Length;
    }

    /// <summary>Превращает три дроби «градусы, минуты, секунды» в десятичные градусы.</summary>
    private static double? ReadDegrees(ReadOnlySpan<byte> tiff, int entry, bool littleEndian)
    {
        uint count = ReadUInt32(tiff, entry + 4, littleEndian);
        if (count is < 1 or > 3)
        {
            return null;
        }

        uint valueOffset = ReadUInt32(tiff, entry + 8, littleEndian);
        if (valueOffset + (count * 8) > tiff.Length)
        {
            return null;
        }

        double degrees = 0;
        double divisor = 1;
        for (int part = 0; part < count; part++)
        {
            int position = (int)valueOffset + (part * 8);
            double numerator = ReadUInt32(tiff, position, littleEndian);
            double denominator = ReadUInt32(tiff, position + 4, littleEndian);
            if (denominator == 0)
            {
                return null;
            }

            degrees += numerator / denominator * divisor;
            divisor /= 60.0;
        }

        return degrees;
    }

    /// <summary>
    /// Читает первую букву ASCII-значения (N, S, E, W).
    /// Значение короче четырёх байт лежит прямо в записи, а не по смещению.
    /// </summary>
    private static char ReadAscii(ReadOnlySpan<byte> tiff, int entry, bool littleEndian)
    {
        uint count = ReadUInt32(tiff, entry + 4, littleEndian);
        int position = count <= 4 ? entry + 8 : (int)ReadUInt32(tiff, entry + 8, littleEndian);

        return position >= 0 && position < tiff.Length ? (char)tiff[position] : 'N';
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset, bool littleEndian) =>
        littleEndian
            ? (ushort)(data[offset] | (data[offset + 1] << 8))
            : (ushort)((data[offset] << 8) | data[offset + 1]);

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset, bool littleEndian) =>
        littleEndian
            ? (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24))
            : (uint)((data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]);
}
