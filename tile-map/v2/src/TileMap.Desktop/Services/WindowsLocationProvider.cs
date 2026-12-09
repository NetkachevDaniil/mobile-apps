using TileMap.Core.Geo;
using Windows.Devices.Geolocation;

namespace TileMap.Desktop.Services;

/// <summary>
/// Служба геолокации Windows: положение считается по Wi-Fi и сотовым вышкам,
/// поэтому попадает в дом, а не в город. Работает, только если в параметрах
/// Windows разрешён доступ к расположению для классических приложений.
/// </summary>
public static class WindowsLocationProvider
{
    /// <summary>Сколько ждём ответа службы: она может думать долго.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(12);

    /// <summary>
    /// Спрашивает координаты у Windows. <c>null</c> — служба выключена,
    /// доступ запрещён или ответа не было: это не ошибка приложения.
    /// </summary>
    public static async Task<GeoPoint?> TryFindAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            Geolocator locator = new() { DesiredAccuracy = PositionAccuracy.High };

            Geoposition position = await locator
                .GetGeopositionAsync(Timeout, Timeout)
                .AsTask(cancellationToken)
                .ConfigureAwait(false);

            BasicGeoposition coordinate = position.Coordinate.Point.Position;
            GeoPoint point = new(coordinate.Latitude, coordinate.Longitude);
            return point.IsValid ? point : null;
        }
        catch (Exception)
        {
            // Нет разрешения, нет службы, нет датчиков — переходим к поиску по IP.
            return null;
        }
    }
}
