using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceTree.Core.Analysis;
using SpaceTree.Core.Formatting;
using SpaceTree.Core.Grouping;
using SpaceTree.Core.Management;
using SpaceTree.Core.Models;
using SpaceTree.Core.Reporting;
using SpaceTree.Core.Scanning;
using SpaceTree.Core.Settings;
using SpaceTree.Core.Sorting;
using SpaceTree.Core.State;

namespace SpaceTree.Cli;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static int Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }
        catch (IOException)
        {
            // В некоторых средах консоль недоступна — продолжаем с настройками по умолчанию.
        }

        try
        {
            return Run(args);
        }
        catch (Exception ex)
        {
            WriteError($"Ошибка: {ex.Message}");
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            PrintHelp();
            return 0;
        }

        var parsed = ParsedArgs.Parse(args);

        if (parsed.HasFlag("help"))
        {
            PrintHelp();
            return 0;
        }

        if (parsed.HasFlag("version"))
        {
            return PrintVersion();
        }

        var command = parsed.Positional.FirstOrDefault()?.ToLowerInvariant() ?? "help";

        return command switch
        {
            "help" or "--help" or "-h" or "/?" => PrintHelpAndReturn(),
            "version" or "--version" or "-v" => PrintVersion(),
            "drives" => ListDrives(),
            "scan" => Scan(parsed),
            "load" => LoadState(parsed),
            "delete" or "del" => Delete(parsed),
            "settings" or "config" => Settings(parsed),
            _ => UnknownCommand(command)
        };
    }

    private static int PrintHelpAndReturn()
    {
        PrintHelp();
        return 0;
    }

    private static int PrintVersion()
    {
        Console.WriteLine("SpaceTree CLI 1.0 — визуализатор и анализатор дискового пространства");
        Console.WriteLine("Ядро: SpaceTree.Core, графика: SpaceTree.Desktop (WPF)");
        return 0;
    }

    private static int UnknownCommand(string command)
    {
        WriteError($"Неизвестная команда: {command}");
        Console.WriteLine("Подсказка: spacetree help");
        return 2;
    }

    private static int ListDrives()
    {
        var drives = DiskInfoProvider.GetDrives();

        if (drives.Count == 0)
        {
            Console.WriteLine("Диски не найдены.");
            return 0;
        }

        Console.WriteLine("Диски устройства:");
        Console.WriteLine();

        foreach (var drive in drives)
        {
            var bar = BuildBar(drive.UsedFraction, 24);
            Console.WriteLine(
                $"  {drive.Name,-4} {bar}  {drive.UsedFraction * 100,5:0.0}%  " +
                $"{SizeFormatter.Format(drive.UsedSize)} из {SizeFormatter.Format(drive.TotalSize)}");

            if (drive.Label is not null)
            {
                Console.WriteLine($"       {drive.Label} ({drive.DriveTypeName})");
            }
        }

        Console.WriteLine();
        Console.WriteLine("Запуск анализа: spacetree scan <путь> --depth 2 --group type");
        return 0;
    }

    private static int Scan(ParsedArgs parsed)
    {
        var path = parsed.Positional.Skip(1).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(path))
        {
            WriteError("Укажите путь: spacetree scan <путь>");
            return 2;
        }

        path = path.Trim('"');

        var settings = new JsonSettingsService().Load();
        var depth = parsed.HasFlag("deep")
            ? int.MaxValue
            : ParseInt(parsed.Get("depth"), settings.ScanDepth);

        var options = new ScanOptions
        {
            IncludeHidden = parsed.HasFlag("hidden") || parsed.HasFlag("all") || settings.IncludeHidden,
            IncludeSystem = parsed.HasFlag("system") || parsed.HasFlag("all") || settings.IncludeSystem,
            MaxDepth = depth,
            ProgressIntervalMs = 200,
            RecentFileDays = settings.RecentDays,
            RecentFileMinSizeBytes = ScanOptions.RelativeRecentMinSizeBytes(path)
        };

        var sortValue = parsed.Get("sort");
        var groupValue = parsed.Get("group");
        var sortMode = sortValue is null ? settings.SortMode : ParseSort(sortValue);
        var grouping = groupValue is null ? settings.GroupingMode : ParseGrouping(groupValue);
        var showProgress = !parsed.HasFlag("json") &&
                           !parsed.HasFlag("no-progress") &&
                           !Console.IsOutputRedirected;
        var recent = parsed.HasFlag("recent");
        var top = ParseInt(parsed.Get("top"), 40);

        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };

        Console.CancelKeyPress += cancelHandler;

        try
        {
            var scanner = new DiskScanner();
            IProgress<ScanProgress>? progress = showProgress
                ? new Progress<ScanProgress>(value =>
                {
                    var line = $"  {value.FilesScanned} файлов, {value.DirectoriesScanned} папок, " +
                               $"{value.BytesText}  {Shorten(value.CurrentPath, 70)}";
                    WriteProgressLine(line);
                })
                : null;

            var summary = scanner
                .ScanAsync(path, options, progress, cancellation.Token)
                .GetAwaiter()
                .GetResult();

            Console.WriteLine();

            if (summary.WasCancelled)
            {
                WriteWarning("Сканирование отменено. Показаны частичные данные.");
            }

            if (parsed.HasFlag("json"))
            {
                PrintJson(summary);
            }
            else
            {
                PrintSummary(summary, options);
                PrintTree(summary.Root, sortMode, grouping, top);

                if (recent)
                {
                    PrintRecentFiles(summary);
                }
            }

            if (parsed.TryGet("save", out var savePath) && !string.IsNullOrWhiteSpace(savePath))
            {
                SaveState(summary.Root, savePath, sortMode, grouping, options.MaxDepth);
                Console.WriteLine($"Состояние сохранено: {Path.GetFullPath(savePath)}");
            }

            return summary.WasCancelled ? 130 : 0;
        }
        catch (OperationCanceledException)
        {
            WriteWarning("Сканирование отменено.");
            return 130;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }

    private static int LoadState(ParsedArgs parsed)
    {
        var path = parsed.Positional.Skip(1).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(path))
        {
            WriteError("Укажите файл состояния: spacetree load <файл.spacetree.json>");
            return 2;
        }

        var store = new JsonStateStore();
        var state = store.Load(path);
        var root = state.Root is null
            ? throw new InvalidDataException("В файле состояния нет дерева.")
            : TreeSnapshot.Restore(state.Root);

        var grouping = parsed.TryGet("group", out var groupValue)
            ? ParseGrouping(groupValue)
            : state.GroupingMode;
        var sortMode = parsed.TryGet("sort", out var sortValue)
            ? ParseSort(sortValue)
            : state.SortMode;
        var top = ParseInt(parsed.Get("top"), 40);

        Console.WriteLine($"Состояние загружено: {Path.GetFullPath(path)}");
        Console.WriteLine($"Сохранено: {state.SavedAt:dd.MM.yyyy HH:mm}");
        Console.WriteLine($"Корень: {state.RootPath}");

        if (parsed.HasFlag("json"))
        {
            Console.WriteLine(JsonSerializer.Serialize(state, JsonOptions));
            return 0;
        }

        PrintTree(root, sortMode, grouping, top);
        return 0;
    }

    private static int Delete(ParsedArgs parsed)
    {
        var path = parsed.Positional.Skip(1).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(path))
        {
            WriteError("Укажите путь: spacetree delete <путь> --yes");
            return 2;
        }

        path = path.Trim('"');
        var permanent = parsed.HasFlag("permanent");
        var mode = permanent ? DeletionMode.Permanent : DeletionMode.RecycleBin;

        FileSystemNode node;
        try
        {
            if (Directory.Exists(path))
            {
                var info = new DirectoryInfo(path);
                node = new DirectoryNode(
                    string.IsNullOrEmpty(info.Name) ? info.FullName : info.Name,
                    info.FullName,
                    0,
                    info.LastWriteTime);
            }
            else if (File.Exists(path))
            {
                var info = new FileInfo(path);
                node = new FileNode(info.Name, info.FullName, info.Length, info.LastWriteTime);
            }
            else
            {
                WriteError($"Объект не найден: {Path.GetFullPath(path)}");
                return 1;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            WriteError($"Некорректный путь: {ex.Message}");
            return 2;
        }

        if (!parsed.HasFlag("yes"))
        {
            WriteWarning($"Будет удалено ({ModeName(mode)}): {node.FullPath}");
            Console.WriteLine("Для подтверждения добавьте флаг --yes.");
            return 3;
        }

        var service = new FileDeletionService();
        var result = service.Delete(node, mode);

        if (result.Success)
        {
            Console.WriteLine($"Удалено ({ModeName(mode)}): {result.Path}");
            return 0;
        }

        WriteError($"Не удалось удалить: {result.Error}");
        return 1;
    }

    private static int Settings(ParsedArgs parsed)
    {
        var service = new JsonSettingsService();
        var settings = service.Load();

        if (parsed.TryGet("set", out var assignments) && !string.IsNullOrWhiteSpace(assignments))
        {
            foreach (var assignment in assignments.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = assignment.Split('=', 2, StringSplitOptions.TrimEntries);
                if (parts.Length != 2)
                {
                    WriteWarning($"Пропущено: {assignment} (ожидается key=value)");
                    continue;
                }

                if (!TryApplySetting(settings, parts[0], parts[1]))
                {
                    WriteWarning($"Неизвестный параметр: {parts[0]}");
                }
            }

            settings.Normalize();
            service.Save();
            Console.WriteLine("Настройки сохранены.");
        }

        Console.WriteLine($"Файл настроек: {service.SettingsPath}");
        Console.WriteLine($"  theme={settings.Theme.ToLowerInvariant()}");
        Console.WriteLine($"  accent={settings.AccentColor.ToLowerInvariant()}");
        Console.WriteLine($"  background={settings.BackgroundStyle.ToLowerInvariant()}");
        Console.WriteLine($"  sort={settings.SortMode}");
        Console.WriteLine($"  group={settings.GroupingMode}");
        Console.WriteLine($"  depth={settings.ScanDepth}");
        Console.WriteLine($"  hidden={settings.IncludeHidden}");
        Console.WriteLine($"  recycle={settings.UseRecycleBin}");
        Console.WriteLine($"  confirm={settings.ConfirmDeletion}");
        Console.WriteLine($"  recent-days={settings.RecentDays}");
        return 0;
    }

    private static bool TryApplySetting(AppSettings settings, string key, string value)
    {
        switch (key.ToLowerInvariant())
        {
            case "sort":
                settings.SortMode = ParseSort(value);
                return true;
            case "group":
                settings.GroupingMode = ParseGrouping(value);
                return true;
            case "depth":
                settings.ScanDepth = ParseInt(value, 2);
                return true;
            case "hidden":
                settings.IncludeHidden = ParseBool(value);
                return true;
            case "recycle":
                settings.UseRecycleBin = ParseBool(value);
                return true;
            case "confirm":
                settings.ConfirmDeletion = ParseBool(value);
                return true;
            case "recent-days":
                settings.RecentDays = ParseInt(value, 30);
                return true;
            default:
                return false;
        }
    }

    private static void SaveState(
        FileSystemNode root,
        string path,
        NodeSortMode sortMode,
        GroupingMode grouping,
        int depth)
    {
        var settingsService = new JsonSettingsService();
        var settings = settingsService.Load();

        var state = new WorkspaceState
        {
            RootPath = root.FullPath,
            Root = TreeSnapshot.Capture(root),
            Settings = settings,
            SortMode = sortMode,
            GroupingMode = grouping,
            ScanDepth = depth,
            ExpandedPaths = [root.FullPath]
        };

        new JsonStateStore().Save(path, state);
    }

    private static void PrintSummary(ScanSummary summary, ScanOptions options)
    {
        var root = summary.Root;
        Console.WriteLine($"Корень: {root.FullPath}");
        Console.WriteLine(
            $"Просканировано: {summary.FileCount:N0} файлов, {summary.DirectoryCount:N0} папок, " +
            $"{SizeFormatter.Format(summary.TotalBytes)} за {summary.ElapsedText}");
        Console.WriteLine($"Глубина хранения дерева: {FormatDepth(options.MaxDepth)}");

        if (summary.Errors.Count > 0)
        {
            WriteWarning($"Ошибок доступа/ввода-вывода: {summary.Errors.Count} (показаны первые 5)");
            foreach (var error in summary.Errors.Take(5))
            {
                Console.WriteLine($"  ! {Shorten(error.Path, 80)} — {error.Message}");
            }
        }

        Console.WriteLine();
    }

    private static void PrintTree(
        FileSystemNode root,
        NodeSortMode sortMode,
        GroupingMode grouping,
        int top)
    {
        Console.WriteLine(TreePrinter.Print(root, new TreePrinterOptions
        {
            SortMode = sortMode,
            GroupingMode = grouping,
            MaxChildren = Math.Max(1, top)
        }));
        Console.WriteLine();
    }

    private static void PrintRecentFiles(ScanSummary summary)
    {
        if (summary.RecentFiles.Count == 0)
        {
            Console.WriteLine("Недавних крупных файлов не найдено (проверьте --recent и настройки).");
            Console.WriteLine();
            return;
        }

        Console.WriteLine($"Недавние крупные файлы ({summary.RecentFiles.Count}):");

        foreach (var file in summary.RecentFiles.Take(30))
        {
            Console.WriteLine(
                $"  {file.LastWriteTime:dd.MM.yyyy HH:mm}  {SizeFormatter.Format(file.Size),10}  {Shorten(file.FullPath, 90)}");
        }

        Console.WriteLine();
    }

    private static void PrintJson(ScanSummary summary)
    {
        var payload = new
        {
            rootPath = summary.RootPath,
            fileCount = summary.FileCount,
            directoryCount = summary.DirectoryCount,
            totalBytes = summary.TotalBytes,
            elapsedMs = (long)summary.Duration.TotalMilliseconds,
            cancelled = summary.WasCancelled,
            errors = summary.Errors,
            tree = TreeSnapshot.Capture(summary.Root),
            recentFiles = summary.RecentFiles.Select(file => new
            {
                file.Name,
                file.FullPath,
                file.Size,
                file.LastWriteTime
            }),
            largestFiles = summary.LargestFiles.Select(file => new
            {
                file.Name,
                file.FullPath,
                file.Size,
                file.LastWriteTime
            })
        };

        Console.WriteLine(JsonSerializer.Serialize(payload, JsonOptions));
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            SpaceTree — визуализатор и анализатор занятого места на дисках.

            ИСПОЛЬЗОВАНИЕ
              spacetree <команда> [параметры]

            КОМАНДЫ
              drives
                  Показать диски, занятое и свободное место.

              scan <путь> [параметры]
                  Просканировать каталог или диск и вывести дерево с размерами.
                  Параметры:
                    --depth <N>        сколько уровней дерева хранить (по умолчанию 2)
                    --deep             сканировать всё дерево (может быть долго)
                    --sort <режим>     size | size-asc | name | date | type
                    --group <режим>    none | date | type | size (виртуальная группировка)
                    --hidden           включить скрытые файлы
                    --system           включить системные файлы
                    --all              скрытые + системные
                    --recent           показать недавние крупные файлы
                    --top <N>          сколько детей показывать (по умолчанию 40)
                    --json             вывести результат в JSON
                    --save <файл>      сохранить состояние в файл
                    --no-progress      без строки прогресса
                  Ctrl+C отменяет сканирование и показывает частичные данные.

              load <файл> [--sort ...] [--group ...] [--top N] [--json]
                  Загрузить ранее сохранённое состояние и показать дерево.

              delete <путь> [--yes] [--permanent]
                  Удалить файл или каталог. По умолчанию — в корзину Windows.
                  Без --yes команда только показывает, что будет удалено.

              settings [--set key=value,...]
                  Показать или изменить пользовательские настройки.
                  Ключи: theme, accent, background, sort, group, depth, hidden,
                         recycle, confirm, recent-days, recent-min-mb.
                  accent: blue (Айвазовский) | green (малахит) | orange (тигр)
                          | red (гвоздика) | arctic (Арктика).
                  Пример: spacetree settings --set theme=dark,accent=green

              help, --help, -h, /?
                  Эта справка.

              version, --version, -v
                  Версия программы.

            ПРИМЕРЫ
              spacetree drives
              spacetree scan "C:\Users" --depth 2 --sort size --group type --recent
              spacetree scan "C:\Downloads" --depth 1 --group date --recent
              spacetree scan "D:\Projects" --deep --top 100 --save projects.spacetree.json
              spacetree load projects.spacetree.json --group type
              spacetree delete "C:\Temp\old.log" --yes

            ГРАФИЧЕСКИЙ ИНТЕРФЕЙС
              Запустите SpaceTree.exe.
            """);
    }

    private static NodeSortMode ParseSort(string? value) => value?.ToLowerInvariant() switch
    {
        "size-asc" or "sizeasc" or "asc" => NodeSortMode.SizeAscending,
        "name" or "name-asc" => NodeSortMode.NameAscending,
        "name-desc" => NodeSortMode.NameDescending,
        "date" or "date-desc" or "new" => NodeSortMode.DateNewest,
        "date-asc" or "old" => NodeSortMode.DateOldest,
        "type" => NodeSortMode.Type,
        _ => NodeSortMode.SizeDescending
    };

    private static GroupingMode ParseGrouping(string? value) => value?.ToLowerInvariant() switch
    {
        "date" => GroupingMode.ByDate,
        "type" => GroupingMode.ByType,
        "size" => GroupingMode.BySize,
        _ => GroupingMode.None
    };

    private static int ParseInt(string? value, int fallback) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;

    private static double ParseDouble(string? value, double fallback) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;

    private static bool ParseBool(string? value) =>
        value is not null &&
        (value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("1", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("on", StringComparison.OrdinalIgnoreCase));

    private static string FormatDepth(int depth) =>
        depth == int.MaxValue ? "полное дерево" : $"{depth} уровня(ей)";

    private static string ModeName(DeletionMode mode) =>
        mode == DeletionMode.RecycleBin ? "корзина" : "безвозвратно";

    private static string BuildBar(double fraction, int width)
    {
        fraction = Math.Clamp(fraction, 0d, 1d);
        var filled = (int)Math.Round(fraction * width);
        return "[" + new string('█', filled) + new string('░', Math.Max(0, width - filled)) + "]";
    }

    private static string Shorten(string value, int maxLength) =>
        value.Length <= maxLength ? value : "…" + value[^Math.Max(0, maxLength - 1)..];

    private static void WriteProgressLine(string line)
    {
        try
        {
            var width = Math.Max(20, Console.WindowWidth - 1);
            if (line.Length > width)
            {
                line = line[..width];
            }

            Console.Write('\r');
            Console.Write(line.PadRight(width));
        }
        catch (IOException)
        {
            // Консоль может быть перенаправлена.
        }
    }

    private static void WriteError(string message)
    {
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.Red;
        Console.Error.WriteLine(message);
        Console.ForegroundColor = previous;
    }

    private static void WriteWarning(string message)
    {
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(message);
        Console.ForegroundColor = previous;
    }
}
