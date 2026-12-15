using SpaceTree.Core.Grouping;
using SpaceTree.Core.Models;
using SpaceTree.Core.Scanning;
using SpaceTree.Core.Settings;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.State;
using Xunit;

namespace SpaceTree.Core.Tests;

public sealed class StateAndSettingsTests
{
    [Fact]
    public async Task StateStore_RoundTripsTreeAndSettings()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("file1.bin", 100);
        temp.CreateFile(Path.Combine("sub", "file2.bin"), 200);

        var scanner = new DiskScanner();
        var summary = await scanner.ScanAsync(temp.RootPath, ScanOptions.Deep);

        var state = new WorkspaceState
        {
            RootPath = summary.RootPath,
            Root = TreeSnapshot.Capture(summary.Root),
            Settings = new AppSettings { Theme = "Dark", SortMode = NodeSortMode.NameAscending },
            SortMode = NodeSortMode.NameAscending,
            GroupingMode = GroupingMode.ByType,
            SelectedPath = temp.PathOf("file1.bin"),
            ExpandedPaths = [summary.Root.FullPath, temp.PathOf("sub")],
            ScanDepth = 4
        };

        var store = new JsonStateStore();
        var file = temp.PathOf("state.spacetree.json");
        store.Save(file, state);
        var loaded = store.Load(file);

        Assert.Equal(WorkspaceState.CurrentFormatVersion, loaded.FormatVersion);
        Assert.Equal(NodeSortMode.NameAscending, loaded.SortMode);
        Assert.Equal(GroupingMode.ByType, loaded.GroupingMode);
        Assert.Equal("Dark", loaded.Settings.Theme);
        Assert.Equal(4, loaded.ScanDepth);
        Assert.Equal(2, loaded.ExpandedPaths.Count);

        var restored = Assert.IsType<DirectoryNode>(TreeSnapshot.Restore(loaded.Root!));
        Assert.Equal(summary.Root.Size, restored.Size);
        Assert.Equal(2, restored.Children.Count);
        Assert.Equal(200, restored.Children.Single(node => node.Name == "sub").Size);
    }

    [Fact]
    public void SettingsService_SavesAndLoads()
    {
        using var temp = new TempDirectory();
        var path = temp.PathOf("settings.json");

        var service = new JsonSettingsService(path);
        service.Load();
        service.Settings.Theme = "Dark";
        service.Settings.AccentColor = "Green";
        service.Settings.RecentDays = 7;
        service.Save();

        var reloaded = new JsonSettingsService(path);
        var settings = reloaded.Load();

        Assert.Equal("Dark", settings.Theme);
        Assert.Equal("Green", settings.AccentColor);
        Assert.Equal(7, settings.RecentDays);
    }

    [Fact]
    public void SettingsService_MissingFile_UsesDefaults()
    {
        using var temp = new TempDirectory();
        var service = new JsonSettingsService(temp.PathOf("missing.json"));

        var settings = service.Load();

        Assert.Equal("Light", settings.Theme);
        Assert.True(settings.ConfirmDeletion);
        Assert.True(settings.UseRecycleBin);
    }

    [Fact]
    public void SettingsNormalize_ClampsInvalidValues()
    {
        var settings = new AppSettings
        {
            Theme = "Unknown",
            AccentColor = "Pink",
            BackgroundStyle = "Neon",
            ScanDepth = -10,
            RecentDays = 99999,
            WindowWidth = 1,
            WindowHeight = 99999
        };

        settings.Normalize();

        Assert.Equal("Light", settings.Theme);
        Assert.Equal("Green", settings.AccentColor);
        Assert.Equal("Cool", settings.BackgroundStyle);
        Assert.Equal(2, settings.ScanDepth);
        Assert.Equal(3650, settings.RecentDays);
        Assert.Equal(900, settings.WindowWidth);
        Assert.Equal(3000, settings.WindowHeight);
    }
}
