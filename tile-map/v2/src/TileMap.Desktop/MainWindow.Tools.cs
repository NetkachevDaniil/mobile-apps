using System.Windows;
using System.Windows.Input;
using TileMap.Core.Geo;
using TileMap.Core.Maps;
using TileMap.Desktop.Controls;
using TileMap.Desktop.Localization;
using TileMap.Desktop.Rendering;
using TileMap.Desktop.Services;

namespace TileMap.Desktop;

/// <summary>
/// Инструменты карты: метка, линейка, карточка объекта.
/// Вынесено в отдельный файл, чтобы главный класс окна не разрастался.
/// </summary>
public partial class MainWindow
{
    /// <summary>Подключает кнопки к обработчикам (вызывается один раз).</summary>
    private void WireButtons()
    {
        ZoomInButton.Click += OnZoomIn;
        ZoomOutButton.Click += OnZoomOut;
        LanguageButton.Click += OnToggleLanguage;
        // Плашка подложки раскрывает список видов карты, кнопка справа — провайдеров.
        SourceButton.Click += (_, _) => ShowSourceMenu();
        LayersButton.Click += OnOpenLayers;
        SettingsButton.Click += OnOpenSettings;
        FeaturesButton.Click += OnFeatures;
        LocateButton.Click += OnLocate;
        SidePanelCloseButton.Click += OnCloseSidePanel;

        MarkerButton.Click += OnMarkerTool;
        MeasureButton.Click += OnMeasureTool;
        UndoButton.Click += OnUndoPoint;
        FinishButton.Click += OnFinishRoute;
        CancelButton.Click += OnCancelTool;

        FeatureRenameButton.Click += OnRenameFeature;
        FeatureDeleteButton.Click += OnDeleteFeature;
        FeatureCloseButton.Click += OnCloseFeature;
        HelpCloseButton.Click += (_, _) => ToggleHelp();
    }

    private void OnMarkerTool(object sender, RoutedEventArgs e)
    {
        Session.SetMode(Session.Mode == EditMode.Marker ? EditMode.Browse : EditMode.Marker);
    }

    private void OnMeasureTool(object sender, RoutedEventArgs e)
    {
        Session.SetMode(Session.Mode == EditMode.Measure ? EditMode.Browse : EditMode.Measure);
    }

    private void OnUndoPoint(object sender, RoutedEventArgs e) => Session.RemoveLastDraftPoint();

    private void OnFinishRoute(object sender, RoutedEventArgs e)
    {
        MapPolyline? route = Session.FinishRoute();
        if (route is not null)
        {
            ShowToast(Loc.T("status.routeAdded", route.Name));
        }
    }

    private void OnCancelTool(object sender, RoutedEventArgs e) => Session.Cancel();

    /// <summary>Щелчок по карте: сначала ищем объект под курсором, потом инструмент.</summary>
    private void OnMapClick(object? sender, MapClickEventArgs e)
    {
        if (_session is null)
        {
            return;
        }

        string? hit = MapHitTest.Find(Session.Camera, Session.Document.Features, e.Screen);
        if (hit is not null)
        {
            Session.Select(hit);
            return;
        }

        switch (Session.Mode)
        {
            case EditMode.Marker:
                MapMarker marker = Session.PlaceMarker(e.Point);
                ShowToast(Loc.T("status.markerAdded", marker.Name));
                break;
            case EditMode.Measure:
                Session.AddDraftPoint(e.Point);
                break;
            default:
                Session.Select(null);
                break;
        }
    }

    /// <summary>Карточка подсказки внизу: показывается, пока включён инструмент.</summary>
    private void UpdateToolCard()
    {
        if (_session is null || Session.Mode == EditMode.Browse)
        {
            ToolCard.Visibility = Visibility.Collapsed;
            return;
        }

        bool measuring = Session.Mode == EditMode.Measure;
        int points = Session.Draft.Count;

        ToolHint.Text = measuring
            ? (points == 0
                ? Loc.T("hint.measure")
                : $"{Loc.T("hint.points")}: {points} · {Loc.T("hint.length")}: {GeoDistance.Format(Session.DraftLength, Loc.IsRussian)}")
            : Loc.T("hint.marker");

        UndoButton.Visibility = measuring ? Visibility.Visible : Visibility.Collapsed;
        FinishButton.Visibility = measuring ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.Visibility = measuring ? Visibility.Visible : Visibility.Collapsed;

        UndoButton.IsEnabled = points > 0;
        FinishButton.IsEnabled = points >= 2;

        ToolCard.Visibility = Visibility.Visible;
    }

    /// <summary>Карточка выделенного объекта.</summary>
    private void UpdateFeatureCard()
    {
        if (_session?.SelectedId is not { } id || Session.Document.Find(id) is not { } feature)
        {
            FeatureCard.Visibility = Visibility.Collapsed;
            return;
        }

        FeatureTitle.Text = feature.Name;
        FeatureNameBox.Text = feature.Name;
        FeatureInfo.Text = Describe(feature);

        FeatureCard.Visibility = Visibility.Visible;
        ToolCard.Visibility = Visibility.Collapsed;
    }

    private string Describe(MapFeature feature)
    {
        string kind = feature switch
        {
            MapMarker => Loc.T("feature.marker"),
            MapPolyline => Loc.T("feature.route"),
            MapPhoto => Loc.T("feature.photo"),
            _ => string.Empty,
        };

        string details = feature switch
        {
            MapMarker marker => marker.Location.ToDisplayString(),
            MapPolyline line => $"{line.Points.Count} · {GeoDistance.Format(line.LengthMeters, Loc.IsRussian)}",
            MapPhoto photo => $"{photo.FileName} · {photo.Location.ToDisplayString()}",
            _ => string.Empty,
        };

        return $"{kind} · {details}";
    }

    private void OnRenameFeature(object sender, RoutedEventArgs e)
    {
        if (_session?.SelectedId is not { } id)
        {
            return;
        }

        if (Session.Document.Rename(id, FeatureNameBox.Text))
        {
            ShowToast(Loc.T("feature.rename"));
            UpdateFeatureCard();
        }
    }

    private void OnDeleteFeature(object sender, RoutedEventArgs e) => DeleteSelectedFeature();

    private void DeleteSelectedFeature()
    {
        if (_session?.SelectedId is not { } id)
        {
            return;
        }

        Session.Document.Remove(id);
        Session.Select(null);
    }

    private void OnCloseFeature(object sender, RoutedEventArgs e) => Session.Select(null);
}
/// <summary>Завершение линии с клавиатуры (Enter).</summary>
public partial class MainWindow
{
    private Task FinishRouteFromKeyboard()
    {
        MapPolyline? route = Session.FinishRoute();
        if (route is not null)
        {
            ShowToast(Loc.T("status.routeAdded", route.Name));
        }

        Map.Refresh();
        UpdateView();
        return Task.CompletedTask;
    }
}
