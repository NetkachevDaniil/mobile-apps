using System.Windows;
using System.Windows.Media.Imaging;
using TileMap.Core.Geo;
using TileMap.Core.Tiles;

namespace TileMap.Desktop.Services;

/// <summary>
/// Готовые картинки тайлов в памяти. Декодирование идёт в фоновом потоке,
/// а хранится не больше заданного числа тайлов: приложение не растёт в памяти
/// при долгом перетаскивании карты.
/// </summary>
public sealed class TileImageCache
{
    /// <summary>Сколько тайлов держим в памяти: 160 × 256 КБ ≈ 40 МБ.</summary>
    private const int Limit = 160;

    private readonly Dictionary<TileIndex, BitmapSource> _images = [];
    private readonly LinkedList<TileIndex> _order = new();
    private readonly HashSet<TileIndex> _loading = [];
    private int _generation;

    /// <summary>Очередной тайл готов: карту пора перерисовать.</summary>
    public event EventHandler? Ready;

    /// <summary>Сколько картинок сейчас в памяти.</summary>
    public int Count => _images.Count;

    /// <summary>Возвращает готовую картинку или <c>null</c>.</summary>
    public BitmapSource? TryGet(TileIndex tile) => _images.GetValueOrDefault(tile);

    /// <summary>Забывает все картинки: нужно при смене карты или темы.</summary>
    public void Clear()
    {
        _generation++;
        _images.Clear();
        _order.Clear();
        _loading.Clear();
    }

    /// <summary>Просит загрузить тайл, если его ещё нет.</summary>
    public void Request(TileStore store, TileIndex tile, string language)
    {
        if (_images.ContainsKey(tile) || !_loading.Add(tile))
        {
            return;
        }

        int generation = _generation;
        _ = LoadAsync(store, tile, language, generation);
    }

    private async Task LoadAsync(TileStore store, TileIndex tile, string language, int generation)
    {
        try
        {
            TileLoadResult? result = await store.TryGetTileAsync(tile, language).ConfigureAwait(false);
            if (result is null)
            {
                return;
            }

            BitmapSource? bitmap = await Task.Run(() => Decode(result.Bytes)).ConfigureAwait(false);
            if (bitmap is null)
            {
                return;
            }

            Application? application = Application.Current;
            if (application is null)
            {
                return;
            }

            await application.Dispatcher.InvokeAsync(() =>
            {
                if (generation != _generation)
                {
                    // Карта сменилась, пока тайл качался: такой результат уже не нужен.
                    return;
                }

                Remember(tile, bitmap);
                Ready?.Invoke(this, EventArgs.Empty);
            });
        }
        catch (Exception)
        {
            // Один тайл не должен ломать карту: просто не будет картинки.
        }
        finally
        {
            _loading.Remove(tile);
        }
    }

    private static BitmapSource? Decode(byte[] bytes)
    {
        try
        {
            using MemoryStream stream = new(bytes);
            BitmapImage image = new();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            // Битый файл в кеше — не повод падать.
            return null;
        }
    }

    private void Remember(TileIndex tile, BitmapSource bitmap)
    {
        if (_images.ContainsKey(tile))
        {
            return;
        }

        _images[tile] = bitmap;
        _order.AddLast(tile);

        while (_images.Count > Limit && _order.First is { } oldest)
        {
            _order.RemoveFirst();
            _images.Remove(oldest.Value);
        }
    }
}
