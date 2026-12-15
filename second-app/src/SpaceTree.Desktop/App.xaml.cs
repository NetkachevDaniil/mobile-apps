using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SpaceTree.Core.Settings;
using SpaceTree.Desktop.Services;
using SpaceTree.Desktop.ViewModels;

namespace SpaceTree.Desktop;

public partial class App : Application
{
    private MainViewModel? _viewModel;
    private MainWindow? _mainWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var arguments = DesktopArguments.Parse(e.Args);
        var settingsService = new JsonSettingsService();
        var settings = settingsService.Load();
        ThemeManager.Apply(settings);

        if (arguments.Smoke)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            await RunSmokeAsync(arguments, settingsService);
            return;
        }

        _viewModel = new MainViewModel(settingsService);
        _viewModel.Initialize();

        _mainWindow = new MainWindow(_viewModel);
        MainWindow = _mainWindow;
        _mainWindow.Icon = AppIconFactory.Create();
        _mainWindow.Show();

        if (!string.IsNullOrWhiteSpace(arguments.LoadStatePath))
        {
            await _viewModel.LoadStateFileAsync(arguments.LoadStatePath);
        }
        else if (!string.IsNullOrWhiteSpace(arguments.Path))
        {
            _viewModel.ScanPath = arguments.Path;
            await _viewModel.ScanAsync(arguments.Path, arguments.Depth);
        }
    }

    private async Task RunSmokeAsync(DesktopArguments arguments, ISettingsService settingsService)
    {
        var logPath = Path.Combine(Path.GetTempPath(), "spacetree-smoke.log");
        var path = string.IsNullOrWhiteSpace(arguments.Path)
            ? Environment.CurrentDirectory
            : arguments.Path;

        byte[]? settingsBackup = null;
        if (File.Exists(settingsService.SettingsPath))
        {
            try
            {
                settingsBackup = File.ReadAllBytes(settingsService.SettingsPath);
            }
            catch (IOException)
            {
            }
        }

        var exitCode = 1;

        try
        {
            _viewModel = new MainViewModel(settingsService);
            _viewModel.Initialize();

            var success = await _viewModel.ScanAsync(path, arguments.Depth);

            var window = new MainWindow(_viewModel)
            {
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                Top = -20000,
                Width = 1100,
                Height = 720,
                Opacity = 0
            };

            window.Show();
            window.UpdateLayout();

            window.Opacity = 1;
            window.UpdateLayout();
            var screenshot = new RenderTargetBitmap(
                (int)Math.Max(1, window.ActualWidth),
                (int)Math.Max(1, window.ActualHeight),
                96,
                96,
                PixelFormats.Pbgra32);
            screenshot.Render(window);
            window.Opacity = 0;
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(screenshot));
            using (var stream = File.Create(Path.Combine(Path.GetTempPath(), "spacetree-smoke.png")))
            {
                encoder.Save(stream);
            }

            ShowOffscreen(new SettingsWindow(_viewModel.Settings));

            var log = new StringBuilder()
                .AppendLine("SpaceTree desktop smoke test")
                .AppendLine($"Path: {path}")
                .AppendLine($"Depth: {arguments.Depth}")
                .AppendLine($"Success: {success}")
                .AppendLine($"Status: {_viewModel.StatusText}")
                .AppendLine($"Stats: {_viewModel.StatsText}")
                .AppendLine($"Drives: {_viewModel.Drives.Count}")
                .AppendLine($"Recent files: {_viewModel.RecentFiles.Count}")
                .ToString();

            File.WriteAllText(logPath, log);
            exitCode = success ? 0 : 1;
        }
        catch (Exception ex)
        {
            try
            {
                File.WriteAllText(logPath, $"SpaceTree desktop smoke test failed:{Environment.NewLine}{ex}");
            }
            catch (IOException)
            {
            }
        }
        finally
        {
            try
            {
                if (settingsBackup is null)
                {
                    if (File.Exists(settingsService.SettingsPath))
                    {
                        File.Delete(settingsService.SettingsPath);
                    }
                }
                else
                {
                    File.WriteAllBytes(settingsService.SettingsPath, settingsBackup);
                }
            }
            catch (IOException)
            {
            }

            _viewModel?.Dispose();
            Shutdown(exitCode);
        }
    }

    private static void ShowOffscreen(Window window)
    {
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -20000;
        window.Top = -20000;
        window.Opacity = 0;
        window.Show();
        window.UpdateLayout();
        window.Close();
    }
}

/// <summary>Аргументы запуска графического приложения.</summary>
internal sealed class DesktopArguments
{
    public string? Path { get; private set; }

    public string? LoadStatePath { get; private set; }

    public int Depth { get; private set; } = 2;

    public bool Smoke { get; private set; }

    public static DesktopArguments Parse(string[] args)
    {
        var result = new DesktopArguments();

        for (var index = 0; index < args.Length; index++)
        {
            var token = args[index];

            switch (token.ToLowerInvariant())
            {
                case "--smoke":
                    result.Smoke = true;
                    break;
                case "--path":
                    if (index + 1 < args.Length)
                    {
                        result.Path = args[++index];
                    }

                    break;
                case "--load":
                    if (index + 1 < args.Length)
                    {
                        result.LoadStatePath = args[++index];
                    }

                    break;
                case "--depth":
                    if (index + 1 < args.Length && int.TryParse(args[++index], out var depth))
                    {
                        result.Depth = Math.Clamp(depth, 1, 32);
                    }

                    break;
                default:
                    if (!token.StartsWith("-", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(result.Path))
                    {
                        result.Path = token;
                    }

                    break;
            }
        }

        return result;
    }
}
