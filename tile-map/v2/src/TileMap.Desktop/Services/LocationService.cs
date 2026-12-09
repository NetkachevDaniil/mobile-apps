using TileMap.Core.Geo;

namespace TileMap.Desktop.Services;

/// <summary>
/// Ищет, где находится пользователь. Сначала служба геолокации Windows:
/// она считает положение по Wi-Fi и попадает в дом. Если доступ закрыт,
/// остаётся поиск по IP — он знает только город.
/// </summary>
public sealed class LocationService : IDisposable
{
    private readonly IpLocationService _ip = new();

    /// <summary>Координата и её точность; <c>null</c> — не нашлось ничего.</summary>
    public async Task<LocationFix?> FindAsync(CancellationToken cancellationToken = default)
    {
        if (await WindowsLocationProvider.TryFindAsync(cancellationToken).ConfigureAwait(false) is { } exact)
        {
            return new LocationFix(exact, IsExact: true);
        }

        if (await _ip.TryLocateAsync(cancellationToken).ConfigureAwait(false) is { } approximate)
        {
            return new LocationFix(approximate, IsExact: false);
        }

        return null;
    }

    /// <inheritdoc />
    public void Dispose() => _ip.Dispose();
}
