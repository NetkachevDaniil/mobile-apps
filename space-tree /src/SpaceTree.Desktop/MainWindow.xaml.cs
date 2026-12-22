using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using SpaceTree.Core.Analysis;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Management;
using SpaceTree.Core.Models;
using SpaceTree.Core.Navigation;
using SpaceTree.Core.Settings;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.Visualization;
using SpaceTree.Desktop.ViewModels;
using SpaceTree.Desktop.Services;

namespace SpaceTree.Desktop;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly DispatcherTimer _filterTimer = new() { Interval = TimeSpan.FromMilliseconds(160) };
    private readonly DispatcherTimer _watchTimer = new() { Interval = TimeSpan.FromMilliseconds(1000) };
    private bool _ready;
    private bool _sync;
    private string[] _clipboardPaths = [];
    private bool _cut;
    private Point _dragStart;
    private RowView? _dragRow;
    private bool _activeDrag;
    private readonly Dictionary<GridViewColumn, double> _columnWidths = new();
    private GridViewColumn[] _columnOrder = [];
    public MainWindow(MainViewModel viewModel)
    {
        _vm = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        Width = Math.Max(MinWidth, _vm.Settings.WindowWidth);
        Height = Math.Max(MinHeight, _vm.Settings.WindowHeight);
        if (_vm.Settings.WindowMaximized) WindowState = WindowState.Maximized;
        SyncOptions();
        _columnOrder = ((GridView)TreeList.View).Columns.ToArray();
        ApplyColumns();
        _filterTimer.Tick += async (_, _) =>
        {
            _filterTimer.Stop();
            if (_vm.CanSearch) await _vm.ApplyFilterAsync();
        };
        _watchTimer.Tick += (_, _) => _vm.PollChanges();
        _watchTimer.Start();
        _vm.PropertyChanged += OnVmChanged;
        _ready = true;
    }

    private void SyncOptions()
    {
        _sync = true;
        SortBox.SelectedValue = _vm.Sort;
        GroupBox.SelectedValue = _vm.Grouping;
        RecursiveBox.IsChecked = _vm.Recursive;
        AnalysisBox.SelectedValue = _vm.AnalysisMode;
        RecursiveBox.Visibility = _vm.Grouping == GroupingMode.None ? Visibility.Collapsed : Visibility.Visible;
        _sync = false;
    }
    private void ApplyColumns()
    {
        var columns = ((GridView)TreeList.View).Columns;
        var visibility = new Dictionary<GridViewColumn, bool>
        {
            [UsedColumn] = _vm.Settings.ShowVolumeUsedShare, [ParentColumn] = _vm.Settings.ShowParentShare,
            [DateColumn] = _vm.Settings.ShowDate, [CountColumn] = _vm.Settings.ShowCount, [SearchPathColumn] = _vm.HasAppliedFilter
        };
        foreach (var column in _columnOrder)
        {
            if (!visibility.TryGetValue(column, out var show)) continue;
            if (!show && columns.Contains(column))
            {
                _columnWidths[column] = column.Width;
                columns.Remove(column);
            }
            else if (show && !columns.Contains(column))
            {
                var idx = Array.IndexOf(_columnOrder, column);
                var previous = _columnOrder.Take(idx).LastOrDefault(columns.Contains);
                columns.Insert(previous is null ? 0 : columns.IndexOf(previous) + 1, column);
                if (_columnWidths.TryGetValue(column, out var width)) column.Width = width;
            }
        }
    }
    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.HasAppliedFilter)) ApplyColumns();
        if (e.PropertyName == nameof(MainViewModel.ScanPath))
        {
            // Подсветка обозначает выбранный том, а не текущую папку на этом томе.
            var prior = _sync;
            _sync = true;
            DriveList.SelectedItem = _vm.Drives.FirstOrDefault(d => FileIndex.PathComparer.Equals(d.RootPath, _vm.ScanPath));
            _sync = prior;
        }
        if (e.PropertyName == nameof(MainViewModel.HasData) && !_vm.HasData)
        {
            TreeList.UnselectAll();
            AnalysisList.UnselectAll();
        }
        if (e.PropertyName == nameof(MainViewModel.Selected) && _vm.Selected is { } selected &&
            !ReferenceEquals((TreeList.SelectedItem as RowView)?.Node, selected))
        {
            var match = _vm.Rows.FirstOrDefault(r => ReferenceEquals(r.Node, _vm.Selected));
            if (match is not null && MainTabs.SelectedIndex == 0) { TreeList.SelectedItem = match; TreeList.ScrollIntoView(match); }
        }
        if (e.PropertyName == nameof(MainViewModel.IsBusy) && !_vm.IsBusy)
        {
            // Отложенное изменение фильтра или визуальных параметров применяется после операции.
            if (!_sync && (SortBox.SelectedValue is NodeSortMode sort && sort != _vm.Sort ||
                GroupBox.SelectedValue is GroupingMode group && group != _vm.Grouping ||
                RecursiveBox.IsChecked != _vm.Recursive)) SyncOptions();
        }
    }

    private async void OnScan(object sender, RoutedEventArgs e)
    {
        if (!_vm.CanAnalyze) return;
        MainTabs.SelectedIndex = 0;
        await _vm.AnalyzeSelectedAsync();
    }
    private async void OnRefresh(object sender, RoutedEventArgs e)
    { if (_vm.CanUseResults) await _vm.RefreshAsync(); }
    private async void OnUpdateChanges(object sender, RoutedEventArgs e)
    { if (_vm.CanUseResults) await _vm.UpdateChangesAsync(); }
    private void OnCancel(object sender, RoutedEventArgs e) => _vm.Cancel();
    private async void OnReturnToResults(object sender, RoutedEventArgs e) => await _vm.ReturnToResultsAsync();
    private void OnPathKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            // Enter подтверждает ввод, но никогда не запускает сканирование.
            e.Handled = true;
            if (_vm.CanAnalyze) AnalyzeButton.Focus();
        }
    }
    private void OnDriveSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _sync) return;
        if (!_vm.CanChooseTarget)
        {
            _sync = true;
            DriveList.SelectedItem = _vm.Drives.FirstOrDefault(d => FileIndex.PathComparer.Equals(d.RootPath, _vm.ScanPath));
            _sync = false;
            return;
        }
        if (DriveList.SelectedItem is DriveDescriptor drive) _vm.ChooseTarget(drive.RootPath);
    }
    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        if (!_vm.CanChooseTarget) return;
        var dialog = new OpenFolderDialog { Title = "Выбрать папку для анализа", Multiselect = false };
        if (dialog.ShowDialog(this) == true) _vm.ChooseTarget(dialog.FolderName);
    }
    private async void OnBack(object sender, RoutedEventArgs e) => await _vm.BackAsync();
    private async void OnForward(object sender, RoutedEventArgs e) => await _vm.ForwardAsync();
    private async void OnUp(object sender, RoutedEventArgs e) => await _vm.UpAsync();
    private async void OnHome(object sender, RoutedEventArgs e)
    { if (_vm.HasData) await _vm.GoAsync(new(_vm.RootPath)); }
    private async void OnBreadcrumb(object sender, RoutedEventArgs e)
    { if (sender is Button { Tag: string path }) await _vm.GoAsync(new(path)); }
    private async void OnOptionsChanged(object sender, SelectionChangedEventArgs e) => await ApplyOptionsAsync();
    private async void OnScopeChanged(object sender, RoutedEventArgs e) => await ApplyOptionsAsync();
    private async Task ApplyOptionsAsync()
    {
        if (!_ready || _sync || !_vm.CanUseResults) return;
        if (SortBox.SelectedValue is NodeSortMode sort) _vm.Sort = sort;
        if (GroupBox.SelectedValue is GroupingMode group) _vm.Grouping = group;
        _vm.Recursive = RecursiveBox.IsChecked == true;
        RecursiveBox.Visibility = _vm.Grouping == GroupingMode.None ? Visibility.Collapsed : Visibility.Visible;
        _vm.SaveSettings();
        await _vm.RebuildAsync();
    }
    private void OnFilterChanged(object sender, TextChangedEventArgs e)
    {
        if (!_ready || _sync || !_vm.CanSearch || FilterBox.Text == _vm.Filter) return;
        _vm.RequestFilter(FilterBox.Text);
        _filterTimer.Stop(); _filterTimer.Start();
    }
    private void OnClearFilter(object sender, RoutedEventArgs e) => FilterBox.Clear();

    private RowView? RowAt(DependencyObject? source) =>
        source is null ? null : (ItemsControl.ContainerFromElement(TreeList, source) as ListViewItem)?.DataContext as RowView;
    private void OnTreeSelection(object sender, SelectionChangedEventArgs e)
    { if (_ready && _vm.CanUseResults) _vm.Selected = (TreeList.SelectedItem as RowView)?.Node; }
    private void OnTreeRightClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source)
        {
            var item = ItemsControl.ContainerFromElement(TreeList, source) as ListViewItem;
            if (item is null) { TreeList.UnselectAll(); return; }
            if (!item.IsSelected) { TreeList.UnselectAll(); item.IsSelected = true; }
        }
    }
    private async void OnToggle(object sender, RoutedEventArgs e)
    { if (sender is Button { Tag: RowView row }) { e.Handled = true; await _vm.ToggleAsync(row); } }
    private async void OnTreeDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && RowAt(source) is { } row && !IsButton(source))
        { e.Handled = true; await OpenNodeAsync(row.Node); }
    }
    private static bool IsButton(DependencyObject? source)
    {
        for (var current = source; current is not null; current = current is Visual || current is System.Windows.Media.Media3D.Visual3D
            ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (current is Button) return true;
            if (current is ListViewItem) return false;
        }
        return false;
    }
    private async void OnMapRemainderInvoked(object? sender, TreemapRemainder group)
    {
        if (await _vm.OpenRemainderAsync(group.Members)) MainTabs.SelectedIndex = 0;
    }

    private async void OnPieRemainderInvoked(object? sender, IReadOnlyList<SpaceSlice> members)
    {
        if (await _vm.OpenRemainderAsync(members)) MainTabs.SelectedIndex = 0;
    }

    private async void OnChartInvoked(object? sender, FileSystemNode node)
    {
        if (!_vm.CanUseResults) return;
        _vm.Selected = node;
        if (node.IsDirectory) await _vm.OpenAsync(node);
        else await RevealSelectionAsync();
    }
    private async Task OpenNodeAsync(FileSystemNode node)
    {
        if (!_vm.CanUseResults) return;
        if (node.IsDirectory) await _vm.OpenAsync(node);
        else TryShell(() => Process.Start(new ProcessStartInfo(node.FullPath) { UseShellExecute = true }));
    }
    private async void OnOpen(object sender, RoutedEventArgs e)
    { if (_vm.Selected is { } node) await OpenNodeAsync(node); }
    private void OnExplorer(object sender, RoutedEventArgs e)
    {
        if (!_vm.CanUseResults || _vm.Selected is not { IsVirtual: false } node) return;
        TryShell(() => Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{node.FullPath}\"") { UseShellExecute = true }));
    }
    private static void TryShell(Action action)
    {
        try { action(); } catch (Exception ex) { DarkDialog.Show("Не удалось открыть", ex.Message); }
    }

    private async void OnTabChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || !ReferenceEquals(e.Source, MainTabs)) return;
        if (_vm.IsWorking)
        {
            if (MainTabs.SelectedIndex != _vm.ChartTab) MainTabs.SelectedIndex = _vm.ChartTab;
            return;
        }
        _vm.AnalysisActive = MainTabs.SelectedIndex == 3;
        _vm.ChartTab = MainTabs.SelectedIndex;
        if (_vm.AnalysisActive && _vm.CanUseResults) await _vm.RefreshAnalysisAsync();
        else if (_vm.ChartTab is 1 or 2) await _vm.RefreshChartAsync();
    }
    private async void OnAnalysisChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready && !_sync && _vm.CanUseResults && AnalysisBox.SelectedValue is AnalysisMode mode)
        { _vm.AnalysisMode = mode; await _vm.RefreshAnalysisAsync(); }
    }
    private async void OnAnalysisDoubleClick(object sender, MouseButtonEventArgs e) => await RevealSelectionAsync();
    private void OnAnalysisSelect(object sender, SelectionChangedEventArgs e)
    { if (_ready && _vm.CanUseResults) _vm.Selected = (AnalysisList.SelectedItem as AnalysisRow)?.Node; }
    private async void OnReveal(object sender, RoutedEventArgs e) => await RevealSelectionAsync();
    private async Task RevealSelectionAsync()
    {
        if (_vm.Selected is not { } node || !_vm.CanUseResults) return;
        MainTabs.SelectedIndex = 0;
        await _vm.RevealAsync(node);
        SyncOptions();
        var match = _vm.Rows.FirstOrDefault(r => FileIndex.PathComparer.Equals(r.Node.FullPath, node.FullPath));
        if (match is not null) { TreeList.SelectedItem = match; TreeList.ScrollIntoView(match); }
    }
    private string[] SelectedPaths()
    {
        if (!_vm.CanUseResults) return [];
        IEnumerable<FileSystemNode> nodes = MainTabs.SelectedIndex == 3
            ? AnalysisList.SelectedItems.Cast<AnalysisRow>().Select(r => r.Node)
            : MainTabs.SelectedIndex == 0
                ? TreeList.SelectedItems.Cast<RowView>().Select(r => r.Node)
                : _vm.Selected is { } n ? [n] : [];
        return nodes.Where(n => !n.IsVirtual && n.Kind != NodeKind.Drive)
            .Select(n => n.FullPath).Distinct(FileIndex.PathComparer).ToArray();
    }
    private bool CheckEdit()
    {
        if (_vm.CanEdit) return true;
        DarkDialog.Show("Требуется актуальный анализ", "Сначала выполните актуальное сканирование и дождитесь завершения операции.", owner: this);
        return false;
    }
    private async void OnCreateFolder(object sender, RoutedEventArgs e) => await CreateAsync(true);
    private async void OnCreateFile(object sender, RoutedEventArgs e) => await CreateAsync(false);
    private async Task CreateAsync(bool directory)
    {
        if (!CheckEdit() || _vm.DestinationFolder is not { } folder) return;
        var name = AskName(directory ? "Новая папка" : "Новый файл", $"Место: {folder}", directory ? "Новая папка" : "Новый файл.txt");
        if (name is not null) await _vm.CreateAsync(folder, name, directory);
    }
    private async void OnRename(object sender, RoutedEventArgs e)
    {
        if (!CheckEdit() || SelectedPaths() is not { Length: 1 } paths || _vm.Selected is not { } node) return;
        var name = AskName("Переименовать", node.FullPath, node.Name);
        if (name is not null) await _vm.RenameAsync(paths[0], name);
    }
    private void OnCopy(object sender, RoutedEventArgs e) => CopySelection(false);
    private void OnCut(object sender, RoutedEventArgs e) => CopySelection(true);
    private void CopySelection(bool cut)
    {
        var paths = SelectedPaths(); if (paths.Length == 0) return;
        _clipboardPaths = paths; _cut = cut;
        TryShell(() => { var list = new StringCollection(); list.AddRange(paths); Clipboard.SetFileDropList(list); });
    }
    private async void OnPaste(object sender, RoutedEventArgs e)
    {
        if (!CheckEdit() || _clipboardPaths.Length == 0 || _vm.DestinationFolder is not { } folder) return;
        if (_cut && !DarkDialog.Show("Перемещение", $"Переместить выбранные объекты в {folder}?", "Переместить", this)) return;
        await _vm.ExecuteAsync(_clipboardPaths, _cut ? FileAction.Move : FileAction.Copy, folder);
        if (_cut) { _clipboardPaths = []; _cut = false; }
    }
    private void OnCopyPath(object sender, RoutedEventArgs e)
    {
        var paths = SelectedPaths(); if (paths.Length > 0) TryShell(() => Clipboard.SetText(string.Join(Environment.NewLine, paths)));
    }
    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        if (!CheckEdit()) return;
        var paths = SelectedPaths(); if (paths.Length == 0) return;
        var operation = _vm.Settings.UseRecycleBin ? "в корзину Windows" : "БЕЗВОЗВРАТНО";
        if ((!_vm.Settings.UseRecycleBin || _vm.Settings.ConfirmDeletion) &&
            !DarkDialog.Show("Подтверждение удаления", $"Удалить объектов: {paths.Length} ({operation})?\n\n" + string.Join("\n", paths.Take(5)) +
                (paths.Length > 5 ? "\n…" : ""), "Удалить", this)) return;
        await _vm.ExecuteAsync(paths, FileAction.Delete);
    }
    // A normal click (including a small pointer drift) can never arm drag-and-drop.
    // Hold Alt before pressing the left button; Shift additionally requests a move.
    private void OnDragStart(object sender, MouseButtonEventArgs e)
    {
        _dragRow = null;
        if (!_vm.CanEdit || e.ClickCount != 1 || !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return;
        if (e.OriginalSource is DependencyObject source && !IsButton(source) &&
            RowAt(source) is { IsVirtual: false } row && row.Node.Kind != NodeKind.Drive)
        {
            _dragStart = e.GetPosition(TreeList);
            _dragRow = row;
        }
    }
    private void OnDragEnd(object sender, MouseButtonEventArgs e) => _dragRow = null;
    private void OnDragCaptureLost(object sender, MouseEventArgs e) => _dragRow = null;
    private void OnDragMove(object sender, MouseEventArgs e)
    {
        if (_dragRow is not { } row) return;
        if (e.LeftButton != MouseButtonState.Pressed || !_vm.CanEdit || !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
        { _dragRow = null; return; }
        var p = e.GetPosition(TreeList);
        if (!FileDragGesture.CanStart(true, true, p.X - _dragStart.X, p.Y - _dragStart.Y,
            SystemParameters.MinimumHorizontalDragDistance, SystemParameters.MinimumVerticalDragDistance)) return;
        _dragRow = null;
        var paths = SelectedPaths();
        if (!paths.Contains(row.Node.FullPath, FileIndex.PathComparer)) return;
        _activeDrag = true;
        try { DragDrop.DoDragDrop(TreeList, new DataObject("SpaceTree.Paths", paths), DragDropEffects.Copy | DragDropEffects.Move); }
        finally { _activeDrag = false; _dragRow = null; }
    }
    private bool CanDrop(DragEventArgs e, out DirectoryNode? target, out string[] paths)
    {
        target = RowAt(e.OriginalSource as DependencyObject)?.Node as DirectoryNode;
        paths = e.Data.GetDataPresent("SpaceTree.Paths") && e.Data.GetData("SpaceTree.Paths") is string[] items ? items : [];
        return _activeDrag && _vm.CanEdit && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) &&
            target is { IsVirtual: false } && FileDragGesture.IsValidTarget(paths, target.FullPath);
    }
    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = CanDrop(e, out _, out _) ?
            (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? DragDropEffects.Move : DragDropEffects.Copy) : DragDropEffects.None;
        e.Handled = true;
    }
    private async void OnTreeDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (!CanDrop(e, out var target, out var paths) || target is null) { e.Effects = DragDropEffects.None; return; }
        var move = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        var action = move ? "Переместить" : "Копировать";
        e.Effects = DragDropEffects.None;
        if (!DarkDialog.Show(move ? "Перемещение" : "Копирование", $"{action} объектов: {paths.Length}\nНазначение: {target.FullPath}", action, this)) return;
        await _vm.ExecuteAsync(paths, move ? FileAction.Move : FileAction.Copy, target.FullPath);
    }

    private async void OnSave(object sender, RoutedEventArgs e)
    {
        if (!_vm.CanUseResults) return;
        var dialog = new SaveFileDialog { Filter = "Снимок SpaceTree (*.stcache)|*.stcache", DefaultExt = ".stcache", FileName = "SpaceTree.stcache" };
        if (dialog.ShowDialog(this) == true) await _vm.ExportAsync(dialog.FileName);
    }
    private async void OnLoad(object sender, RoutedEventArgs e)
    {
        if (!_vm.CanChooseTarget) return;
        var dialog = new OpenFileDialog { Filter = "Снимок SpaceTree (*.stcache)|*.stcache" };
        var cacheDir = new SpaceTree.Core.Caching.IndexCache().DirectoryPath;
        if (Directory.Exists(cacheDir)) dialog.InitialDirectory = cacheDir;
        if (dialog.ShowDialog(this) == true) { MainTabs.SelectedIndex = 0; await _vm.ImportAsync(dialog.FileName); }
    }
    private void OnErrors(object sender, RoutedEventArgs e) => DarkDialog.Show("Полнота анализа", _vm.ErrorDetails, owner: this);
    private void OnUsageHelp(object sender, RoutedEventArgs e) => DarkDialog.Show("Как считаются размеры", _vm.UsageExplanation, owner: this);
    private void OnDetails(object sender, RoutedEventArgs e)
    { if (_vm.CanUseResults && _vm.Selected is not null) DarkDialog.Show("Сведения", _vm.Details, owner: this); }
    private void OnMenu(object sender, RoutedEventArgs e)
    {
        if (sender is Button { ContextMenu: { } menu } button)
        {
            menu.PlacementTarget = button;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }
    private async void OnSettings(object sender, RoutedEventArgs e)
    {
        if (!_vm.CanChooseTarget) return;
        var window = new SettingsWindow(_vm.Settings) { Owner = this };
        if (window.ShowDialog() != true) return;
        var changed = _vm.Settings.IncludeHidden != window.Settings.IncludeHidden || _vm.Settings.IncludeSystem != window.Settings.IncludeSystem;
        _vm.ApplySettings(window.Settings); ApplyColumns(); SyncOptions();
        // Настройки обхода применятся только после явного нового анализа.
        if (changed && _vm.HasData) _vm.ChooseTarget(_vm.RootPath);
        else if (_vm.CanUseResults) await _vm.RebuildAsync();
    }
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _vm.CanStop) { _vm.Cancel(); e.Handled = true; return; }
        if (e.Key == Key.F5) { if (_vm.CanUseResults) OnRefresh(sender, e); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.L && _vm.IsIdle) { PathBox.Focus(); PathBox.SelectAll(); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O && _vm.IsIdle) { OnLoad(sender, e); e.Handled = true; return; }
        if (!_vm.CanUseResults)
        {
            if (MainTabs.IsKeyboardFocusWithin && e.Key != Key.Tab) e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { FilterBox.Focus(); FilterBox.SelectAll(); e.Handled = true; return; }
        if (e.OriginalSource is TextBox || PathBox.IsKeyboardFocusWithin || FilterBox.IsKeyboardFocusWithin) return;
        var resultListFocused = TreeList.IsKeyboardFocusWithin || AnalysisList.IsKeyboardFocusWithin;
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.C && resultListFocused) { OnCopy(sender, e); e.Handled = true; }
            else if (e.Key == Key.X && resultListFocused) { OnCut(sender, e); e.Handled = true; }
            else if (e.Key == Key.V && resultListFocused) { OnPaste(sender, e); e.Handled = true; }
            else if (e.Key == Key.S) { OnSave(sender, e); e.Handled = true; }
        }
        else if (e.Key == Key.Delete && resultListFocused) { OnDelete(sender, e); e.Handled = true; }
        else if (e.Key == Key.F2 && resultListFocused) { OnRename(sender, e); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey == Key.Left) { OnBack(sender, e); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey == Key.Right) { OnForward(sender, e); e.Handled = true; }
        else if (e.Key == Key.Enter && _vm.Selected is not null && resultListFocused)
        {
            if (AnalysisList.IsKeyboardFocusWithin) OnReveal(sender, e); else OnOpen(sender, e);
            e.Handled = true;
        }
    }
    private string? AskName(string title, string description, string value)
    {
        var window = new Window { Owner = this, Title = title, Width = 450, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,9) });
        var field = new TextBox { Text = value, Margin = new Thickness(0,0,0,12) };
        panel.Children.Add(field);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Отмена", IsCancel = true };
        var ok = new Button { Content = "Готово", IsDefault = true, Style = (Style)FindResource("AccentButton") };
        ok.Click += (_, _) => { if (!string.IsNullOrWhiteSpace(field.Text)) window.DialogResult = true; };
        buttons.Children.Add(cancel); buttons.Children.Add(ok); panel.Children.Add(buttons); window.Content = panel;
        window.Loaded += (_, _) => { field.Focus(); field.SelectAll(); };
        return window.ShowDialog() == true ? field.Text.Trim() : null;
    }
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_vm.IsBusy) { e.Cancel = true; _vm.Cancel(); DarkDialog.Show("Операция отменяется", "Закройте окно после её завершения.", owner: this); return; }
        _watchTimer.Stop(); _filterTimer.Stop();
        _vm.Settings.WindowWidth = RestoreBounds.Width;
        _vm.Settings.WindowHeight = RestoreBounds.Height;
        _vm.Settings.WindowMaximized = WindowState == WindowState.Maximized;
        _vm.SaveSettings(); _vm.Dispose();
    }
}
