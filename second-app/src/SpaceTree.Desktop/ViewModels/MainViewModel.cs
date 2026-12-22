using System.IO;
using System.Windows;
using SpaceTree.Core.Analysis;
using SpaceTree.Core.Caching;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Indexing;
using SpaceTree.Core.Management;
using SpaceTree.Core.Models;
using SpaceTree.Core.Navigation;
using SpaceTree.Core.Scanning;
using SpaceTree.Core.Settings;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.Visualization;
using SpaceTree.Desktop.Services;
using System.Windows.Media;

namespace SpaceTree.Desktop.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly JsonSettingsService _settingsService = new();
    private readonly IndexCache _cache = new();
    private CancellationTokenSource? _operation;
    private IndexChangeTracker? _tracker;
    private readonly HashSet<string> _expanded = new(FileIndex.PathComparer);
    private IndexNavigation? _navigation;
    private readonly AnalysisSelection _selection = new();
    private FileIndex? _index;
    private ScanOptions? _activeOptions;
    private bool _busy;
    private bool _showStop;
    private string _status = "";
    private bool _filtering;
    private string _appliedFilter = "";
    private long _filterVersion;
    private CancellationTokenSource? _filterOperation;
    private Task _filterTask = Task.CompletedTask;
    private string _filter = "";
    private bool _hasChanges;
    private IReadOnlyList<RowView> _rows = [];
    private IReadOnlyList<SpaceSlice> _pie = [];
    private IReadOnlyList<SpaceSlice> _map = [];
    private IReadOnlyList<FileSystemNode>? _chartSource;
    private long _chartRevision = -1;
    private bool _pieReady, _mapReady;
    public int ChartTab { get; set; }
    private IReadOnlyList<AnalysisRow> _analysis = [];
    private FileSystemNode? _root;
    private FileSystemNode? _selected;
    private IReadOnlyList<Breadcrumb> _breadcrumbs = [];

    public AppSettings Settings { get; private set; }
    public IReadOnlyList<DriveDescriptor> Drives { get; }
    public IReadOnlyList<NamedValue<NodeSortMode>> SortOptions { get; } =
    [
        new(NodeSortMode.SizeDescending, "Размер ↓"), new(NodeSortMode.SizeAscending, "Размер ↑"),
        new(NodeSortMode.NameAscending, "Имя А–Я"), new(NodeSortMode.NameDescending, "Имя Я–А"),
        new(NodeSortMode.DateNewest, "Дата ↓"), new(NodeSortMode.DateOldest, "Дата ↑"),
        new(NodeSortMode.Type, "Тип")
    ];
    public IReadOnlyList<NamedValue<GroupingMode>> GroupOptions { get; } =
        Enum.GetValues<GroupingMode>().Select(v => new NamedValue<GroupingMode>(v, v.ToRussian())).ToArray();
    public IReadOnlyList<NamedValue<AnalysisMode>> AnalysisOptions { get; } =
    [
        new(AnalysisMode.LargestFiles, "Крупнейшие файлы"), new(AnalysisMode.LargestFolders, "Крупнейшие папки"),
        new(AnalysisMode.RecentlyCreated, "Недавно созданные"), new(AnalysisMode.RecentlyModified, "Недавно изменённые"),
        new(AnalysisMode.OldLargeFiles, "Давно не изменялись")
    ];
    public MainViewModel()
    {
        Settings = _settingsService.Load();
        Drives = DiskInfoProvider.GetDrives();
        Sort = Settings.SortMode;
        Grouping = Settings.GroupingMode;
        Recursive = Settings.RecursiveGrouping;
    }
    public bool IsBusy { get => _busy; private set { if (SetProperty(ref _busy, value)) { OnPropertyChanged(nameof(IsIdle)); NotifySession(); } } }
    public bool IsIdle => !IsBusy;
    public bool IsFiltering { get => _filtering; private set { if (SetProperty(ref _filtering, value)) NotifySession(); } }
    public bool IsWorking => IsBusy || IsFiltering;
    public bool CanChooseTarget => !IsWorking;
    public bool CanSearch => IsIdle && HasData;
    public bool HasAppliedFilter => !string.IsNullOrWhiteSpace(_appliedFilter);
    public string WorkStatus => IsFiltering ? "Поиск…" : Status;
    // Наличие индекса и доступность его результатов — разные состояния.
    public bool HasData => _index is not null && _selection.ResultsVisible;
    public bool CanUseResults => !IsWorking && HasData;
    public bool CanAnalyze => CanChooseTarget && _selection.CanAnalyze;
    public bool CanStop => IsBusy && _showStop;
    public bool CanReturnToResults => CanChooseTarget && _index is not null && _selection.CanReturnToResults;
    public bool CanEdit => CanUseResults && _index is { IsStale: false };
    public bool HasChanges { get => _hasChanges; private set { if (SetProperty(ref _hasChanges, value)) OnPropertyChanged(nameof(ShowChanges)); } }
    public bool ShowChanges => HasData && HasChanges;
    public string EmptyTitle => IsBusy ? (_selection.IsAnalyzing ? "Выполняется анализ…" : "Подготовка результатов…") :
        _selection.HasTarget ? "Нажмите «Анализ»" : "Выберите том или папку";
    public string Status { get => _status; private set { if (SetProperty(ref _status, value)) OnPropertyChanged(nameof(WorkStatus)); } }
    public string ScanPath
    {
        get => _selection.Address;
        set { if (!string.Equals(value, _selection.Address, StringComparison.Ordinal)) ChooseTarget(value); }
    }
    public string AddressBarPath
    {
        get
        {
            if (!HasData)
                return ScanPath;

            return CurrentRoot is { IsVirtual: false } root
                ? root.FullPath
                : _selection.ResultAddress ?? ScanPath;
        }
        set
        {
            if (!string.Equals(value, AddressBarPath, StringComparison.Ordinal))
                ChooseTarget(value);
        }
    }

    public void ChooseTarget(string? path)
    {
        if (IsWorking) return;
        _selection.SelectTarget(path);
        Selected = null;
        Status = "";
        NotifySession();
    }
    public async Task ReturnToResultsAsync()
    {
        if (!CanReturnToResults || !_selection.ReturnToResults()) return;
        Status = _activeOptions is { } active && (active.IncludeHidden != Settings.IncludeHidden || active.IncludeSystem != Settings.IncludeSystem)
            ? "Предыдущие результаты · новые параметры действуют при следующем анализе" : "Предыдущие результаты";
        NotifyInfo();
        await RebuildAsync(); // Только проекция сохранённого в памяти индекса, без чтения диска.
    }
    public string Filter { get => _filter; private set => SetProperty(ref _filter, value); }
    private void SetAppliedFilter(string value)
    {
        _appliedFilter = value;
        OnPropertyChanged(nameof(HasAppliedFilter));
        OnPropertyChanged(nameof(ScanInfo));
    }

    public void RequestFilter(string text)
    {
        if (!CanSearch || text == Filter) return;
        Filter = text;
        _filterVersion++;
        _filterOperation?.Cancel();
        IsFiltering = true;
    }

    public async Task ApplyFilterAsync()
    {
        if (!CanSearch || _index is null || _navigation is null || CurrentRoot is null) return;
        var version = _filterVersion;
        await _filterTask; // Один рабочий запрос одновременно; новый всегда отменяет старый.
        if (version != _filterVersion || !IsFiltering) return;
        using var cts = new CancellationTokenSource();
        _filterOperation = cts;
        var token = cts.Token;
        var index = _index; var root = CurrentRoot; var location = _navigation.Current;
        var term = Filter; var analysisActive = AnalysisActive;
        async Task SearchAsync()
        {
            try
            {
                var view = await PrepareViewAsync(index, location, term,
                    new HashSet<string>(_expanded, FileIndex.PathComparer), token, root);
                var analysis = analysisActive
                    ? await PrepareAnalysisAsync(index, location.Path, view.Root, term, token)
                    : null;
                if (version != _filterVersion || token.IsCancellationRequested) return;
                Selected = null;
                ApplyPreparedView(view, location);
                if (analysis is not null) AnalysisRows = analysis;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (version == _filterVersion) DarkDialog.Show("Не удалось выполнить поиск", ex.Message); }
            finally
            {
                if (ReferenceEquals(_filterOperation, cts)) _filterOperation = null;
                if (version == _filterVersion) IsFiltering = false;
            }
        }
        _filterTask = SearchAsync();
        await _filterTask;
    }
    public NodeSortMode Sort { get; set; }
    public GroupingMode Grouping { get; set; }
    public bool Recursive { get; set; }
    public GroupingScope Scope => Recursive ? GroupingScope.Recursive : GroupingScope.Local;
    public bool AnalysisActive { get; set; }
    public AnalysisMode AnalysisMode { get; set; } = AnalysisMode.RecentlyModified;
    private const int AnalysisDays = 30;
    public IReadOnlyList<RowView> Rows { get => _rows; private set => SetProperty(ref _rows, value); }
    public IReadOnlyList<SpaceSlice> Pie { get => _pie; private set => SetProperty(ref _pie, value); }
    public IReadOnlyList<SpaceSlice> Map { get => _map; private set => SetProperty(ref _map, value); }
    public IReadOnlyList<AnalysisRow> AnalysisRows { get => _analysis; private set => SetProperty(ref _analysis, value); }
    public IReadOnlyList<Breadcrumb> Breadcrumbs { get => _breadcrumbs; private set => SetProperty(ref _breadcrumbs, value); }
    public FileSystemNode? CurrentRoot { get => _root; private set => SetProperty(ref _root, value); }
    public FileSystemNode? Selected { get => _selected; set { if (SetProperty(ref _selected, value)) OnPropertyChanged(nameof(Details)); } }
    public string CurrentTitle => CurrentRoot?.Name ?? "Нет результатов";
    public string CurrentPath => _navigation?.Current.Path ?? ScanPath;
    public string RootPath => _index?.Root.FullPath ?? "";
    public string CurrentSize => CurrentRoot is null ? "—" : SizeFormatter.Format(CurrentRoot.Size);
    public string ScopeLabel => CurrentRoot is VirtualGroupNode v ? $"в группе «{v.Name}»" :
        CurrentRoot is { } n && !FileIndex.PathComparer.Equals(n.FullPath, ScanPath) ? $"найдено в {n.FullPath}" : "найдено";
    public string VolumeInfo => _index is null ? "" : _index.VolumeCapacity <= 0 ? "Ёмкость тома неизвестна" :
        $"{SizeFormatter.Format(_index.VolumeUsed)} занято из {SizeFormatter.Format(_index.VolumeCapacity)}";
    public string UsageExplanation => _index is null ? "Сначала выполните сканирование." :
        $"В открытой области найдено: {CurrentSize}\nВо всём индексе: {SizeFormatter.Format(_index.Root.Size)}\n" +
        $"На томе по данным Windows: {VolumeInfo}\n\n" +
        "% от каталога — размер файла или папки, делённый на суммарный логический размер найденных объектов в открытой области. При переходе в папку или виртуальную группу основание меняется. Поиск по имени его не меняет.\n\n" +
        "% ёмкости тома — логический размер объекта, делённый на общую ёмкость тома, включая свободное место. " +
        "Дополнительный столбец «% занятого тома» делит размер на занятые байты по Windows.\n\n" +
        "Найденное и занятое место могут различаться: настройки скрытых и системных файлов, ограничения доступа, ссылки, особенности NTFS, сжатие и размеры выделенных кластеров. " +
        "Логический размер не равен объёму, который гарантированно освободится после удаления.";
    public string ScanInfo => !HasData || CurrentRoot is null ? "" :
        (HasAppliedFilter ? $"Найдено: {Rows.Count:N0} · " : "") +
        $"В каталоге: {(CurrentRoot.IsDirectory ? CurrentRoot.ChildCount : 1):N0} объектов" +
        (_index?.IsStale == true ? " · снимок" : "");
    public bool HasScanErrors => HasData && _index?.ErrorCount > 0;
    public string ErrorLabel => _index is null ? "" : $"Не все объекты прочитаны: {_index.ErrorCount:N0}";
    public string ErrorDetails
    {
        get
        {
            if (_index is null || _index.ErrorCount == 0) return "При сканировании не зарегистрировано ошибок чтения.";
            var samples = _index.Errors;
            var denied = samples.Count(e => e.IsAccessDenied);
            var text = $"Зарегистрировано попыток чтения с ошибкой: {_index.ErrorCount:N0}. Это не обязательно число файлов: одна недоступная папка может содержать много объектов. " +
                "Часть данных могла не попасть в результат, поэтому найденный размер может быть неполным.\n\n" +
                "Частые причины — права доступа, файл используется системой, объект изменился или исчез во время сканирования. Системные и скрытые файлы также зависят от настроек. " +
                "Это не означает, что диск неисправен. Не удаляйте системные файлы и не изменяйте права доступа ради анализа.";
            if (samples.Count == 0) return text + "\n\nСнимок сохранил количество ошибок, но не список путей. Новый анализ даст подробности.";
            return text + $"\n\nСохранено примеров: {samples.Count:N0}; из них отказов в доступе: {denied:N0}.\n\n" +
                string.Join("\n\n", samples.Select(e => $"{(e.IsAccessDenied ? "Нет доступа" : "Не удалось прочитать")} — {e.Path}\n{e.Message}"));
        }
    }
    public string Details => Selected is not { } n ? "Выберите файл или папку" :
        $"{n.Name}\n{SizeFormatter.FormatExact(n.Size)}\n{(n.IsVirtual ? "Виртуальная папка" : n.FullPath)}\nИзменён: {(n.LastWriteTime == DateTime.MinValue ? "—" : n.LastWriteTime.ToString("dd.MM.yyyy HH:mm"))}\n" +
        (n.IsDirectory ? $"Вложено: {n.FilesInSubtree:N0} файлов, {n.FoldersInSubtree:N0} папок" : $"Тип: {FileTypeClassifier.GetDisplayName(Path.GetExtension(n.Name))}");
    public bool CanBack => CanUseResults && _navigation?.HasBack == true;
    public bool CanForward => CanUseResults && _navigation?.HasForward == true;
    public bool CanUp => CanUseResults && _navigation is not null && (_navigation.Current.IsGroup || _index?.Find(_navigation.Current.Path)?.ParentDirectory is not null);
    public string? DestinationFolder => !HasData ? null : Selected is DirectoryNode { IsVirtual: false } dir ? dir.FullPath :
        CurrentRoot is DirectoryNode { IsVirtual: false } root ? root.FullPath : null;
    public ScanOptions Options => _activeOptions ?? BuildOptions();
    private ScanOptions BuildOptions() => new()
    {
        IncludeHidden = Settings.IncludeHidden, IncludeSystem = Settings.IncludeSystem, MaxDepth = int.MaxValue,
        RecentFileDays = Settings.RecentDays, RecentFileMinSizeBytes = Settings.RecentMinMegabytes * 1024L * 1024
    };

    private async Task RunAsync(Func<CancellationToken, Task> action, bool showStop = true, string? temporaryStatus = null)
    {
        if (IsWorking) return;
        using var cts = new CancellationTokenSource();
        _operation = cts;
        _showStop = showStop;
        var previousStatus = Status;
        if (temporaryStatus is not null) Status = temporaryStatus;
        IsBusy = true;
        try
        {
            await action(cts.Token);
            if (temporaryStatus is not null && Status == temporaryStatus) Status = previousStatus;
        }
        catch (OperationCanceledException) { Status = "Операция отменена"; }
        catch (Exception ex) { Status = "Ошибка: " + ex.Message; DarkDialog.Show("Не удалось выполнить операцию", ex.Message); }
        finally { _operation = null; _showStop = false; IsBusy = false; NotifyInfo(); }
    }

    // Единственная команда запуска нового анализа — явное нажатие «Анализ».
    public Task AnalyzeSelectedAsync() => CanAnalyze ? AnalyzeAsync(ScanPath, preserveLocation: false) : Task.CompletedTask;

    private Task AnalyzeAsync(string path, bool preserveLocation) => RunAsync(async token =>
    {
        var originalLocation = preserveLocation ? _navigation?.Current : null;
        // Новый индекс не содержит ссылок на элементы старого снимка.
        while (originalLocation?.Remainder is { } visual) originalLocation = visual.Parent;
        _selection.SelectTarget(path);
        if (!_selection.TryBeginAnalysis(out var chosen)) return;
        NotifySession();
        try
        {
            Status = "Подготовка анализа…";
            var requested = Path.TrimEndingDirectorySeparator(Path.GetFullPath(chosen.Trim().Trim('"')));
            var options = BuildOptions();
            // Явный анализ всегда читает текущее состояние диска.
            Status = "Анализ: 0 объектов";
            var acceptProgress = true;
            var progress = new Progress<ScanProgress>(p =>
            {
                if (acceptProgress && !token.IsCancellationRequested)
                    Status = $"Анализ: {p.FilesScanned + p.DirectoriesScanned:N0} объектов · {p.BytesText}";
            });
            FileIndex fresh;
            try { fresh = await Task.Run(() => FileIndex.ScanAsync(requested, options, progress, token), token); }
            finally { acceptProgress = false; }
            var navigation = new IndexNavigation(fresh.Root.FullPath);
            if (originalLocation is not null && fresh.Find(originalLocation.Path) is not null)
                navigation.Go(originalLocation);

            Status = "Подготовка результатов…";
            var view = await PrepareViewAsync(fresh, navigation.Current, "", new HashSet<string>(FileIndex.PathComparer), token);
            token.ThrowIfCancellationRequested();

            // После готовой проекции сохраняем снимок до разблокировки файловых операций.
            // Отмена записи кэша не уничтожает уже завершённый анализ.
            var completedStatus = "Анализ завершён";
            if (Settings.CacheEnabled)
            {
                Status = "Сохранение индекса…";
                try { await Task.Run(() => _cache.SaveAsync(fresh, options, token), token); }
                catch (OperationCanceledException) { completedStatus = "Анализ завершён · сохранение кэша отменено"; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException || ex is ArgumentException { ParamName: "fileTime" })
                { completedStatus = "Анализ завершён · кэш не сохранён"; }
            }
            _tracker?.Dispose(); _tracker = null;
            _index = fresh; _activeOptions = options; _navigation = navigation;
            _expanded.Clear(); Selected = null; Filter = ""; AnalysisRows = [];
            ApplyPreparedView(view, navigation.Current);
            _selection.CompleteAnalysis(navigation.Current.Path);
            Settings.LastScanPath = requested;
            SaveSettings();
            StartWatcher();
            Status = completedStatus;
            NotifyInfo();
            if (AnalysisActive) await BuildAnalysisAsync(CancellationToken.None);
        }
        finally
        {
            // Отмена до публикации оставляет прежние результаты и новый путь для повторной попытки.
            _selection.CancelAnalysis();
            NotifySession();
        }
    });

    // Обновление возможно только после публикации результатов, а не на стартовом экране.
    public Task RefreshAsync() => CanUseResults && _index is not null
        ? AnalyzeAsync(_index.Root.FullPath, preserveLocation: true) : Task.CompletedTask;

    public Task UpdateChangesAsync()
    {
        if (!CanUseResults) return Task.CompletedTask;
        if (_index is null || _tracker is null || _tracker.RequiresFullScan || _index.IsStale)
            return RefreshAsync();
        return RunAsync(async token =>
        {
            var paths = _tracker.Drain().OrderBy(p => p.Length).ToArray();
            if (paths.Length == 0) { Status = "Изменений не замечено"; return; }
            var index = _index;
            Status = "Обновление изменившихся объектов…";
            try
            {
                await Task.Run(async () =>
                {
                    var processed = new List<string>();
                    foreach (var path in paths)
                    {
                        token.ThrowIfCancellationRequested();
                        if (FileIndex.PathComparer.Equals(path, index.Root.FullPath)) continue;
                        if (processed.Any(parent => PathSafety.IsInside(path, parent))) continue;
                        await index.RefreshEntryAsync(path, Options, token);
                        processed.Add(path);
                    }
                    index.MarkUpdated();
                }, token);
            }
            catch { index.MarkStale(); throw; }
            EnsureLocation();
            await BuildViewAsync(token);
            Status = "Изменения обновлены";
        });
    }

    private void StartWatcher()
    {
        _tracker?.Dispose(); _tracker = null;
        if (_index?.Root is DirectoryNode)
        {
            try { _tracker = new IndexChangeTracker(_index.Root.FullPath); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        HasChanges = false;
    }
    public void PollChanges()
    {
        if (IsWorking) return;
        HasChanges = _tracker?.HasChanges == true;
        if (_tracker?.RequiresFullScan == true)
        {
            _index?.MarkStale();
            NotifyInfo();
        }
    }

    public Task RebuildAsync() => CanUseResults ? RunAsync(BuildViewAsync, showStop: false, temporaryStatus: "Обновление представления…") : Task.CompletedTask;
    private sealed record PreparedView(FileSystemNode Root, IReadOnlyList<RowView> Rows,
        IReadOnlyList<FileSystemNode> ChartItems, IReadOnlyList<SpaceSlice> Pie,
        IReadOnlyList<SpaceSlice> Map, long Revision, bool PieReady, bool MapReady);

    private Task<PreparedView> PrepareViewAsync(FileIndex index, NavigationLocation location,
        string filter, IReadOnlySet<string> expanded, CancellationToken token, FileSystemNode? existingRoot = null)
    {
        var sort = Sort; var grouping = Grouping; var scope = Scope;
        var oldSource = _chartSource; var oldRevision = _chartRevision;
        var oldPie = Pie; var oldMap = Map;
        var pieReady = _pieReady; var mapReady = _mapReady; var chart = ChartTab;
        return Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            var view = existingRoot is not null && !string.IsNullOrWhiteSpace(filter)
                ? IndexProjectionService.SearchView(index, existingRoot, sort, filter, token)
                : IndexProjectionService.Build(index, location, sort, grouping, scope, expanded, filter, token);
            var reuse = ReferenceEquals(oldSource, view.ChartItems) && oldRevision == index.Revision;
            var reusePie = reuse && pieReady; var reuseMap = reuse && mapReady;
            var prepared = new PreparedView(view.Root, view.Rows.Select(r => new RowView(r)).ToArray(), view.ChartItems,
                reusePie ? oldPie : chart == 1 ? SpaceLayout.Prepare(view.ChartItems, 12) : [],
                reuseMap ? oldMap : chart == 2 ? SpaceLayout.PrepareAll(view.ChartItems) : [],
                index.Revision, reusePie || chart == 1, reuseMap || chart == 2);
            token.ThrowIfCancellationRequested();
            return prepared;
        }, token);
    }
    private void ApplyPreparedView(PreparedView view, NavigationLocation location)
    {
        CurrentRoot = view.Root;
        Rows = view.Rows;
        SetAppliedFilter(Filter);
        Pie = view.Pie; Map = view.Map; _chartSource = view.ChartItems; _chartRevision = view.Revision;
        _pieReady = view.PieReady; _mapReady = view.MapReady;
        var selectedPath = Selected?.FullPath;
        Selected = selectedPath is null ? null : Rows.FirstOrDefault(row => FileIndex.PathComparer.Equals(row.Node.FullPath, selectedPath))?.Node;
        Breadcrumbs = BuildBreadcrumbs();
        _selection.NavigateResults(location.Path);
    }
    private async Task BuildViewAsync(CancellationToken token)
    {
        if (_index is null || _navigation is null) return;
        EnsureLocation();
        var index = _index; var location = _navigation.Current;
        var view = await PrepareViewAsync(index, location, Filter, new HashSet<string>(_expanded, FileIndex.PathComparer), token);
        ApplyPreparedView(view, location);
        NotifyInfo();
        if (AnalysisActive) await BuildAnalysisAsync(token);
    }
    public Task RefreshChartAsync() => CanUseResults && _chartSource is not null &&
        ((ChartTab == 1 && !_pieReady) || (ChartTab == 2 && !_mapReady))
        ? RunAsync(async token =>
        {
            var source = _chartSource!;
            if (ChartTab == 1)
            {
                Pie = await Task.Run(() => SpaceLayout.Prepare(source, 12), token);
                _pieReady = true;
            }
            else if (ChartTab == 2)
            {
                Map = await Task.Run(() => SpaceLayout.PrepareAll(source), token);
                _mapReady = true;
            }
        }, showStop: false, temporaryStatus: "Подготовка визуализации…") : Task.CompletedTask;
    public Task RefreshAnalysisAsync() => CanUseResults ? RunAsync(BuildAnalysisAsync, showStop: false, temporaryStatus: "Расчёт отбора файлов…") : Task.CompletedTask;
    private Task<AnalysisRow[]> PrepareAnalysisAsync(FileIndex index, string scope, FileSystemNode? root,
        string term, CancellationToken token)
    {
        var mode = AnalysisMode;
        // Готовые режимы: последние/предыдущие 30 дней и без скрытого порога размера.
        return Task.Run(() => SpaceAnalysis.Query(index, scope, mode, days: AnalysisDays, minBytes: 0,
            pattern: term, scopeRoot: root, token: token)
            .Select(entry => new AnalysisRow(entry)).ToArray(), token);
    }

    private async Task BuildAnalysisAsync(CancellationToken token)
    {
        if (_index is null) return;
        var rows = await PrepareAnalysisAsync(_index, CurrentPath, CurrentRoot, Filter, token);
        token.ThrowIfCancellationRequested();
        AnalysisRows = rows;
    }
    private IReadOnlyList<Breadcrumb> BuildBreadcrumbs()
    {
        if (_index is null || _navigation is null) return [];
        var chain = new List<Breadcrumb>();
        var node = _index.Find(_navigation.Current.Path) ?? _index.Root;
        foreach (var n in node.SelfAndAncestors().Reverse()) chain.Add(new(n.Name, n.FullPath));
        if (_navigation.Current.Remainder is not null && _navigation.Current.GroupKey is not null)
            chain.Add(new("Остальные", null));
        if (CurrentRoot is VirtualGroupNode v) chain.Add(new(v.Name, null));
        return chain;
    }
    public Task ToggleAsync(RowView row)
    {
        if (!row.CanExpand || !CanUseResults) return Task.CompletedTask;
        if (!_expanded.Add(row.Node.FullPath)) _expanded.Remove(row.Node.FullPath);
        return RebuildAsync();
    }
    public Task OpenAsync(FileSystemNode node)
    {
        if (_navigation is null || !CanUseResults || !node.IsDirectory) return Task.CompletedTask;
        var location = node is VirtualGroupNode group
            ? new NavigationLocation(_navigation.Current.Path, group.Mode, Scope, group.Key, _navigation.Current.Remainder)
            : new NavigationLocation(node.FullPath);
        return GoAsync(location);
    }
    public async Task<bool> OpenRemainderAsync(IReadOnlyList<SpaceSlice> members)
    {
        if (!CanUseResults || _index is null || _navigation is null || members.Count == 0) return false;
        // Если весь экран заняла одна группа, табличный вид позволит выбрать любой из её объектов.
        var showTree = members.Count >= (_chartSource?.Count ?? int.MaxValue);
        var parent = _navigation.Current;
        if (showTree && parent.Remainder is not null) return true;
        await GoAsync(new NavigationLocation(parent.Path, Remainder: new VisualRemainder(_index, parent, members)));
        return showTree;
    }

    public Task GoAsync(NavigationLocation next)
    {
        if (_navigation is null || !CanUseResults || _index?.Find(next.Path) is null) return Task.CompletedTask;
        _navigation.Go(next); Filter = ""; _expanded.Clear(); Selected = null;
        return RebuildAsync();
    }
    public Task BackAsync() { if (!CanBack) return Task.CompletedTask; _navigation?.Back(); _expanded.Clear(); Filter = ""; return RebuildAsync(); }
    public Task ForwardAsync() { if (!CanForward) return Task.CompletedTask; _navigation?.Forward(); _expanded.Clear(); Filter = ""; return RebuildAsync(); }
    public Task UpAsync()
    {
        if (!CanUp || _navigation is null || _index is null) return Task.CompletedTask;
        if (_navigation.Current.Remainder is { } remainder)
            return GoAsync(_navigation.Current.GroupKey is not null
                ? new NavigationLocation(_navigation.Current.Path, Remainder: remainder)
                : remainder.Parent);
        if (_navigation.Current.IsGroup) return GoAsync(new(_navigation.Current.Path));
        return _index.Find(_navigation.Current.Path)?.ParentDirectory is { } parent ? GoAsync(new(parent.FullPath)) : Task.CompletedTask;
    }
    public async Task RevealAsync(FileSystemNode node)
    {
        if (!CanUseResults || node.ParentDirectory is not { } parent) return;
        Grouping = GroupingMode.None;
        await GoAsync(new(parent.FullPath));
        Selected = _index?.Find(node.FullPath);
    }
    private void EnsureLocation()
    {
        if (_index is not null && _navigation is not null && _index.Find(_navigation.Current.Path) is null)
            _navigation.Reset(_index.Root.FullPath);
    }

    public Task CreateAsync(string folder, string name, bool directory) => RunAsync(async token =>
    {
        EnsureEditable();
        var index = _index!;
        var result = await Task.Run(() => new IndexFileOperations(index, Options).CreateAsync(folder, name, directory, token), token);
        await BuildViewAsync(CancellationToken.None);
        Selected = index.Find(result);
        Status = "Создано: " + name;
    });
    public Task RenameAsync(string path, string name) => RunAsync(async token =>
    {
        EnsureEditable();
        var index = _index!;
        var result = await Task.Run(() => new IndexFileOperations(index, Options).RenameAsync(path, name, token), token);
        await BuildViewAsync(CancellationToken.None);
        Selected = index.Find(result);
        Status = "Переименовано";
    });
    public Task ExecuteAsync(string[] paths, FileAction action, string? target = null) => RunAsync(async token =>
    {
        EnsureEditable();
        var index = _index!;
        var mode = Settings.UseRecycleBin ? DeletionMode.RecycleBin : DeletionMode.Permanent;
        Status = "Выполняется файловая операция…";
        var results = await Task.Run(() => new IndexFileOperations(index, Options).ExecuteAsync(paths, action, target, mode, token), token);
        Selected = null; await BuildViewAsync(CancellationToken.None);
        var errors = results.Where(r => !r.Success).ToArray();
        Status = $"Выполнено: {results.Count - errors.Length} из {paths.Length}";
        if (errors.Length > 0) DarkDialog.Show("Не все операции выполнены", string.Join("\n\n", errors.Take(10).Select(e => $"{e.Path}\n{e.Error}")));
    });
    private void EnsureEditable()
    {
        if (!HasData || _index is null || _index.IsStale) throw new InvalidOperationException("Сначала выполните актуальный анализ.");
    }

    public Task ExportAsync(string path) => RunAsync(async token =>
    {
        if (!HasData || _index is null) return;
        Status = "Сохранение снимка…";
        await Task.Run(() => IndexCache.SaveFileAsync(path, _index, token), token);
        Status = "Снимок сохранён";
    });
    public Task ImportAsync(string path) => RunAsync(async token =>
    {
        Status = "Загрузка снимка…";
        var loaded = await Task.Run(() => IndexCache.LoadFileAsync(path, token), token);
        var navigation = new IndexNavigation(loaded.Root.FullPath);
        var view = await PrepareViewAsync(loaded, navigation.Current, "", new HashSet<string>(FileIndex.PathComparer), token);
        token.ThrowIfCancellationRequested();
        _tracker?.Dispose(); _tracker = null; _activeOptions = BuildOptions();
        _index = loaded; _navigation = navigation;
        _expanded.Clear(); Selected = null; Filter = ""; AnalysisRows = [];
        ApplyPreparedView(view, navigation.Current);
        _selection.PublishSnapshot(navigation.Current.Path);
        HasChanges = false;
        Status = "Снимок загружен. Обновите перед файловыми операциями.";
        NotifyInfo();
        if (AnalysisActive) await BuildAnalysisAsync(CancellationToken.None);
    });

    public void ApplySettings(AppSettings settings)
    {
        Settings = settings; Sort = settings.SortMode; Grouping = settings.GroupingMode;
        Recursive = settings.RecursiveGrouping;
        SaveSettings();
        OnPropertyChanged(nameof(Settings));
    }
    public void SaveSettings()
    {
        Settings.SortMode = Sort; Settings.GroupingMode = Grouping; Settings.RecursiveGrouping = Recursive;
        try { _settingsService.Replace(Settings); _settingsService.Save(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    private void NotifySession()
    {
        foreach (var name in new[] { nameof(ScanPath), nameof(AddressBarPath), nameof(HasData), nameof(CanAnalyze), nameof(CanUseResults),
            nameof(CanReturnToResults), nameof(IsWorking), nameof(CanChooseTarget), nameof(CanSearch), nameof(WorkStatus), nameof(CanStop), nameof(CanEdit), nameof(EmptyTitle), nameof(ShowChanges), nameof(ScanInfo),
            nameof(HasScanErrors), nameof(ScopeLabel), nameof(CanUp), nameof(CanBack), nameof(CanForward) })
            OnPropertyChanged(name);
    }
    private void NotifyInfo()
    {
        NotifySession();
        foreach (var name in new[] { nameof(CurrentTitle), nameof(CurrentPath), nameof(RootPath), nameof(CurrentSize),
            nameof(VolumeInfo), nameof(ErrorLabel), nameof(UsageExplanation), nameof(ErrorDetails), nameof(Details) })
            OnPropertyChanged(name);
    }
    public void Cancel() { if (_operation is not null) { Status = "Отмена операции…"; _operation.Cancel(); } }
    public void Dispose() { _filterVersion++; _filterOperation?.Cancel(); Cancel(); _tracker?.Dispose(); _tracker = null; }
}

public sealed record Breadcrumb(string Name, string? Path);
public sealed class RowView(IndexRow row)
{
    public FileSystemNode Node => row.Node;
    public string Name => Node.Name;
    public string ParentPath => Node.ParentDirectory?.FullPath ?? Node.FullPath;
    public string FullPath => Node.IsVirtual ? "Виртуальная папка" : Node.FullPath;
    public string Size => SizeFormatter.Format(Node.Size);
    public double CataloguePercent => Math.Min(100, row.CataloguePercent);
    public double DiskPercent => Math.Min(100, row.DiskPercent);
    public string CatalogueText => SizeFormatter.FormatPercent(row.CataloguePercent, row.CatalogueBytes > 0);
    public string DiskText => SizeFormatter.FormatPercent(row.DiskPercent, row.VolumeBytes > 0);
    public string DiskUsedText => SizeFormatter.FormatPercent(row.DiskUsedPercent, row.VolumeUsedBytes > 0);
    public string ParentText => SizeFormatter.FormatPercent(row.ParentPercent, row.ParentBytes > 0);
    public string CatalogueTooltip => $"{Size} / {SizeFormatter.Format(row.CatalogueBytes)} найдено в открытой области = {CatalogueText}";
    public string DiskTooltip => row.VolumeBytes > 0 ? $"{Size} / {SizeFormatter.Format(row.VolumeBytes)} полной ёмкости = {DiskText}" : "Ёмкость тома неизвестна";
    public string Date => Node.LastWriteTime == DateTime.MinValue ? "—" : Node.LastWriteTime.ToString("dd.MM.yy HH:mm");
    public string Count => Node.IsDirectory ? $"{Node.FilesInSubtree:N0} / {Node.FoldersInSubtree:N0}" : "—";
    public Thickness Indent => new(Math.Min(240, row.Level * 17), 0, 0, 0);
    private static readonly Geometry ExpandedChevron = CreateChevron("M 2,3 L 6,7 10,3");
    private static readonly Geometry ClosedChevron = CreateChevron("M 3,2 L 7,6 3,10");
    private static Geometry CreateChevron(string path) { var g = Geometry.Parse(path); g.Freeze(); return g; }
    public Geometry ChevronGeometry => row.Expanded ? ExpandedChevron : ClosedChevron;
    public bool CanExpand => row.CanExpand;
    public bool IsDirectory => Node.IsDirectory;
    public bool IsVirtual => Node.IsVirtual;
}
public sealed record AnalysisRow(AnalysisEntry Entry)
{
    public FileSystemNode Node => Entry.Node;
    public string Name => Node.Name;
    public string Path => Node.FullPath;
    public string Size => SizeFormatter.Format(Node.Size);
    public string Date => Node.LastActivity == DateTime.MinValue ? "—" : Node.LastActivity.ToString("dd.MM.yyyy HH:mm");
}
