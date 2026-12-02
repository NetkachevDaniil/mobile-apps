using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TileMap.Core.Geo;
using TileMap.Core.Maps;
using TileMap.Core.Rendering;
using TileMap.Core.Settings;
using TileMap.Core.Storage;
using TileMap.Core.Workspace;
using TileMap.Desktop.Controls;
using TileMap.Desktop.Localization;
using TileMap.Desktop.Services;
using TileMap.Desktop.Theme;

namespace TileMap.Desktop;

/// <summary>
/// Главное окно: карта на весь экран, кнопки поверх неё и выдвижная панель
/// настроек справа. Логика карты живёт в библиотеке TileMap.Core,
/// здесь остаётся только связь с элементами управления.
/// </summary>
public partial class MainWindow : Window
{
    private readonly AppPaths _paths = AppPaths.Default();
    private AppSettings _settings = new();
    private MapWorkspace? _workspace;
    private MapSession? _session;
    private DispatcherTimer? _toastTimer;

    /// <summary>Создаёт окно и подписывается на загрузку.</summary>
    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;

        // Полоса заголовка создаётся раньше загрузки — красим её сразу.
        SourceInitialized += (_, _) => WindowTheme.Apply(this, _settings.Theme);
    }

    /// <summary>Рабочее состояние карты.</summary>
    private MapSession Session => _session ?? throw new InvalidOperationException("Карта ещё не готова.");

    /// <summary>Настройки пользователя.</summary>
    private AppSettings Settings => _settings;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await LoadSettingsAsync();
            CreateSession();
            WireButtons();
            ApplyTheme();
            ApplyChrome();
            UpdateView();
            UpdateState();
        }
        catch (Exception exception)
        {
            MessageBox.Show($"Не удалось открыть карту:\n{exception.Message}", "TileMap");
        }
    }

    private async Task LoadSettingsAsync()
    {
        try
        {
            _settings = await SettingsStore.LoadAsync(_paths.SettingsFile);
        }
        catch (InvalidDataException)
        {
            // Файл настроек испорчен — начинаем с чистых значений.
            _settings = new AppSettings();
        }

        _settings.EnsureDefaultSources();
        Loc.Language = _settings.Language;
    }

    private void CreateSession()
    {
        _workspace = new MapWorkspace(_paths, _settings);
        _workspace.Camera.MaxZoom = _workspace.Source.MaxZoom;

        _session = new MapSession(_workspace);
        _session.VisualChanged += (_, _) => Map.Refresh();
        _session.StateChanged += (_, _) => UpdateState();
        _session.Tiles.Ready += (_, _) => Map.Refresh();
        _session.ZoomLimitChanged += OnZoomLimitChanged;

        Map.Session = _session;
        Map.MapClick += OnMapClick;
        Map.ViewChanged += (_, _) => UpdateView();
        Map.CursorMoved += (_, _) => UpdateCursor();

        // Открываем там же, где закрыли: карта не прыгает к Москве каждый раз.
        _workspace.Camera.SetView(
            new GeoPoint(_settings.StartLatitude, _settings.StartLongitude),
            _settings.StartZoom);
    }

    /// <summary>Запоминает место и уровень, чтобы следующее открытие началось с них.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);

        if (_workspace is null || e.Cancel)
        {
            return;
        }

        _settings.StartLatitude = _workspace.Camera.Center.Latitude;
        _settings.StartLongitude = _workspace.Camera.Center.Longitude;
        _settings.StartZoom = _workspace.Camera.Zoom;

        try
        {
            SettingsStore.SaveAsync(_settings, _paths.SettingsFile).GetAwaiter().GetResult();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // Не сохранилось — настройки останутся прежними, приложение закроется.
        }
    }

    /// <summary>Применяет тему и перекрашивает окно, включая системный заголовок.</summary>
    private void ApplyTheme()
    {
        ThemeManager.Apply(_settings.Theme);

        if (IsLoaded)
        {
            WindowTheme.Apply(this, _settings.Theme);
        }

        ApplyIcons();
        Map.Refresh();
    }

    /// <summary>Значки и подписи кнопок — собираются в коде, чтобы менять цвет темы.</summary>
    private void ApplyIcons()
    {
        SolidColorBrush text = ThemeManager.TextBrush;
        SolidColorBrush accentText = ThemeManager.AccentTextBrush;

        SetIcon(ZoomInButton, Icons.Plus, text);
        SetIcon(ZoomOutButton, Icons.Minus, text);
        SetIcon(MarkerButton, Icons.Pin, _session?.Mode == EditMode.Marker ? accentText : text, _session?.Mode == EditMode.Marker);
        SetIcon(MeasureButton, Icons.Ruler, _session?.Mode == EditMode.Measure ? accentText : text, _session?.Mode == EditMode.Measure);
        SetIcon(LocateButton, Icons.Crosshair, text);
        SetIcon(FeaturesButton, _session?.ShowFeatures != false ? Icons.Eye : Icons.EyeOff, text);
        SetIcon(LayersButton, Icons.Layers, text);
        SetIcon(SettingsButton, Icons.Tune, text);
        SetIcon(SidePanelCloseButton, Icons.Close, text);
        SetIcon(HelpCloseButton, Icons.Check, accentText);
    }

    private void SetIcon(Button button, string pathData, Brush brush, bool active = false)
    {
        button.Content = Icons.Make(pathData, 19, brush);
        button.Tag = active ? "active" : null;
        button.ToolTip = null;
    }

    /// <summary>Тексты кнопок зависят от языка, поэтому собираются здесь.</summary>
    private void ApplyChrome()
    {
        Title = Loc.T("title");
        SourceButton.Content = BuildSourceChip();
        SourceButton.ToolTip = Loc.T("tool.source");
        LanguageButton.Content = Loc.IsRussian ? "EN" : "RU";

        MarkerButton.ToolTip = Loc.T("tool.marker");
        MeasureButton.ToolTip = Loc.T("tool.measure");
        LayersButton.ToolTip = Loc.T("tool.layers");
        SettingsButton.ToolTip = Loc.T("tool.settings");
        ZoomInButton.ToolTip = Loc.T("tool.zoomIn");
        ZoomOutButton.ToolTip = Loc.T("tool.zoomOut");
        FeaturesButton.ToolTip = Loc.T("tool.features");
        LocateButton.ToolTip = Loc.T("tool.locate");

        UndoButton.Content = Loc.T("hint.undoPoint");
        FinishButton.Content = Loc.T("hint.finish");
        CancelButton.Content = Loc.T("hint.cancel");
        FeatureRenameButton.Content = Loc.T("feature.rename");
        FeatureDeleteButton.Content = Loc.T("feature.delete");
        FeatureCloseButton.Content = Loc.T("feature.close");
        HelpCloseButton.Content = Loc.T("help.close");
        SidePanelTitle.Text = Loc.T("settings.title");
        HelpTitle.Text = Loc.T("help.title");
    }

    private UIElement BuildSourceChip()
    {
        StackPanel panel = new() { Orientation = Orientation.Horizontal };

        panel.Children.Add(Icons.Make(Icons.Layers, 16, ThemeManager.MutedBrush));
        panel.Children.Add(new TextBlock
        {
            // В плашке видно и провайдера, и вид карты: «Яндекс · Спутник».
            Text = _workspace is null
                ? string.Empty
                : $"{_workspace.Source.ProviderName} · {StyleLabel(_workspace.Source)}",
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Style = (Style)FindResource("Body"),
        });

        return panel;
    }

    /// <summary>Масштаб, координаты и авторство — обновляются при каждом движении.</summary>
    private void UpdateView()
    {
        if (_workspace is null)
        {
            return;
        }

        MapCamera camera = _workspace.Camera;
        ScaleBar bar = ScaleBar.Compute(camera.MetersPerPixel, 140, Loc.IsRussian);

        ScaleText.Text = bar.Label;
        ScaleLine.Width = Math.Max(24, Math.Min(180, bar.Pixels));
        AttributionText.Text = _workspace.Source.Attribution;

        // Дальше обзорного уровня карта не приближается: кнопка «+» гаснет.
        ZoomInButton.IsEnabled = _session?.IsZoomLocked != true;

        UpdateCursor();
    }

    private void UpdateCursor()
    {
        if (_workspace is null)
        {
            return;
        }

        string coordinates = Map.CursorPoint is { } point && _settings.ShowCoordinates
            ? point.ToDisplayString()
            : string.Empty;

        // В строке только координаты курсора: уровень виден по масштабной линейке.
        CursorText.Text = coordinates;
        CursorText.Visibility = coordinates.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Состояние инструментов и подсказок.</summary>
    private void UpdateState()
    {
        if (_session is null)
        {
            return;
        }

        ApplyIcons();
        SourceButton.Content = BuildSourceChip();
        UpdateToolCard();
        UpdateFeatureCard();
    }

    // ================= Кнопки =================

    private void OnZoomIn(object sender, RoutedEventArgs e)
    {
        Session.Camera.ZoomBy(1);
        Map.Refresh();
        UpdateView();
    }

    private void OnZoomOut(object sender, RoutedEventArgs e)
    {
        Session.Camera.ZoomBy(-1);
        Map.Refresh();
        UpdateView();
    }

    private void OnToggleLanguage(object sender, RoutedEventArgs e)
    {
        _settings.Language = Loc.IsRussian ? "en" : "ru";
        Loc.Language = _settings.Language;

        ApplyChrome();
        UpdateState();
        UpdateView();
        SaveSettingsInBackground();
    }

    private void OnFeatures(object sender, RoutedEventArgs e)
    {
        Session.ToggleFeatures();
    }

    private void OnLocate(object sender, RoutedEventArgs e) => _ = LocateAsync();

    /// <summary>
    /// «Где я»: спрашивает примерные координаты по IP и подводит к ним карту.
    /// Точность — город, зато не нужны разрешения системы и служба геолокации.
    /// </summary>
    private async Task LocateAsync()
    {
        ShowToast(Loc.T("status.locating"));

        using IpLocationService service = new();
        GeoPoint? point = await service.TryLocateAsync();

        if (point is not { } located)
        {
            ShowToast(Loc.T("status.locationFailed"));
            return;
        }

        Session.Camera.SetView(located, Math.Max(Session.Camera.Zoom, 13));

        // Ставим точку в найденные координаты: видно, куда именно попали.
        Session.PlaceHere(located);

        Map.Refresh();
        UpdateView();
        UpdateState();
        ShowToast(Loc.T("status.located", located.ToDisplayString()));
    }

    private void OnOpenLayers(object sender, RoutedEventArgs e) => ShowProviders();

    private void OnOpenSettings(object sender, RoutedEventArgs e) => ShowSettings();

    private void OnCloseSidePanel(object sender, RoutedEventArgs e) => CloseSidePanel();

    private void OnDimmerClick(object sender, MouseButtonEventArgs e) => CloseSidePanel();

    /// <summary>Короткое сообщение вверху экрана.</summary>
    private void ShowToast(string text)
    {
        ToastText.Text = text;
        Toast.Visibility = Visibility.Visible;

        _toastTimer?.Stop();
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };
        _toastTimer.Tick += (_, _) =>
        {
            Toast.Visibility = Visibility.Collapsed;
            _toastTimer?.Stop();
        };

        _toastTimer.Start();
    }

    /// <summary>Сохраняет настройки, не заставляя пользователя ждать.</summary>
    private void SaveSettingsInBackground()
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await SettingsStore.SaveAsync(_settings, _paths.SettingsFile);
            }
            catch (Exception)
            {
                // Не сохранилось — не беда, значения останутся в памяти.
            }
        });
    }

    // ================= Клавиатура =================

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Handled)
        {
            return;
        }

        bool control = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

        switch (e.Key)
        {
            case Key.F1:
                ToggleHelp();
                e.Handled = true;
                break;
            case Key.Escape:
                CloseOverlays();
                e.Handled = true;
                break;
            case Key.Add or Key.OemPlus:
                Session.Camera.ZoomBy(1);
                AfterViewChange();
                e.Handled = true;
                break;
            case Key.Subtract or Key.OemMinus:
                Session.Camera.ZoomBy(-1);
                AfterViewChange();
                e.Handled = true;
                break;
            case Key.M when !control:
                Session.SetMode(Session.Mode == EditMode.Marker ? EditMode.Browse : EditMode.Marker);
                e.Handled = true;
                break;
            case Key.L when !control:
                Session.SetMode(Session.Mode == EditMode.Measure ? EditMode.Browse : EditMode.Measure);
                e.Handled = true;
                break;
            case Key.P when !control:
                _ = LocateAsync();
                e.Handled = true;
                break;
            case Key.S when control:
                _ = SaveMapAsync(false);
                e.Handled = true;
                break;
            case Key.O when control:
                _ = OpenMapAsync();
                e.Handled = true;
                break;
            case Key.Delete:
                DeleteSelectedFeature();
                e.Handled = true;
                break;
            case Key.Enter when Session.Mode == EditMode.Measure:
                _ = FinishRouteFromKeyboard();
                e.Handled = true;
                break;
            case Key.Left:
                Session.Camera.PanBy(90, 0);
                AfterViewChange();
                e.Handled = true;
                break;
            case Key.Right:
                Session.Camera.PanBy(-90, 0);
                AfterViewChange();
                e.Handled = true;
                break;
            case Key.Up:
                Session.Camera.PanBy(0, 90);
                AfterViewChange();
                e.Handled = true;
                break;
            case Key.Down:
                Session.Camera.PanBy(0, -90);
                AfterViewChange();
                e.Handled = true;
                break;
        }
    }

    private void AfterViewChange()
    {
        Map.Refresh();
        UpdateView();
    }

    /// <summary>
    /// Предел приближения изменился. Когда упираемся в него, кнопка «+»
    /// гаснет, а вверху появляется объяснение: подробной карты здесь нет.
    /// </summary>
    private void OnZoomLimitChanged(object? sender, EventArgs e)
    {
        if (_session is null)
        {
            return;
        }

        bool locked = _session.IsZoomLocked;
        ZoomInButton.IsEnabled = !locked;

        if (locked)
        {
            ShowToast(Loc.T("status.zoomLocked", _session.Workspace.Source.ProviderName));
        }
    }

    private void CloseOverlays()
    {
        if (HelpPanel.Visibility == Visibility.Visible)
        {
            HelpPanel.Visibility = Visibility.Collapsed;
            return;
        }

        if (SidePanel.Visibility == Visibility.Visible)
        {
            CloseSidePanel();
            return;
        }

        Session.Cancel();
    }
}
