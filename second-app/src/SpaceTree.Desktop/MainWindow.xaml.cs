using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SpaceTree.Core.Settings;
using SpaceTree.Desktop.Services;
using SpaceTree.Desktop.ViewModels;

namespace SpaceTree.Desktop;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private bool _isClosing;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.SettingsEditor = EditSettings;
        _viewModel.FocusFilterRequested += (_, _) => FocusFilter();
        _viewModel.SettingsApplied += OnSettingsApplied;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        Loaded += OnLoaded;
        Closing += OnClosing;
        PathBox.KeyDown += OnPathBoxKeyDown;

        ThemeManager.Apply(viewModel.Settings);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Settings.WindowWidth >= MinWidth &&
            _viewModel.Settings.WindowHeight >= MinHeight)
        {
            Width = _viewModel.Settings.WindowWidth;
            Height = _viewModel.Settings.WindowHeight;
        }

        if (_viewModel.Settings.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }

        PathBox.Focus();
        PathBox.SelectAll();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_isClosing)
        {
            return;
        }

        _isClosing = true;
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        _viewModel.SaveWindowState(bounds.Width, bounds.Height, WindowState == WindowState.Maximized);
        _viewModel.Dispose();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.HasTree))
        {
            // Подсказка о пустом дереве обновляется автоматически через привязку.
        }
    }

    private void OnSettingsApplied(object? sender, AppSettings settings)
    {
        ThemeManager.Apply(settings);
    }

    private async void OnTreeItemExpanded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not TreeViewItem { DataContext: NodeViewModel node })
        {
            return;
        }

        if (node.IsUnloadedDirectory)
        {
            await _viewModel.EnsureChildrenAsync(node);
        }
    }

    private void OnTreeSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is NodeViewModel node)
        {
            _viewModel.SelectNode(node);
        }
    }

    private void OnTreePreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        var container = ItemsControl.ContainerFromElement(Tree, source) as TreeViewItem;
        if (container is not null)
        {
            container.IsSelected = true;
            container.Focus();
        }
    }

    private async void OnTreeMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source ||
            IsInsideExpander(source) ||
            ItemsControl.ContainerFromElement(Tree, source) is not TreeViewItem container ||
            container.DataContext is not NodeViewModel node)
        {
            return;
        }

        await OpenNodeAsync(node);
        e.Handled = true;
    }

    /// <summary>
    /// Двойной клик по стрелке раскрытия не должен открывать папку —
    /// она только раскрывает/сворачивает узел.
    /// </summary>
    private static bool IsInsideExpander(DependencyObject source)
    {
        var current = source;

        while (current is not null)
        {
            if (current is System.Windows.Controls.Primitives.ToggleButton)
            {
                return true;
            }

            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private async Task OpenNodeAsync(NodeViewModel node)
    {
        if (node.IsPlaceholder || !node.IsDirectory)
        {
            return;
        }

        await _viewModel.OpenNodeAsync(node);
    }

    private async void OnRecentMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (RecentList.SelectedItem is not RecentFileViewModel recent)
        {
            return;
        }

        await _viewModel.NavigateToNodeAsync(recent.Node);
    }

    private void OnPathBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel.ScanCommand.CanExecute(null))
        {
            _viewModel.ScanCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void FocusFilter()
    {
        FilterBox.Focus();
        FilterBox.SelectAll();
    }

    private AppSettings? EditSettings(AppSettings settings)
    {
        var window = new SettingsWindow(settings) { Owner = this };
        return window.ShowDialog() == true ? window.Settings : null;
    }
}
