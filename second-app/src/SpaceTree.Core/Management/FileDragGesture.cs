using SpaceTree.Core.Indexing;

namespace SpaceTree.Core.Management;

/// <summary>Intent and destination checks before a drag operation reaches confirmation.</summary>
public static class FileDragGesture
{
    public static bool CanStart(bool armedWithAlt, bool leftButtonDown, double dx, double dy,
        double osHorizontalThreshold, double osVerticalThreshold) =>
        armedWithAlt && leftButtonDown &&
        (Math.Abs(dx) >= Math.Max(12, osHorizontalThreshold) || Math.Abs(dy) >= Math.Max(12, osVerticalThreshold));

    public static bool IsValidTarget(IReadOnlyList<string> paths, string target)
    {
        if (paths.Count == 0 || string.IsNullOrWhiteSpace(target)) return false;
        try
        {
            if (PathSafety.IsCriticalSystemPath(target)) return false;
            var normalized = PathSafety.Normalize(target);
            return paths.All(path =>
                !PathSafety.IsInside(normalized, path) &&
                !FileIndex.PathComparer.Equals(Path.GetDirectoryName(PathSafety.Normalize(path)), normalized) &&
                !PathSafety.IsCriticalSystemPath(path));
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException)
        { return false; }
    }
}
