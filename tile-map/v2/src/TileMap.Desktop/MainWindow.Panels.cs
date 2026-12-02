using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TileMap.Core.Tiles;
using TileMap.Desktop.Localization;
using TileMap.Desktop.Rendering;
using TileMap.Desktop.Theme;

namespace TileMap.Desktop;

/// <summary>
/// Выдвижная панель справа: список подложек и справка.
/// Панель выезжает поверх карты и закрывается по Esc или щелчку мимо.
/// </summary>
public partial class MainWindow
{
    /// <summary>Показывает список провайдеров в правой панели.</summary>
    private void ShowProviders()
    {
        SidePanelTitle.Text = Loc.T("providers.providers");
        SidePanelContent.Children.Clear();

        TextBlock hint = Label(Loc.T("providers.hint"), "Muted");
        hint.Margin = new Thickness(0, 0, 0, 10);
        SidePanelContent.Children.Add(hint);

        foreach (string family in Families())
        {
            SidePanelContent.Children.Add(ProviderRow(family));
        }

        OpenSidePanel();
    }

    /// <summary>Семейства карт в порядке появления в настройках.</summary>
    private List<string> Families()
    {
        List<string> families = [];

        foreach (TileSource source in _settings.Sources)
        {
            if (!families.Contains(source.FamilyId, StringComparer.OrdinalIgnoreCase))
            {
                families.Add(source.FamilyId);
            }
        }

        return families;
    }

    /// <summary>Виды карты одного провайдера.</summary>
    private List<TileSource> StylesOf(string family) =>
        [.. _settings.Sources.Where(source => string.Equals(source.FamilyId, family, StringComparison.OrdinalIgnoreCase))];

    private UIElement ProviderRow(string family)
    {
        TileSource? current = StylesOf(family).Find(source => source.Id == Session.Workspace.Source.Id);
        List<TileSource> styles = StylesOf(family);
        TileSource shown = current ?? styles[0];

        Grid content = new();
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel texts = new();
        texts.Children.Add(Label(shown.ProviderName, "Body"));

        string state = styles.TrueForAll(style => style.IsConfigured)
            ? string.Join(" · ", styles.Select(style => StyleLabel(style)))
            : Loc.T("providers.needKey");

        // Часть поставщиков покрывает не всю Землю: без этой подписи
        // пустые квадраты выглядят как поломка (2ГИС вне России и СНГ).
        string coverage = styles.Select(style => style.Coverage).FirstOrDefault(text => text.Length > 0) ?? string.Empty;
        if (coverage.Length > 0)
        {
            state = $"{state} · {Loc.T("providers.coverage")}: {coverage}";
        }

        TextBlock subtitle = Label(state, "Muted");
        subtitle.FontSize = 11.5;
        subtitle.TextWrapping = TextWrapping.Wrap;
        texts.Children.Add(subtitle);

        content.Children.Add(texts);

        if (current is not null)
        {
            var check = Icons.Make(Icons.Check, 16, Palette.Brush(Palette.Current.Accent));
            check.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(check, 1);
            content.Children.Add(check);
        }

        Button button = new()
        {
            Content = content,
            Style = (Style)FindResource("ChipButton"),
            Margin = new Thickness(0, 0, 0, 8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };

        button.Click += (_, _) => PickFavoriteStyle(styles);
        return button;
    }

    /// <summary>Включает провайдера: остаётся текущий вид, если он у него есть.</summary>
    private void PickFavoriteStyle(List<TileSource> styles)
    {
        string? currentStyle = Session.Workspace.Source.StyleName;

        TileSource target = styles.Find(style => style.StyleName == currentStyle)
            ?? styles.Find(style => style.IsConfigured)
            ?? styles[0];

        PickSource(target);
    }

    /// <summary>
    /// Выпадающий список у плашки подложки: все доступные виды карты,
    /// сгруппированные по провайдеру.
    /// </summary>
    private void ShowSourceMenu()
    {
        SourceMenuContent.Children.Clear();

        // В плашке переключаются только виды того провайдера, который выбран
        // кнопкой слоёв справа. Сам провайдер здесь не меняется.
        List<TileSource> styles = StylesOf(Session.Workspace.Source.FamilyId);

        TextBlock header = Label(Session.Workspace.Source.ProviderName, "Muted");
        header.FontSize = 11;
        header.Margin = new Thickness(8, 4, 8, 6);
        SourceMenuContent.Children.Add(header);

        foreach (TileSource source in styles)
        {
            SourceMenuContent.Children.Add(SourceMenuItem(source));
        }

        SourceMenu.IsOpen = true;
    }

    /// <summary>Подпись вида карты на языке интерфейса.</summary>
    private static string StyleLabel(TileSource source)
    {
        string key = $"style.{source.StyleName}";
        string label = Loc.T(key);
        return label == key ? source.StyleName : label;
    }

    private UIElement SourceMenuItem(TileSource source)
    {
        bool active = source.Id == Session.Workspace.Source.Id;

        Grid content = new();
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel texts = new();
        texts.Children.Add(Label(StyleLabel(source), "Body"));

        if (!source.IsConfigured)
        {
            TextBlock needKey = Label(Loc.T("providers.needKey"), "Muted");
            needKey.FontSize = 11;
            texts.Children.Add(needKey);
        }

        content.Children.Add(texts);

        if (active)
        {
            var check = Icons.Make(Icons.Check, 16, Palette.Brush(Palette.Current.Accent));
            check.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(check, 1);
            content.Children.Add(check);
        }

        Button button = new()
        {
            Content = content,
            Style = (Style)FindResource("MenuRowButton"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };

        button.Click += (_, _) =>
        {
            SourceMenu.IsOpen = false;
            PickSource(source);
        };

        return button;
    }

    private void PickSource(TileSource source)
    {
        if (!source.IsConfigured)
        {
            ShowToast(Loc.T("status.needKey"));
            ShowSettings();
            return;
        }

        if (source.Id == Session.Workspace.Source.Id)
        {
            CloseSidePanel();
            return;
        }

        Session.UseSource(source.Id);
        ApplyChrome();
        UpdateView();
        Map.Refresh();
        CloseSidePanel();
    }

    /// <summary>Плавно показывает панель справа.</summary>
    private void OpenSidePanel()
    {
        Dimmer.Visibility = Visibility.Visible;
        SidePanel.Visibility = Visibility.Visible;

        TranslateTransform slide = new(360, 0);
        SidePanel.RenderTransform = slide;

        DoubleAnimation animation = new(0, TimeSpan.FromMilliseconds(150))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };

        slide.BeginAnimation(TranslateTransform.XProperty, animation);
    }

    /// <summary>Закрывает панель и снимает затемнение.</summary>
    private void CloseSidePanel()
    {
        SidePanel.Visibility = Visibility.Collapsed;
        Dimmer.Visibility = Visibility.Collapsed;
        HelpPanel.Visibility = Visibility.Collapsed;
    }

    /// <summary>Показывает или прячет справку по клавишам.</summary>
    private void ToggleHelp()
    {
        if (HelpPanel.Visibility == Visibility.Visible)
        {
            HelpPanel.Visibility = Visibility.Collapsed;
            return;
        }

        BuildHelp();
        HelpPanel.Visibility = Visibility.Visible;
    }

    private void BuildHelp()
    {
        HelpTitle.Text = Loc.T("help.title");
        HelpCloseButton.Content = Loc.T("help.close");
        HelpContent.Children.Clear();

        HelpContent.Children.Add(Header(Loc.T("help.shortcuts")));

        (string Keys, string What)[] rows = Loc.IsRussian
            ?
            [
                ("F1", "эта справка"),
                ("+ / −", "приблизить и отдалить (или колесо мыши)"),
                ("стрелки", "сдвинуть карту"),
                ("M", "поставить метку"),
                ("L", "линейка: мерить расстояние"),
                ("P", "где я: показать свой город"),
                ("Enter", "закончить линию"),
                ("Delete", "удалить выделенный объект"),
                ("Ctrl+S / Ctrl+O", "сохранить и открыть карту"),
                ("Esc", "отменить инструмент, закрыть панель"),
            ]
            :
            [
                ("F1", "this help"),
                ("+ / −", "zoom in and out (or the mouse wheel)"),
                ("arrows", "move the map"),
                ("M", "place a marker"),
                ("L", "ruler: measure distance"),
                ("P", "where am I: show my city"),
                ("Enter", "finish the line"),
                ("Delete", "delete the selected object"),
                ("Ctrl+S / Ctrl+O", "save and open a map"),
                ("Esc", "cancel tool, close the panel"),
            ];

        foreach ((string keys, string what) in rows)
        {
            HelpContent.Children.Add(HelpRow(keys, what));
        }

        HelpContent.Children.Add(Header(Loc.T("help.console")));

        foreach (string command in new[]
        {
            "tilemap --help",
            "tilemap sources",
            "tilemap tile 55.7539 37.6208 12 --save",
            "tilemap prefetch 55.74 37.59 55.77 37.66 10 13",
            "tilemap selftest",
        })
        {
            TextBlock line = Label(command, "Muted");
            line.FontFamily = new FontFamily("Consolas");
            line.Margin = new Thickness(0, 2, 0, 2);
            HelpContent.Children.Add(line);
        }
    }

    private UIElement HelpRow(string keys, string what)
    {
        Grid row = new() { Margin = new Thickness(0, 3, 0, 3) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        row.ColumnDefinitions.Add(new ColumnDefinition());

        Border chip = new()
        {
            Background = Palette.Brush(Palette.Current.SurfaceHover),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = Label(keys, "Muted"),
        };

        TextBlock text = Label(what, "Body");
        text.VerticalAlignment = VerticalAlignment.Center;

        Grid.SetColumn(chip, 0);
        Grid.SetColumn(text, 1);
        row.Children.Add(chip);
        row.Children.Add(text);
        return row;
    }
}
