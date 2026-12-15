using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using SpaceTree.Core.Analysis;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Management;
using SpaceTree.Core.Models;
using SpaceTree.Core.Scanning;
using SpaceTree.Core.Settings;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.State;

namespace SpaceTree.Desktop.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsService _settingsService;
    private readonly JsonStateStore _stateStore = new();
    private readonly DiskScanner _scanner = new();
    private readonly FileDeletionService _deletionService = new();
    private readonly HashSet<string> _expandedPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly Stack<NavigationEntry> _history = new();

    private CancellationTokenSource? _operationCts;
    private FileSystemNode? _rootModel;
    private FileSystemNode? _displayRoot;
    private FileSystemNode? _displayRootOwner;
    private ScanSummary? _lastSummary;
    private string? _selectedPath;
    private bool _initialized;
    private bool _isBusy;
    private string _statusText = "Готов к работе";
    private string _statsText = "Выберите диск или папку и нажмите «Анализировать»";
    private string _scanPath = string.Empty;
    private string _filterText = string.Empty;
    private DriveDescriptor? _selectedDrive;
    private NodeViewModel? _selectedNode;
    private NamedValue<NodeSortMode>? _selectedSortOption;
    private NamedValue<GroupingMode>? _selectedGroupingOption;
    private NamedValue<int>? _selectedDepthOption;

    public MainViewModel(ISettingsService? settingsService = null)
    {
        _settingsService = settingsService ?? new JsonSettingsService();

        SortOptions =
        [
            new NamedValue<NodeSortMode>(NodeSortMode.SizeDescending, "Размер ↓"),
            new NamedValue<NodeSortMode>(NodeSortMode.SizeAscending, "Размер ↑"),
            new NamedValue<NodeSortMode>(NodeSortMode.NameAscending, "Имя А–Я"),
            new NamedValue<NodeSortMode>(NodeSortMode.NameDescending, "Имя Я–А"),
            new NamedValue<NodeSortMode>(NodeSortMode.DateNewest, "Дата: новые"),
            new NamedValue<NodeSortMode>(NodeSortMode.DateOldest, "Дата: старые"),
            new NamedValue<NodeSortMode>(NodeSortMode.Type, "Тип")
        ];

        GroupingOptions =
        [
            new NamedValue<GroupingMode>(GroupingMode.None, "Без группировки"),
            new NamedValue<GroupingMode>(GroupingMode.ByDate, "По дате"),
            new NamedValue<GroupingMode>(GroupingMode.ByType, "По типу"),
            new NamedValue<GroupingMode>(GroupingMode.BySize, "По размеру")
        ];

        DepthOptions =
        [
            new NamedValue<int>(1, "Быстро (1 уровень)"),
            new NamedValue<int>(2, "Обычно (2 уровня)"),
            new NamedValue<int>(4, "Глубже (4 уровня)"),
            new NamedValue<int>(8, "Подробно (8 уровней)"),
            new NamedValue<int>(32, "Полное дерево (32 уровня)")
        ];

        ScanCommand = new AsyncRelayCommand(ScanCurrentAsync, () => !IsBusy && !string.IsNullOrWhiteSpace(ScanPath));
        RefreshCommand = new AsyncRelayCommand(RefreshAsync, () => !IsBusy && (_rootModel is not null || !string.IsNullOrWhiteSpace(ScanPath)));
        BrowseCommand = new RelayCommand(BrowseForFolder, () => !IsBusy);
        CancelCommand = new RelayCommand(CancelOperation, () => IsBusy);
        SaveStateCommand = new RelayCommand(SaveState, () => _rootModel is not null && !IsBusy);
        LoadStateCommand = new RelayCommand(LoadState, () => !IsBusy);
        SettingsCommand = new RelayCommand(OpenSettings, () => !IsBusy);
        DeleteSelectedCommand = new RelayCommand(DeleteSelected, () => SelectedNode is { IsDeletable: true } && !IsBusy);
        OpenInExplorerCommand = new RelayCommand(OpenSelectedInExplorer, () => SelectedNode is { IsPlaceholder: false });
        ShowErrorsCommand = new RelayCommand(ShowErrors, () => _lastSummary is { Errors.Count: > 0 });
        ClearFilterCommand = new RelayCommand(() => FilterText = string.Empty, () => !string.IsNullOrEmpty(FilterText));
        ScanSelectedCommand = new AsyncRelayCommand(OpenSelectedFolderAsync, () => SelectedNode is { IsDirectory: true, IsPlaceholder: false } && !IsBusy);
        FocusFilterCommand = new RelayCommand(() => FocusFilterRequested?.Invoke(this, EventArgs.Empty));
        GoUpCommand = new RelayCommand(GoUp, () => _history.Count > 0);
        GoHomeCommand = new RelayCommand(GoHome, () => _rootModel is not null && !ReferenceEquals(_displayRoot, _rootModel));
        NavigateToBreadcrumbCommand = new RelayCommand<BreadcrumbItem>(NavigateToBreadcrumb);
        OpenSelectedCommand = new RelayCommand(OpenSelected, () => SelectedNode is { IsDirectory: true, IsPlaceholder: false });

        _commands =
        [
            ScanCommand, RefreshCommand, BrowseCommand, CancelCommand, SaveStateCommand, LoadStateCommand,
            SettingsCommand, DeleteSelectedCommand, OpenInExplorerCommand, ShowErrorsCommand,
            ClearFilterCommand, ScanSelectedCommand, FocusFilterCommand, GoUpCommand, GoHomeCommand,
            NavigateToBreadcrumbCommand, OpenSelectedCommand
        ];
    }

    public AppSettings Settings { get; private set; } = new();

    public ObservableCollection<DriveDescriptor> Drives { get; } = [];

    public ObservableCollection<NodeViewModel> RootNodes { get; } = [];

    public ObservableCollection<RecentFileViewModel> RecentFiles { get; } = [];

    public ObservableCollection<BreadcrumbItem> Breadcrumbs { get; } = [];

    public IReadOnlyList<NamedValue<NodeSortMode>> SortOptions { get; }

    public IReadOnlyList<NamedValue<GroupingMode>> GroupingOptions { get; }

    public IReadOnlyList<NamedValue<int>> DepthOptions { get; }

    public AsyncRelayCommand ScanCommand { get; }

    public AsyncRelayCommand RefreshCommand { get; }

    public RelayCommand BrowseCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand SaveStateCommand { get; }

    public RelayCommand LoadStateCommand { get; }

    public RelayCommand SettingsCommand { get; }

    public RelayCommand DeleteSelectedCommand { get; }

    public RelayCommand OpenInExplorerCommand { get; }

    public RelayCommand ShowErrorsCommand { get; }

    public RelayCommand ClearFilterCommand { get; }

    public AsyncRelayCommand ScanSelectedCommand { get; }

    public RelayCommand FocusFilterCommand { get; }

    public RelayCommand GoUpCommand { get; }

    public RelayCommand GoHomeCommand { get; }

    public RelayCommand<BreadcrumbItem> NavigateToBreadcrumbCommand { get; }

    public RelayCommand OpenSelectedCommand { get; }

    private readonly IReadOnlyList<IRaiseCanExecuteChanged> _commands;

    public Func<AppSettings, AppSettings?>? SettingsEditor { get; set; }

    public event EventHandler? FocusFilterRequested;

    public event EventHandler? TreeChanged;

    public event EventHandler<AppSettings>? SettingsApplied;

    public DriveDescriptor? SelectedDrive
    {
        get => _selectedDrive;
        set
        {
            if (SetProperty(ref _selectedDrive, value) && value is not null)
            {
                ScanPath = value.RootPath;
            }
        }
    }

    public string ScanPath
    {
        get => _scanPath;
        set
        {
            if (SetProperty(ref _scanPath, value))
            {
                ScanCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string FilterText
    {
        get => _filterText;
        set
        {
            if (SetProperty(ref _filterText, value))
            {
                ClearFilterCommand.RaiseCanExecuteChanged();
                if (_initialized)
                {
                    RebuildTree();
                }
            }
        }
    }

    public NodeSortMode SortMode => SelectedSortOption?.Value ?? Settings.SortMode;

    public GroupingMode GroupingMode => SelectedGroupingOption?.Value ?? Settings.GroupingMode;

    public NamedValue<NodeSortMode>? SelectedSortOption
    {
        get => _selectedSortOption;
        set
        {
            if (!SetProperty(ref _selectedSortOption, value) || value is null)
            {
                return;
            }

            Settings.SortMode = value.Value;
            SaveSettingsSafe();

            if (_initialized)
            {
                RebuildTree();
            }
        }
    }

    public NamedValue<GroupingMode>? SelectedGroupingOption
    {
        get => _selectedGroupingOption;
        set
        {
            if (!SetProperty(ref _selectedGroupingOption, value) || value is null)
            {
                return;
            }

            Settings.GroupingMode = value.Value;
            SaveSettingsSafe();

            if (_initialized)
            {
                RebuildTree();
            }
        }
    }

    public NamedValue<int>? SelectedDepthOption
    {
        get => _selectedDepthOption;
        set
        {
            if (!SetProperty(ref _selectedDepthOption, value) || value is null)
            {
                return;
            }

            Settings.ScanDepth = value.Value;
            SaveSettingsSafe();
        }
    }

    public NodeViewModel? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (SetProperty(ref _selectedNode, value))
            {
                _selectedPath = value?.FullPath;
                OnPropertyChanged(nameof(HasSelection));
                RaiseCommandStates();
                TreeChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public bool HasSelection => SelectedNode is not null;

    public bool CanGoUp => _history.Count > 0;

    public string CurrentRootTitle => _displayRoot?.Name ?? "Дерево";

    public string CurrentRootPath => _displayRoot switch
    {
        VirtualGroupNode when _displayRootOwner is not null => $"{_displayRootOwner.FullPath} · {CurrentRootTitle}",
        not null => _displayRoot.FullPath,
        _ => "Корень не выбран"
    };

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string StatsText
    {
        get => _statsText;
        private set => SetProperty(ref _statsText, value);
    }

    public bool HasRecentFiles => RecentFiles.Count > 0;

    public bool HasTree => RootNodes.Count > 0;

    public bool HasErrors => _lastSummary is { Errors.Count: > 0 };

    public void Initialize()
    {
        Settings = _settingsService.Load();
        Settings.Normalize();

        Drives.Clear();
        foreach (var drive in DiskInfoProvider.GetDrives())
        {
            Drives.Add(drive);
        }

        var lastPath = Settings.LastScanPath;
        _selectedDrive = Drives.FirstOrDefault(drive =>
                            !string.IsNullOrWhiteSpace(lastPath) &&
                            lastPath.StartsWith(drive.RootPath, StringComparison.OrdinalIgnoreCase))
                        ?? Drives.FirstOrDefault(drive => drive.DriveType == DriveType.Fixed)
                        ?? Drives.FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(lastPath) && (Directory.Exists(lastPath) || File.Exists(lastPath)))
        {
            _scanPath = lastPath;
        }
        else
        {
            _scanPath = _selectedDrive?.RootPath ?? Environment.CurrentDirectory;
        }

        _selectedSortOption = SortOptions.First(option => option.Value == Settings.SortMode);
        _selectedGroupingOption = GroupingOptions.First(option => option.Value == Settings.GroupingMode);
        _selectedDepthOption = DepthOptions.FirstOrDefault(option => option.Value == Settings.ScanDepth)
                               ?? DepthOptions.First(option => option.Value == 2);

        _initialized = true;

        OnPropertyChanged(nameof(SelectedDrive));
        OnPropertyChanged(nameof(ScanPath));
        OnPropertyChanged(nameof(SelectedSortOption));
        OnPropertyChanged(nameof(SelectedGroupingOption));
        OnPropertyChanged(nameof(SelectedDepthOption));
        OnPropertyChanged(nameof(RecentFiles));
        RaiseCommandStates();
    }

    public async Task<bool> ScanAsync(string path, int depth, string? selectPath = null)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        _operationCts?.Cancel();
        var cts = new CancellationTokenSource();
        _operationCts = cts;

        IsBusy = true;
        StatusText = "Сканирование…";
        StatsText = "Подсчёт размеров…";

        try
        {
            var options = BuildScanOptions(depth, path);
            var progress = new Progress<ScanProgress>(value =>
            {
                StatusText = $"Сканирование: {value.FilesScanned:N0} файлов, {value.DirectoriesScanned:N0} папок";
                StatsText = $"{value.BytesText} · {Shorten(value.CurrentPath, 90)}";
            });

            var summary = await _scanner.ScanAsync(path, options, progress, cts.Token);

            if (cts.IsCancellationRequested)
            {
                return false;
            }

            _lastSummary = summary;
            _rootModel = summary.Root;
            _displayRoot = summary.Root;
            _displayRootOwner = null;
            _history.Clear();
            _selectedPath = selectPath;
            _expandedPaths.Clear();
            _expandedPaths.Add(summary.Root.FullPath);
            Settings.LastScanPath = summary.RootPath;
            SaveSettingsSafe();

            FillRecentFiles(RecentFilesService.CollectFromSummary(summary));
            RebuildTree();
            UpdateRootProperties();

            StatusText = summary.WasCancelled ? "Сканирование отменено" : "Готово";
            StatsText = BuildStats(summary);
            RaiseCommandStates();
            return true;
        }
        catch (DirectoryNotFoundException ex)
        {
            StatusText = "Путь не найден";
            MessageBox.Show(ex.Message, "SpaceTree", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            StatusText = "Ошибка сканирования";
            MessageBox.Show(ex.Message, "SpaceTree", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        finally
        {
            if (ReferenceEquals(_operationCts, cts))
            {
                _operationCts = null;
                IsBusy = false;
            }

            cts.Dispose();
        }
    }

    public async Task EnsureChildrenAsync(NodeViewModel viewModel)
    {
        if (viewModel.IsPlaceholder ||
            viewModel.Model is not DirectoryNode directory ||
            directory.IsLoaded)
        {
            return;
        }

        if (IsBusy)
        {
            StatusText = "Дождитесь завершения текущей операции";
            return;
        }

        var cts = new CancellationTokenSource();
        _operationCts = cts;
        IsBusy = true;
        StatusText = $"Загрузка: {directory.Name}";

        try
        {
            var progress = new Progress<ScanProgress>(value =>
                StatsText = $"{value.FilesScanned:N0} файлов · {value.BytesText}");
            var summary = await _scanner.LoadChildrenAsync(
                directory,
                BuildScanOptions(1, directory.FullPath),
                progress,
                cts.Token);

            if (!cts.IsCancellationRequested)
            {
                viewModel.SetChildren(BuildChildViewModels(directory, viewModel));
                viewModel.IsExpanded = true;
                _expandedPaths.Add(directory.FullPath);
                MergeRecentFiles(summary.RecentFiles);
                StatusText = "Готово";
                StatsText = BuildStats(summary);
                TreeChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DirectoryNotFoundException)
        {
            StatusText = "Не удалось загрузить каталог";
            MessageBox.Show(ex.Message, "SpaceTree", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            if (ReferenceEquals(_operationCts, cts))
            {
                _operationCts = null;
                IsBusy = false;
            }

            cts.Dispose();
        }
    }

    /// <summary>Двойной клик: папка (включая виртуальную) становится корнем дерева.</summary>
    public async Task OpenNodeAsync(NodeViewModel node)
    {
        if (node.IsPlaceholder || !node.IsDirectory)
        {
            return;
        }

        if (node.IsUnloadedDirectory)
        {
            await EnsureChildrenAsync(node);
            if (!node.IsLoaded)
            {
                return;
            }
        }

        if (node.Model is DirectoryNode { IsLoaded: false })
        {
            return;
        }

        _history.Push(new NavigationEntry(_displayRoot, _displayRootOwner, _selectedPath));
        _displayRoot = node.Model;
        _displayRootOwner = node.IsVirtual ? node.GroupOwner : null;
        _selectedPath = null;
        SelectedNode = null;
        RebuildTree();
        StatusText = $"Открыто: {CurrentRootTitle}";
    }

    public void GoUp()
    {
        if (_history.Count == 0)
        {
            return;
        }

        var entry = _history.Pop();
        _displayRoot = entry.Root;
        _displayRootOwner = entry.GroupOwner;
        _selectedPath = entry.SelectedPath;
        RebuildTree();
        StatusText = $"Открыто: {CurrentRootTitle}";
    }

    private async void OpenSelected()
    {
        if (SelectedNode is { IsDirectory: true, IsPlaceholder: false } node)
        {
            await OpenNodeAsync(node);
        }
    }

    public void GoHome()
    {
        if (_rootModel is null || ReferenceEquals(_displayRoot, _rootModel))
        {
            return;
        }

        _history.Push(new NavigationEntry(_displayRoot, _displayRootOwner, _selectedPath));
        _displayRoot = _rootModel;
        _displayRootOwner = null;
        _selectedPath = null;
        RebuildTree();
        StatusText = $"Корень: {CurrentRootTitle}";
    }

    public void NavigateToBreadcrumb(BreadcrumbItem? item)
    {
        if (item is null || ReferenceEquals(item.Target, _displayRoot))
        {
            return;
        }

        _history.Push(new NavigationEntry(_displayRoot, _displayRootOwner, _selectedPath));
        _displayRoot = item.Target;
        _displayRootOwner = item.GroupOwner;
        _selectedPath = null;
        RebuildTree();
        StatusText = $"Открыто: {CurrentRootTitle}";
    }

    public async Task NavigateToNodeAsync(FileSystemNode node)
    {
        if (_rootModel is not null)
        {
            var found = _rootModel.Descendants().FirstOrDefault(item =>
                string.Equals(item.FullPath, node.FullPath, StringComparison.OrdinalIgnoreCase));

            if (found is not null)
            {
                if (GroupingMode != GroupingMode.None)
                {
                    SetGroupingSilently(GroupingMode.None);
                }

                foreach (var ancestor in found.SelfAndAncestors())
                {
                    _expandedPaths.Add(ancestor.FullPath);
                }

                _history.Push(new NavigationEntry(_displayRoot, _displayRootOwner, _selectedPath));
                _displayRoot = found.IsDirectory ? found : found.ParentDirectory ?? _rootModel;
                _displayRootOwner = null;
                _selectedPath = found.IsDirectory ? null : found.FullPath;
                RebuildTree();
                StatusText = $"Выбран: {found.Name}";
                return;
            }
        }

        var parentPath = Path.GetDirectoryName(node.FullPath);
        if (!string.IsNullOrWhiteSpace(parentPath))
        {
            ScanPath = parentPath;
            await ScanAsync(parentPath, 1, node.FullPath);
        }
    }

    public void SetExpanded(string path, bool expanded)
    {
        if (expanded)
        {
            _expandedPaths.Add(path);
        }
        else
        {
            _expandedPaths.Remove(path);
        }
    }

    private void OnNodeViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(NodeViewModel.IsExpanded) ||
            sender is not NodeViewModel { IsPlaceholder: false } node)
        {
            return;
        }

        if (node.IsExpanded)
        {
            _expandedPaths.Add(node.FullPath);
        }
        else
        {
            _expandedPaths.Remove(node.FullPath);
        }
    }

    public void SelectNode(NodeViewModel? node)
    {
        if (node is null || node.IsPlaceholder)
        {
            return;
        }

        SelectedNode = node;
    }

    public void Dispose()
    {
        _operationCts?.Cancel();
        _operationCts?.Dispose();
    }

    /// <summary>Сохраняет размеры окна в пользовательские настройки.</summary>
    public void SaveWindowState(double width, double height, bool maximized)
    {
        Settings.WindowWidth = width;
        Settings.WindowHeight = height;
        Settings.WindowMaximized = maximized;
        SaveSettingsSafe();
    }

    private async Task ScanCurrentAsync()
    {
        await ScanAsync(ScanPath, SelectedDepthOption?.Value ?? Settings.ScanDepth);
    }

    /// <summary>
    /// Обновляет данные с диска, не сбрасывая навигацию: после пересканирования
    /// восстанавливаются текущая папка и история «Назад».
    /// </summary>
    private async Task RefreshAsync()
    {
        if (_rootModel is null || _displayRoot is null)
        {
            await ScanCurrentAsync();
            return;
        }

        var rootPath = _rootModel.FullPath;
        var currentPath = _displayRoot is VirtualGroupNode ? null : _displayRoot.FullPath;
        var historyPaths = _history
            .Select(entry => (Root: entry.Root?.FullPath, entry.SelectedPath))
            .ToArray();

        var success = await ScanAsync(rootPath, SelectedDepthOption?.Value ?? Settings.ScanDepth);

        if (!success || _rootModel is null)
        {
            return;
        }

        _history.Clear();
        foreach (var entry in historyPaths.Reverse())
        {
            var target = entry.Root is null ? null : FindNodeByPath(_rootModel, entry.Root);
            _history.Push(new NavigationEntry(target, null, entry.SelectedPath));
        }

        if (currentPath is not null &&
            FindNodeByPath(_rootModel, currentPath) is { } restored)
        {
            _displayRoot = restored;
            _displayRootOwner = null;
        }

        RebuildTree();
        StatusText = $"Обновлено: {CurrentRootTitle}";
    }

    /// <summary>
    /// Открывает выбранную папку как корень дерева внутри текущего сканирования.
    /// В отличие от нового сканирования, история навигации сохраняется.
    /// </summary>
    private async Task OpenSelectedFolderAsync()
    {
        if (SelectedNode is { IsDirectory: true, IsPlaceholder: false } node)
        {
            await OpenNodeAsync(node);
        }
    }

    private void BrowseForFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Выберите папку или диск для анализа",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            ScanPath = dialog.FolderName;
        }
    }

    private void CancelOperation()
    {
        _operationCts?.Cancel();
        StatusText = "Отмена…";
    }

    private void SaveState()
    {
        if (_rootModel is null)
        {
            MessageBox.Show("Сначала просканируйте диск или папку.", "SpaceTree", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Сохранить состояние SpaceTree",
            Filter = "Состояние SpaceTree (*.spacetree.json)|*.spacetree.json|JSON (*.json)|*.json",
            FileName = JsonStateStore.GetDefaultStatePath(_rootModel.FullPath),
            AddExtension = true,
            DefaultExt = ".spacetree.json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var state = new WorkspaceState
            {
                RootPath = _rootModel.FullPath,
                Root = TreeSnapshot.Capture(_rootModel),
                Settings = Settings.Clone(),
                SortMode = SortMode,
                GroupingMode = GroupingMode,
                ScanDepth = SelectedDepthOption?.Value ?? Settings.ScanDepth,
                SelectedPath = _selectedPath,
                ExpandedPaths = _expandedPaths.ToList()
            };

            _stateStore.Save(dialog.FileName, state);
            StatusText = $"Состояние сохранено: {dialog.FileName}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Не удалось сохранить состояние: {ex.Message}", "SpaceTree", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LoadState()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Загрузить состояние SpaceTree",
            Filter = "Состояние SpaceTree (*.spacetree.json)|*.spacetree.json|JSON (*.json)|*.json|Все файлы (*.*)|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var state = _stateStore.Load(dialog.FileName);
            LoadStateCore(state, dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            MessageBox.Show($"Не удалось загрузить состояние: {ex.Message}", "SpaceTree", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>Загрузка состояния без диалога (используется аргументом --load).</summary>
    public async Task<bool> LoadStateFileAsync(string path)
    {
        await Task.Yield();

        try
        {
            var state = _stateStore.Load(path);
            return LoadStateCore(state, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            MessageBox.Show($"Не удалось загрузить состояние: {ex.Message}", "SpaceTree", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private bool LoadStateCore(WorkspaceState state, string path)
    {
        if (state.Root is null)
        {
            throw new InvalidDataException("В файле состояния нет дерева.");
        }

        _rootModel = TreeSnapshot.Restore(state.Root);
        _displayRoot = _rootModel;
        _displayRootOwner = null;
        _history.Clear();
        _lastSummary = null;
        _selectedPath = state.SelectedPath;
        _expandedPaths.Clear();
        foreach (var expanded in state.ExpandedPaths)
        {
            _expandedPaths.Add(expanded);
        }

        _expandedPaths.Add(_rootModel.FullPath);

        Settings = state.Settings.Clone();
        Settings.Normalize();
        _settingsService.Replace(Settings);
        SaveSettingsSafe();

        SyncOptionSelections(state.SortMode, state.GroupingMode, state.ScanDepth);
        FillRecentFiles(RecentFilesService.Collect(
            _rootModel,
            Settings.RecentDays,
            ScanOptions.RelativeRecentMinSizeBytes(_rootModel.FullPath),
            100));

        RebuildTree();
        UpdateRootProperties();
        SettingsApplied?.Invoke(this, Settings);

        StatusText = $"Состояние загружено: {Path.GetFileName(path)}";
        StatsText = $"{_rootModel.FullPath} · {SizeFormatter.Format(_rootModel.Size)} · сохранено {state.SavedAt:dd.MM.yyyy HH:mm}";
        RaiseCommandStates();
        return true;
    }

    private void OpenSettings()
    {
        if (SettingsEditor is null)
        {
            return;
        }

        var edited = SettingsEditor(Settings.Clone());
        if (edited is null)
        {
            return;
        }

        edited.Normalize();
        Settings = edited;
        _settingsService.Replace(Settings);
        SaveSettingsSafe();

        if (_initialized)
        {
            SyncOptionSelections(Settings.SortMode, Settings.GroupingMode, Settings.ScanDepth);
            RebuildTree();
        }

        SettingsApplied?.Invoke(this, Settings);
        StatusText = "Настройки применены";
    }

    private void DeleteSelected()
    {
        if (SelectedNode is { IsDeletable: true } viewModel)
        {
            DeleteNode(viewModel);
        }
    }

    private void DeleteNode(NodeViewModel viewModel)
    {
        var model = viewModel.Model;
        var parentBeforeDelete = model.ParentDirectory;

        if (viewModel.IsVirtual)
        {
            MessageBox.Show(
                "Виртуальную папку нельзя удалить: на диске её не существует. Выберите файл или папку внутри.",
                "SpaceTree",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (Settings.ConfirmDeletion)
        {
            var message = $"Удалить {(viewModel.IsDirectory ? "папку" : "файл")}?\n\n" +
                          $"{model.FullPath}\n\nРазмер: {viewModel.SizeText}\n\n" +
                          $"Способ: {(Settings.UseRecycleBin ? "в корзину Windows" : "безвозвратно")}";
            var answer = MessageBox.Show(
                message,
                "Подтверждение удаления",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                return;
            }
        }

        var mode = Settings.UseRecycleBin ? DeletionMode.RecycleBin : DeletionMode.Permanent;
        var result = _deletionService.Delete(model, mode);

        if (!result.Success)
        {
            MessageBox.Show($"Не удалось удалить: {result.Error}", "SpaceTree", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        RemoveRecentByPath(model.FullPath);

        if (ReferenceEquals(_rootModel, model))
        {
            _rootModel = null;
            _displayRoot = null;
            _displayRootOwner = null;
            _history.Clear();
            _lastSummary = null;
            RootNodes.Clear();
            RecentFiles.Clear();
            SelectedNode = null;
            OnPropertyChanged(nameof(HasRecentFiles));
            StatusText = "Корневой объект удалён";
            StatsText = "Выберите другой путь для анализа";
            UpdateRootProperties();
            RebuildTree();
            RaiseCommandStates();
            return;
        }

        _expandedPaths.RemoveWhere(path =>
            string.Equals(path, model.FullPath, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(model.FullPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

        if (ReferenceEquals(_displayRoot, model))
        {
            _displayRoot = parentBeforeDelete ?? _rootModel;
            _displayRootOwner = null;
            _history.Clear();
        }

        SelectedNode = null;
        _selectedPath = null;
        RebuildTree();
        StatusText = $"Удалено ({ModeName(mode)}): {model.Name}";
        StatsText = _lastSummary is null
            ? "Готово"
            : BuildStats(_lastSummary);
        RaiseCommandStates();
    }

    private void OpenSelectedInExplorer()
    {
        if (SelectedNode is not { IsPlaceholder: false } node)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{node.FullPath}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "SpaceTree", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ShowErrors()
    {
        if (_lastSummary is null || _lastSummary.Errors.Count == 0)
        {
            return;
        }

        var lines = _lastSummary.Errors
            .Take(20)
            .Select(error => $"• {error.Path}\n  {error.Message}");

        var suffix = _lastSummary.Errors.Count > 20
            ? $"\n\n…и ещё {_lastSummary.Errors.Count - 20}."
            : string.Empty;

        MessageBox.Show(
            $"Ошибки доступа и ввода-вывода ({_lastSummary.Errors.Count}):\n\n" +
            string.Join("\n\n", lines) + suffix,
            "SpaceTree",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private ScanOptions BuildScanOptions(int depth, string rootPath) => new()
    {
        IncludeHidden = Settings.IncludeHidden,
        IncludeSystem = Settings.IncludeSystem,
        MaxDepth = depth <= 0 ? Settings.ScanDepth : depth,
        RecentFileDays = Settings.RecentDays,
        RecentFileMinSizeBytes = ScanOptions.RelativeRecentMinSizeBytes(rootPath),
        MaxTrackedFiles = 100,
        ProgressIntervalMs = 150
    };

    private void RebuildTree()
    {
        RootNodes.Clear();

        if (_displayRoot is not null)
        {
            var rootViewModel = CreateViewModel(_displayRoot, parent: null, isRoot: true);
            rootViewModel.IsExpanded = true;
            RootNodes.Add(rootViewModel);

            if (!string.IsNullOrEmpty(_selectedPath))
            {
                var selected = FindViewModel(rootViewModel, _selectedPath);
                if (selected is not null)
                {
                    SetSelectedRecursive(rootViewModel, selected);
                    _selectedNode = selected;
                }
                else
                {
                    _selectedNode = null;
                }
            }
            else
            {
                _selectedNode = null;
            }
        }
        else
        {
            _selectedNode = null;
        }

        OnPropertyChanged(nameof(SelectedNode));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasTree));
        UpdateBreadcrumbs();
        RaiseCommandStates();
        TreeChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateBreadcrumbs()
    {
        Breadcrumbs.Clear();

        if (_displayRoot is not null)
        {
            foreach (var item in BuildBreadcrumbItems())
            {
                Breadcrumbs.Add(item);
            }
        }

        OnPropertyChanged(nameof(CanGoUp));
        OnPropertyChanged(nameof(CurrentRootTitle));
        OnPropertyChanged(nameof(CurrentRootPath));
    }

    private IEnumerable<BreadcrumbItem> BuildBreadcrumbItems()
    {
        if (_displayRoot is VirtualGroupNode group)
        {
            if (_displayRootOwner is not null)
            {
                foreach (var ancestor in _displayRootOwner.SelfAndAncestors().Reverse())
                {
                    yield return new BreadcrumbItem(ancestor, null, ancestor.Name);
                }
            }

            yield return new BreadcrumbItem(group, _displayRootOwner, CurrentRootTitle, IsCurrent: true);
            yield break;
        }

        var chain = _displayRoot!.SelfAndAncestors().Reverse().ToArray();

        for (var index = 0; index < chain.Length; index++)
        {
            var node = chain[index];
            var isCurrent = index == chain.Length - 1;
            yield return new BreadcrumbItem(node, null, isCurrent ? CurrentRootTitle : node.Name, isCurrent);
        }
    }

    private NodeViewModel CreateViewModel(FileSystemNode node, NodeViewModel? parent, bool isRoot = false, FileSystemNode? groupOwner = null)
    {
        var viewModel = new NodeViewModel(node, parent)
        {
            GroupOwner = groupOwner,
            IsExpanded = _expandedPaths.Contains(node.FullPath) || isRoot,
            IsSelected = string.Equals(_selectedPath, node.FullPath, StringComparison.OrdinalIgnoreCase)
        };
        viewModel.PropertyChanged += OnNodeViewModelPropertyChanged;

        if (node is not DirectoryNode directory)
        {
            return viewModel;
        }

        if (!directory.IsLoaded)
        {
            viewModel.AddPlaceholder();
            return viewModel;
        }

        if (isRoot && _displayRoot is DirectoryNode && _displayRoot is not VirtualGroupNode &&
            GroupingMode != GroupingMode.None && string.IsNullOrEmpty(FilterText))
        {
            var groups = VirtualGrouper.Group(directory, GroupingMode);
            if (groups.Count > 0)
            {
                foreach (var group in groups)
                {
                    viewModel.Children.Add(CreateViewModel(group, viewModel, groupOwner: directory));
                }

                return viewModel;
            }
        }

        var children = NodeSorter.Sort(directory.Children, SortMode);

        foreach (var child in children)
        {
            if (!string.IsNullOrEmpty(FilterText))
            {
                var filtered = CreateFilteredViewModel(child, viewModel);
                if (filtered is not null)
                {
                    viewModel.Children.Add(filtered);
                }
            }
            else
            {
                viewModel.Children.Add(CreateViewModel(child, viewModel));
            }
        }

        return viewModel;
    }

    private NodeViewModel? CreateFilteredViewModel(FileSystemNode node, NodeViewModel parent)
    {
        var selfMatches =
            node.Name.Contains(FilterText, StringComparison.CurrentCultureIgnoreCase) ||
            node.FullPath.Contains(FilterText, StringComparison.CurrentCultureIgnoreCase);

        if (selfMatches)
        {
            return CreateViewModel(node, parent);
        }

        if (node is not DirectoryNode { IsLoaded: true } directory)
        {
            return null;
        }

        var viewModel = new NodeViewModel(node, parent)
        {
            IsExpanded = true,
            IsSelected = string.Equals(_selectedPath, node.FullPath, StringComparison.OrdinalIgnoreCase)
        };
        viewModel.PropertyChanged += OnNodeViewModelPropertyChanged;

        foreach (var child in NodeSorter.Sort(directory.Children, SortMode))
        {
            var childViewModel = CreateFilteredViewModel(child, viewModel);
            if (childViewModel is not null)
            {
                viewModel.Children.Add(childViewModel);
            }
        }

        return viewModel.Children.Count > 0 ? viewModel : null;
    }

    private IEnumerable<NodeViewModel> BuildChildViewModels(DirectoryNode directory, NodeViewModel parent)
    {
        foreach (var child in NodeSorter.Sort(directory.Children, SortMode))
        {
            if (!string.IsNullOrEmpty(FilterText))
            {
                var filtered = CreateFilteredViewModel(child, parent);
                if (filtered is not null)
                {
                    yield return filtered;
                }
            }
            else
            {
                yield return CreateViewModel(child, parent);
            }
        }
    }

    private static NodeViewModel? FindViewModel(NodeViewModel root, string path)
    {
        if (string.Equals(root.FullPath, path, StringComparison.OrdinalIgnoreCase))
        {
            return root;
        }

        foreach (var child in root.Children)
        {
            var found = FindViewModel(child, path);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static FileSystemNode? FindNodeByPath(FileSystemNode root, string path)
    {
        if (string.Equals(root.FullPath, path, StringComparison.OrdinalIgnoreCase))
        {
            return root;
        }

        foreach (var descendant in root.Descendants())
        {
            if (string.Equals(descendant.FullPath, path, StringComparison.OrdinalIgnoreCase))
            {
                return descendant;
            }
        }

        return null;
    }

    private static void SetSelectedRecursive(NodeViewModel root, NodeViewModel selected)
    {
        root.IsSelected = ReferenceEquals(root, selected);

        foreach (var child in root.Children)
        {
            if (ReferenceEquals(child, selected))
            {
                child.IsSelected = true;
            }
            else
            {
                SetSelectedRecursive(child, selected);
            }
        }
    }

    private void FillRecentFiles(IEnumerable<FileSystemNode> nodes)
    {
        RecentFiles.Clear();
        foreach (var node in nodes.Take(100))
        {
            RecentFiles.Add(new RecentFileViewModel(node));
        }

        OnPropertyChanged(nameof(HasRecentFiles));
    }

    private void MergeRecentFiles(IEnumerable<FileSystemNode> nodes)
    {
        var existing = RecentFiles.Select(item => item.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = false;

        foreach (var node in nodes.OrderByDescending(node => node.LastActivity))
        {
            if (existing.Add(node.FullPath))
            {
                RecentFiles.Add(new RecentFileViewModel(node));
                added = true;
            }
        }

        if (added)
        {
            var sorted = RecentFiles.OrderByDescending(item => item.Node.LastActivity).Take(100).ToArray();
            RecentFiles.Clear();
            foreach (var item in sorted)
            {
                RecentFiles.Add(item);
            }

            OnPropertyChanged(nameof(HasRecentFiles));
        }
    }

    private void RemoveRecentByPath(string path)
    {
        var removed = RecentFiles
            .Where(item =>
                string.Equals(item.FullPath, path, StringComparison.OrdinalIgnoreCase) ||
                item.FullPath.StartsWith(path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        foreach (var item in removed)
        {
            RecentFiles.Remove(item);
        }

        OnPropertyChanged(nameof(HasRecentFiles));
    }

    private void SyncOptionSelections(NodeSortMode sortMode, GroupingMode groupingMode, int depth)
    {
        _selectedSortOption = SortOptions.FirstOrDefault(option => option.Value == sortMode) ?? SortOptions[0];
        _selectedGroupingOption = GroupingOptions.FirstOrDefault(option => option.Value == groupingMode) ?? GroupingOptions[0];
        _selectedDepthOption = DepthOptions.FirstOrDefault(option => option.Value == depth)
                               ?? DepthOptions.First(option => option.Value == 2);

        Settings.SortMode = _selectedSortOption.Value;
        Settings.GroupingMode = _selectedGroupingOption.Value;
        Settings.ScanDepth = _selectedDepthOption.Value;

        OnPropertyChanged(nameof(SelectedSortOption));
        OnPropertyChanged(nameof(SelectedGroupingOption));
        OnPropertyChanged(nameof(SelectedDepthOption));
    }

    private void SetGroupingSilently(GroupingMode mode)
    {
        _selectedGroupingOption = GroupingOptions.First(option => option.Value == mode);
        Settings.GroupingMode = mode;
        OnPropertyChanged(nameof(SelectedGroupingOption));
    }

    private void UpdateRootProperties()
    {
        OnPropertyChanged(nameof(CurrentRootPath));
        OnPropertyChanged(nameof(HasErrors));
        RaiseCommandStates();
    }

    private void RaiseCommandStates()
    {
        foreach (var command in _commands)
        {
            command.RaiseCanExecuteChanged();
        }

        OnPropertyChanged(nameof(CanGoUp));
        OnPropertyChanged(nameof(HasErrors));
    }

    private void SaveSettingsSafe()
    {
        try
        {
            _settingsService.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Настройки не критичны для работы; не прерываем операцию.
        }
    }

    private static string BuildStats(ScanSummary summary)
    {
        var errors = summary.Errors.Count > 0 ? $" · ошибок: {summary.Errors.Count}" : string.Empty;
        return $"{summary.FileCount:N0} файлов · {summary.DirectoryCount:N0} папок · " +
               $"{SizeFormatter.Format(summary.TotalBytes)} · {summary.ElapsedText}{errors}";
    }

    private static string ModeName(DeletionMode mode) =>
        mode == DeletionMode.RecycleBin ? "корзина" : "безвозвратно";

    private static string Shorten(string value, int maxLength) =>
        value.Length <= maxLength ? value : "…" + value[^Math.Max(0, maxLength - 1)..];

    private sealed record NavigationEntry(FileSystemNode? Root, FileSystemNode? GroupOwner, string? SelectedPath);
}

/// <summary>Элемент хлебных крошек над деревом.</summary>
public sealed record BreadcrumbItem(
    FileSystemNode Target,
    FileSystemNode? GroupOwner,
    string Name,
    bool IsCurrent = false);
