namespace SpaceTree.Core.Visualization;

/// <summary>Разнесённые по цветовому кругу оттенки с переменной яркостью; без хэш-коллизий малой палитры.</summary>
public static class ChartPalette
{
    public static (byte R, byte G, byte B) At(int index)
    {
        var h = (index * 137.50776405003785 + 24) % 360 / 60;
        var s = 0.66 + (index % 3) * .10;
        var l = 0.49 + ((index / 3) % 3) * .085;
        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var x = c * (1 - Math.Abs(h % 2 - 1));
        var m = l - c / 2;
        var rgb = (int)h switch
        {
            0 => (c, x, 0d), 1 => (x, c, 0d), 2 => (0d, c, x),
            3 => (0d, x, c), 4 => (x, 0d, c), _ => (c, 0d, x)
        };
        return ((byte)Math.Round((rgb.Item1 + m) * 255), (byte)Math.Round((rgb.Item2 + m) * 255), (byte)Math.Round((rgb.Item3 + m) * 255));
    }
}
