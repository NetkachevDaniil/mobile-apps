using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TileMap.Core.Geo;
using TileMap.Core.Settings;
using TileMap.Core.Tiles;
using TileMap.Desktop.Controls;
using TileMap.Desktop.Localization;
using TileMap.Desktop.Theme;

namespace TileMap.Desktop;

/// <summary>
/// Панель настроек: тема, язык, кеш, предзагрузка, объекты и файл карты.
/// Строки собираются в коде — так проще держать одинаковый вид при смене языка.
/// </summary>
public partial class MainWindow
{
    private TextBlock _cacheSizeText = new();
    private TextBlock _areaProgressText = new();
    private Button _areaButton = new();
    private CancellationTokenSource? _areaCancel;

    /// <summary>Открывает панель настроек справа.</summary>
    private void ShowSettings()
    {
        SidePanelTitle.Text = Loc.T("settings.title");
        SidePanelContent.Children.Clear();

        BuildMapSection();
        BuildCacheSection();
        BuildPrefetchSection();
        BuildObjectsSection();
        BuildFileSection();
        BuildAppSection();

        OpenSidePanel();
        _ = RefreshCacheSizeAsync();
    }

    // ================= Карта и вид =================

    private void BuildMapSection()
    {
        SidePanelContent.Children.Add(Header(Loc.T("settings.map")));

        SidePanelContent.Children.Add(ChoiceRow(
            Loc.T("settings.theme"),
            (Loc.T("settings.theme.light"), _settings.Theme == AppTheme.Light, () => SwitchTheme(AppTheme.Light)),
            (Loc.T("settings.theme.dark"), _settings.Theme == AppTheme.Dark, () => SwitchTheme(AppTheme.Dark))));

        SidePanelContent.Children.Add(ChoiceRow(
            Loc.T("settings.language"),
            ("Русский", Loc.IsRussian, () => SwitchLanguage("ru")),
            ("English", !Loc.IsRussian, () => SwitchLanguage("en"))));

        SidePanelContent.Children.Add(ToggleRow(
            Loc.T("settings.offline"),
            _settings.OfflineOnly,
            value =>
            {
                _settings.OfflineOnly = value;
                Session.ApplyCacheSettings();
                ShowToast(value ? Loc.T("status.offline") : Loc.T("settings.cache"));
                SaveSettingsInBackground();
            }));

        SidePanelContent.Children.Add(ToggleRow(
            Loc.T("settings.grid"),
            _settings.ShowTileGrid,
            value =>
            {
                _settings.ShowTileGrid = value;
                Map.Refresh();
                SaveSettingsInBackground();
            }));

        SidePanelContent.Children.Add(ToggleRow(
            Loc.T("settings.coordinates"),
            _settings.ShowCoordinates,
            value =>
            {
                _settings.ShowCoordinates = value;
                UpdateCursor();
                SaveSettingsInBackground();
            }));
    }

    private void SwitchTheme(AppTheme theme)
    {
        _settings.Theme = theme;
        ApplyTheme();
        ShowSettings();
        SaveSettingsInBackground();
    }

    private void SwitchLanguage(string language)
    {
        _settings.Language = language;
        Loc.Language = language;

        ApplyChrome();
        UpdateState();
        UpdateView();
        ShowSettings();
        SaveSettingsInBackground();
    }

    // ================= Кеш =================

    private void BuildCacheSection()
    {
        SidePanelContent.Children.Add(Header(Loc.T("settings.cache")));

        SidePanelContent.Children.Add(StepperRow(
            Loc.T("settings.cacheDays"),
            _settings.CacheMaxAgeDays,
            0,
            365,
            1,
            value =>
            {
                _settings.CacheMaxAgeDays = value;
                Session.ApplyCacheSettings();
                SaveSettingsInBackground();
            }));

        SidePanelContent.Children.Add(StepperRow(
            Loc.T("settings.cacheLimit"),
            _settings.CacheLimitMegabytes,
            16,
            4096,
            64,
            value =>
            {
                _settings.CacheLimitMegabytes = value;
                Session.ApplyCacheSettings();
                SaveSettingsInBackground();
            }));

        SidePanelContent.Children.Add(StepperRow(
            Loc.T("settings.parallel"),
            _settings.ParallelDownloads,
            1,
            12,
            1,
            value =>
            {
                _settings.ParallelDownloads = value;
                Session.ApplyCacheSettings();
                SaveSettingsInBackground();
            }));

        _cacheSizeText = Label(string.Empty, "Muted");
        _cacheSizeText.Margin = new Thickness(0, 4, 0, 8);

        StackPanel header = new();
        header.Children.Add(Label(Loc.T("settings.cacheSize"), "Body"));
        header.Children.Add(_cacheSizeText);
        SidePanelContent.Children.Add(header);

        SidePanelContent.Children.Add(ButtonsRow(
            TextButton(Loc.T("settings.clearCache"), "FlatButton", (_, _) => ClearCache()),
            TextButton(Loc.T("settings.trimCache"), "FlatButton", async (_, _) => await TrimCacheAsync())));
    }

    private async Task RefreshCacheSizeAsync()
    {
        try
        {
            (long bytes, long tiles) = await Session.Workspace.Store.MeasureAsync();
            _cacheSizeText.Text = $"{bytes / 1024.0 / 1024.0:F1} {Loc.T("settings.megabytes")} · {tiles}";
        }
        catch (Exception)
        {
            _cacheSizeText.Text = string.Empty;
        }
    }

    private void ClearCache()
    {
        Session.Workspace.Store.Clear();
        Session.Tiles.Clear();
        Map.Refresh();
        ShowToast(Loc.T("status.cacheCleared"));
        _ = RefreshCacheSizeAsync();
    }

    private async Task TrimCacheAsync()
    {
        await Session.Workspace.Store.TrimAsync();
        await RefreshCacheSizeAsync();
    }

    // ================= Предзагрузка =================

    private void BuildPrefetchSection()
    {
        SidePanelContent.Children.Add(Header(Loc.T("settings.prefetch")));

        SidePanelContent.Children.Add(StepperRow(
            Loc.T("settings.levels") + " ↓",
            _settings.PrefetchMinZoom,
            0,
            TileMath.MaxZoom,
            1,
            value =>
            {
                _settings.PrefetchMinZoom = Math.Min(value, _settings.PrefetchMaxZoom);
                ShowSettings();
                SaveSettingsInBackground();
            }));

        SidePanelContent.Children.Add(StepperRow(
            Loc.T("settings.levels") + " ↑",
            _settings.PrefetchMaxZoom,
            0,
            TileMath.MaxZoom,
            1,
            value =>
            {
                _settings.PrefetchMaxZoom = Math.Max(value, _settings.PrefetchMinZoom);
                ShowSettings();
                SaveSettingsInBackground();
            }));

        _areaButton = TextButton(Loc.T("settings.loadArea"), "PrimaryButton", (_, _) => StartAreaDownload());
        _areaProgressText = Label(string.Empty, "Muted");
        _areaProgressText.Margin = new Thickness(0, 6, 0, 0);

        SidePanelContent.Children.Add(_areaButton);
        SidePanelContent.Children.Add(_areaProgressText);
    }
}
/// <summary>
/// Нижняя часть панели настроек: объекты на карте, файл и приложение.
/// </summary>
public partial class MainWindow
{
    // ================= Объекты =================

    private void BuildObjectsSection()
    {
        SidePanelContent.Children.Add(Header(Loc.T("settings.objects")));

        if (Session.Document.Features.Count == 0)
        {
            SidePanelContent.Children.Add(Label(Loc.T("settings.emptyObjects"), "Muted"));
            return;
        }

        foreach (TileMap.Core.Maps.MapFeature feature in Session.Document.Features)
        {
            Grid row = new() { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock name = Label(feature.Name, "Body");
            name.VerticalAlignment = VerticalAlignment.Center;
            name.TextTrimming = TextTrimming.CharacterEllipsis;

            Button remove = TextButton("×", "FlatButton", (_, _) =>
            {
                Session.Document.Remove(feature.Id);
                ShowSettings();
            });

            remove.Padding = new Thickness(10, 2, 10, 4);
            remove.FontSize = 16;
            remove.ToolTip = Loc.T("feature.delete");

            Grid.SetColumn(name, 0);
            Grid.SetColumn(remove, 1);
            row.Children.Add(name);
            row.Children.Add(remove);

            SidePanelContent.Children.Add(row);
        }
    }

    // ================= Файл карты =================

    private void BuildFileSection()
    {
        SidePanelContent.Children.Add(Header(Loc.T("settings.file")));

        SidePanelContent.Children.Add(ButtonsRow(
            TextButton(Loc.T("settings.saveMap"), "PrimaryButton", (_, _) => _ = SaveMapAsync(false)),
            TextButton(Loc.T("settings.openMap"), "FlatButton", (_, _) => _ = OpenMapAsync()),
            TextButton(Loc.T("settings.newMap"), "FlatButton", (_, _) => NewMap())));

        if (Session.Workspace.CurrentMapFile is { } file)
        {
            TextBlock path = Label(Path.GetFileName(file), "Muted");
            path.Margin = new Thickness(0, 8, 0, 0);
            path.TextTrimming = TextTrimming.CharacterEllipsis;
            SidePanelContent.Children.Add(path);
        }
    }

    private void NewMap()
    {
        Session.Document.ClearFeatures();
        Session.Cancel();
        Session.Workspace.CurrentMapFile = null;
        CloseSidePanel();
    }

    // ================= Приложение =================

    private void BuildAppSection()
    {
        SidePanelContent.Children.Add(Header(Loc.T("settings.app")));

        SidePanelContent.Children.Add(ButtonsRow(
            TextButton(Loc.T("settings.importPhotos"), "FlatButton", (_, _) => _ = ImportPhotosAsync()),
            TextButton(Loc.T("settings.help"), "FlatButton", (_, _) => ToggleHelp())));

        TextBlock folder = Label(Loc.T("settings.folder"), "Muted");
        folder.Margin = new Thickness(0, 14, 0, 0);
        SidePanelContent.Children.Add(folder);

        TextBox path = new()
        {
            Text = _paths.RootFolder,
            Style = (Style)FindResource("InputBox"),
            IsReadOnly = true,
            Margin = new Thickness(0, 6, 0, 0),
            FontSize = 11.5,
        };

        SidePanelContent.Children.Add(path);
        SidePanelContent.Children.Add(Label(Loc.T("settings.about"), "Muted"));
    }

    // ================= Мелкие элементы интерфейса =================

    private TextBlock Label(string text, string style) => new()
    {
        Text = text,
        Style = (Style)FindResource(style),
        TextWrapping = TextWrapping.Wrap,
    };

    private TextBlock Header(string text) => new()
    {
        Text = text,
        Style = (Style)FindResource("Section"),
    };

    private Button TextButton(string text, string style, RoutedEventHandler onClick)
    {
        Button button = new()
        {
            Content = text,
            Style = (Style)FindResource(style),
            Margin = new Thickness(0, 2, 0, 2),
        };

        button.Click += onClick;
        return button;
    }

    private WrapPanel ButtonsRow(params UIElement[] items)
    {
        WrapPanel panel = new() { Margin = new Thickness(0, 6, 0, 0) };

        foreach (UIElement item in items)
        {
            if (item is FrameworkElement element)
            {
                element.Margin = new Thickness(0, 0, 8, 6);
            }

            panel.Children.Add(item);
        }

        return panel;
    }

    /// <summary>Строка с названием слева и переключателем справа.</summary>
    private UIElement ToggleRow(string title, bool value, Action<bool> onChanged)
    {
        Grid row = new() { Margin = new Thickness(0, 4, 0, 4) };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBlock text = Label(title, "Body");
        text.VerticalAlignment = VerticalAlignment.Center;

        ToggleSwitch toggle = new() { IsChecked = value, VerticalAlignment = VerticalAlignment.Center };
        toggle.Checked += (_, _) => onChanged(toggle.IsChecked);

        Grid.SetColumn(text, 0);
        Grid.SetColumn(toggle, 1);
        row.Children.Add(text);
        row.Children.Add(toggle);
        return row;
    }

    /// <summary>Строка с числом и кнопками «−» и «+».</summary>
    private UIElement StepperRow(string title, int value, int min, int max, int step, Action<int> onChanged)
    {
        Grid row = new() { Margin = new Thickness(0, 4, 0, 4) };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        TextBlock text = Label(title, "Body");
        text.VerticalAlignment = VerticalAlignment.Center;

        StackPanel controls = new()
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
        };

        TextBlock number = Label(value.ToString(), "Body");
        number.MinWidth = 46;
        number.TextAlignment = TextAlignment.Center;
        number.VerticalAlignment = VerticalAlignment.Center;

        Button minus = TextButton("−", "FlatButton", (_, _) =>
        {
            int next = Math.Max(min, value - step);
            if (next != value)
            {
                value = next;
                number.Text = value.ToString();
                onChanged(value);
            }
        });

        Button plus = TextButton("+", "FlatButton", (_, _) =>
        {
            int next = Math.Min(max, value + step);
            if (next != value)
            {
                value = next;
                number.Text = value.ToString();
                onChanged(value);
            }
        });

        minus.Padding = new Thickness(12, 2, 12, 4);
        plus.Padding = new Thickness(12, 2, 12, 4);

        controls.Children.Add(minus);
        controls.Children.Add(number);
        controls.Children.Add(plus);

        Grid.SetColumn(text, 0);
        Grid.SetColumn(controls, 1);
        row.Children.Add(text);
        row.Children.Add(controls);
        return row;
    }

    /// <summary>Строка выбора одного варианта из нескольких.</summary>
    private UIElement ChoiceRow(string title, params (string Text, bool Active, Action Pick)[] options)
    {
        StackPanel panel = new() { Margin = new Thickness(0, 4, 0, 6) };
        panel.Children.Add(Label(title, "Body"));

        WrapPanel buttons = new() { Margin = new Thickness(0, 6, 0, 0) };

        foreach ((string text, bool active, Action pick) in options)
        {
            Button button = new()
            {
                Content = text,
                Style = (Style)FindResource(active ? "PrimaryButton" : "FlatButton"),
                Margin = new Thickness(0, 0, 6, 0),
            };

            button.Click += (_, _) => pick();
            buttons.Children.Add(button);
        }

        panel.Children.Add(buttons);
        return panel;
    }
}
