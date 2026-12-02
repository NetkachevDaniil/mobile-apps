namespace TileMap.Core.Tiles;

/// <summary>
/// Оценивает, что нарисовано на тайле. Считаются две величины: сколько
/// соседних точек резко различаются по яркости (это дороги, дома, подписи
/// и контуры) и сколько на тайле разных цветов. У подробной карты много
/// и того, и другого, у фона без подробностей — мало, а пустой тайл залит
/// одним цветом. Пороги подобраны по настоящим тайлам 2ГИС.
/// </summary>
public static class TileDetailMeter
{
    /// <summary>
    /// Ниже этого уровня поставщик показывает обзор всего мира,
    /// и судить о подробности нельзя.
    /// </summary>
    public const int MinZoom = 10;

    /// <summary>
    /// Тайл такого размера — заливка одним цветом. У 2ГИС пустое место
    /// весит ровно 126 байт, а настоящая карта — десятки килобайт,
    /// поэтому такие картинки даже не нужно разбирать по пикселям.
    /// </summary>
    public const int EmptyTileMaxBytes = 400;

    /// <summary>
    /// По одному размеру файла видно, что картинка пустая (залита цветом).
    /// </summary>
    /// <param name="byteLength">Сколько байт пришло от поставщика.</param>
    public static bool LooksEmpty(int byteLength) => byteLength is > 0 and <= EmptyTileMaxBytes;

    /// <summary>Перепад яркости, который считается границей объекта.</summary>
    private const int EdgeThreshold = 12;

    /// <summary>Доля резких переходов у подробной карты — принята за единицу.</summary>
    private const double EdgeReference = 0.12;

    /// <summary>Число разных цветов у подробной карты — принято за единицу.</summary>
    private const double ColorReference = 2000;

    /// <summary>Больше цветов не считаем: дальше разницы всё равно нет.</summary>
    private const int ColorLimit = 4096;

    /// <summary>Сколько цветов ещё считается «залито одним цветом».</summary>
    private const int FlatColorLimit = 4;

    /// <summary>Сколько пикселей должно быть прозрачными, чтобы тайл был пустым.</summary>
    private const double TransparentShare = 0.9;

    /// <summary>Вес резких переходов в общей оценке.</summary>
    private const double EdgeWeight = 0.6;

    /// <summary>Вес числа цветов в общей оценке.</summary>
    private const double ColorWeight = 0.4;

    /// <summary>Оценка, начиная с которой тайл считается подробным.</summary>
    private const double DetailThreshold = 0.5;

    /// <summary>
    /// Разбирает картинку тайла.
    /// </summary>
    /// <param name="pixels">Пиксели в порядке BGRA: по четыре байта на точку.</param>
    /// <param name="width">Ширина картинки в точках.</param>
    /// <param name="height">Высота картинки в точках.</param>
    /// <param name="stride">Сколько байт занимает одна строка.</param>
    /// <returns>Что оказалось на тайле.</returns>
    public static TileDetail Measure(ReadOnlySpan<byte> pixels, int width, int height, int stride)
    {
        if (width < 2 || height < 2)
        {
            return TileDetail.Unknown;
        }

        int rowBytes = width * 4;
        if (stride < rowBytes || pixels.Length < (long)stride * height)
        {
            return TileDetail.Unknown;
        }

        // Яркость храним для двух строк: с предыдущей и текущей сравниваем соседей.
        int[] previous = new int[width];
        int[] current = new int[width];
        HashSet<int> colors = new(ColorLimit);
        int transitions = 0;
        int pairs = 0;
        int transparent = 0;

        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> row = pixels.Slice(y * stride, rowBytes);
            for (int x = 0; x < width; x++)
            {
                int offset = x * 4;
                byte blue = row[offset];
                byte green = row[offset + 1];
                byte red = row[offset + 2];
                byte alpha = row[offset + 3];

                int luminance = ((red * 77) + (green * 150) + (blue * 29)) >> 8;
                current[x] = luminance;

                if (alpha < 16)
                {
                    transparent++;
                }

                if (colors.Count < ColorLimit)
                {
                    _ = colors.Add((red << 16) | (green << 8) | blue);
                }

                if (x > 0)
                {
                    pairs++;
                    if (Math.Abs(luminance - current[x - 1]) > EdgeThreshold)
                    {
                        transitions++;
                    }
                }

                if (y > 0)
                {
                    pairs++;
                    if (Math.Abs(luminance - previous[x]) > EdgeThreshold)
                    {
                        transitions++;
                    }
                }
            }

            (previous, current) = (current, previous);
        }

        double pixelCount = (double)width * height;
        if (transparent / pixelCount >= TransparentShare)
        {
            // Картинка прозрачная: рисовать нечего.
            return TileDetail.Empty;
        }

        if (colors.Count <= FlatColorLimit && transitions == 0)
        {
            // Тайл залит одним цветом — так поставщик отвечает там, где карты нет.
            return TileDetail.Empty;
        }

        double edgeShare = transitions / (double)Math.Max(1, pairs);
        double score = (EdgeWeight * Math.Min(1.0, edgeShare / EdgeReference))
            + (ColorWeight * Math.Min(1.0, colors.Count / ColorReference));

        return score >= DetailThreshold ? TileDetail.Detailed : TileDetail.Background;
    }
}
