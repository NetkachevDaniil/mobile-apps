using System.Windows;
using System.Windows.Media;

namespace SpaceTree.Desktop.ViewModels;

/// <summary>
/// Векторные иконки дерева. Обычные и виртуальные папки используют одну и ту же
/// иконку — группировка не должна менять привычный вид дерева.
/// </summary>
public static class NodeIcons
{
    public static Geometry Folder { get; } = Create(
        "M 2,5.5 L 2,15.5 C 2,16.6 2.9,17.5 4,17.5 L 17,17.5 C 18.1,17.5 19,16.6 19,15.5 " +
        "L 19,7.5 C 19,6.4 18.1,5.5 17,5.5 L 9.4,5.5 L 7.7,3.5 C 7.3,3 6.7,2.7 6,2.7 L 4,2.7 " +
        "C 2.9,2.7 2,3.6 2,4.8 Z");

    public static Geometry File { get; } = Create(
        "M 4,2 L 12.5,2 L 18,7.5 L 18,18.5 C 18,19.6 17.1,20.5 16,20.5 L 4,20.5 " +
        "C 2.9,20.5 2,19.6 2,18.5 L 2,4 C 2,2.9 2.9,2 4,2 Z M 12,2.8 L 12,7 L 17.2,7");

    public static Geometry Drive { get; } = Create(
        "M 3,4 L 18,4 C 19.1,4 20,4.9 20,6 L 20,17 C 20,18.1 19.1,19 18,19 L 3,19 " +
        "C 1.9,19 1,18.1 1,17 L 1,6 C 1,4.9 1.9,4 3,4 Z M 3,12.5 L 18,12.5 " +
        "M 15.5,15.8 L 15.6,15.8");

    public static Geometry Chevron { get; } = Create("M 4,3 L 12,9 L 4,15");

    private static Geometry Create(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }
}
