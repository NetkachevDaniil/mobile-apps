using System.Windows;
using Microsoft.Win32;
using TileMap.Core.Geo;
using TileMap.Core.Maps;
using TileMap.Core.Media;
using TileMap.Core.Tiles;
using TileMap.Desktop.Localization;

namespace TileMap.Desktop;

/// <summary>
/// Файлы и загрузка: сохранение карты, импорт фотографий с GPS,
/// предварительная загрузка видимой области в кеш.
/// </summary>
public partial class MainWindow
{
    /// <summary>Сохраняет карту в текущий файл или спрашивает новый путь.</summary>
    private async Task SaveMapAsync(bool askPath)
    {
        string? path = Session.Workspace.CurrentMapFile;

        if (askPath || string.IsNullOrEmpty(path))
        {
            SaveFileDialog dialog = new()
            {
                Title = Loc.T("dialog.saveTitle"),
                Filter = Loc.T("dialog.filter"),
                FileName = "map.tilemap.json",
                InitialDirectory = _paths.MapsFolder,
            };

            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            path = dialog.FileName;
        }

        try
        {
            await Session.Workspace.SaveMapAsync(path);
            ShowToast(Loc.T("status.saved"));
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, Loc.T("dialog.saveTitle"));
        }
    }

    /// <summary>Открывает сохранённую карту.</summary>
    private async Task OpenMapAsync()
    {
        OpenFileDialog dialog = new()
        {
            Title = Loc.T("dialog.openTitle"),
            Filter = Loc.T("dialog.filter"),
            InitialDirectory = _paths.MapsFolder,
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            await Session.Workspace.LoadMapAsync(dialog.FileName);
            Session.Tiles.Clear();
            ApplyChrome();
            UpdateView();
            UpdateState();
            Map.Refresh();
            ShowToast(Loc.T("status.loaded"));
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            MessageBox.Show(exception.Message, Loc.T("dialog.openTitle"));
        }
    }

    /// <summary>Добавляет фотографии: координаты берутся из EXIF.</summary>
    private async Task ImportPhotosAsync()
    {
        OpenFileDialog dialog = new()
        {
            Title = Loc.T("dialog.photoTitle"),
            Filter = Loc.T("dialog.photoFilter"),
            Multiselect = true,
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        int added = 0;
        GeoPoint? first = null;

        await Task.Run(() =>
        {
            foreach (string file in dialog.FileNames)
            {
                if (!ExifGpsReader.TryReadFile(file, out GeoPoint location))
                {
                    continue;
                }

                MapPhoto photo = new()
                {
                    Name = Path.GetFileNameWithoutExtension(file),
                    ImagePath = file,
                    Location = location,
                };

                // Документ меняется в потоке интерфейса.
                Dispatcher.Invoke(() => Session.Document.Add(photo));
                first ??= location;
                added++;
            }
        });

        if (added == 0)
        {
            ShowToast(Loc.T("status.noGps"));
            return;
        }

        if (first is { } point)
        {
            Session.Camera.SetView(point, Math.Max(Session.Camera.Zoom, 14));
        }

        Map.Refresh();
        UpdateView();
        ShowToast(Loc.T("status.photosAdded", added));
    }

    // ================= Загрузка области в кеш =================

    /// <summary>Запускает загрузку видимой области; повторное нажатие останавливает.</summary>
    private void StartAreaDownload()
    {
        if (_areaCancel is not null)
        {
            _areaCancel.Cancel();
            _areaCancel = null;
            _areaButton.Content = Loc.T("settings.loadArea");
            return;
        }

        _areaCancel = new CancellationTokenSource();
        _areaButton.Content = Loc.T("settings.stopArea");
        _ = RunAreaDownloadAsync(_areaCancel);
    }

    private async Task RunAreaDownloadAsync(CancellationTokenSource source)
    {
        GeoBounds area = Session.Camera.VisibleBounds();
        PrefetchService service = new(Session.Workspace.Store);

        // Служба работает в фоновом потоке (внутри у неё ConfigureAwait(false)),
        // а трогать элементы окна можно только в потоке интерфейса.
        service.Progress += (_, progress) => Dispatcher.BeginInvoke(() => ShowAreaProgress(progress));

        string status;
        try
        {
            int downloaded = await service.DownloadAsync(
                area,
                _settings.PrefetchMinZoom,
                _settings.PrefetchMaxZoom,
                _settings.Language,
                source.Token);

            status = Loc.T("status.areaDone", downloaded);
        }
        catch (OperationCanceledException)
        {
            status = Loc.T("status.areaStopped");
        }
        catch (Exception exception)
        {
            status = exception.Message;
        }

        await Dispatcher.InvokeAsync(() =>
        {
            // Загрузку могли остановить и запустить заново — трогаем только свой запуск.
            if (ReferenceEquals(_areaCancel, source))
            {
                _areaCancel = null;

                if (_areaButton is not null)
                {
                    _areaButton.Content = Loc.T("settings.loadArea");
                }

                if (_areaProgressText is not null)
                {
                    _areaProgressText.Text = string.Empty;
                }
            }

            ShowToast(status);
        });

        source.Dispose();
    }

    /// <summary>Показывает, сколько тайлов области уже скачано.</summary>
    private void ShowAreaProgress(PrefetchProgress progress)
    {
        if (_areaProgressText is not null)
        {
            _areaProgressText.Text = $"{progress.Done} / {progress.Total}";
        }
    }
}
