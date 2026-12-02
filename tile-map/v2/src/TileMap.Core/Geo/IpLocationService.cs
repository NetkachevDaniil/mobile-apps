using System.Net.Http;
using System.Text.Json;

namespace TileMap.Core.Geo;

/// <summary>
/// Определяет примерное местоположение по IP-адресу: сеть уже знает,
/// из какого города пришёл запрос, и этого достаточно, чтобы показать
/// пользователю его край карты. Точность — город, зато не нужны
/// разрешения Windows и служба геолокации.
/// </summary>
public sealed class IpLocationService : IDisposable
{
    private const string Endpoint = "http://ip-api.com/json/?fields=status,lat,lon,city&lang=ru";

    private readonly HttpClient _http;
    private readonly bool _ownsClient;

    /// <summary>Готовит сервис; свой <see cref="HttpClient"/> удобен в тестах.</summary>
    public IpLocationService(HttpClient? http = null)
    {
        _ownsClient = http is null;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
    }

    /// <summary>
    /// Спрашивает координаты у сервиса. Возвращает <c>null</c>, если сети нет,
    /// сервис не ответил или ответ не разобрался: это не ошибка приложения.
    /// </summary>
    public async Task<GeoPoint?> TryLocateAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await _http
                .GetAsync(Endpoint, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return Parse(json);
        }
        catch (Exception)
        {
            // Нет сети или сервис молчит — просто не показываем местоположение.
            return null;
        }
    }

    /// <summary>Разбирает ответ сервиса. Вынесено отдельно, чтобы проверять без сети.</summary>
    public static GeoPoint? Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;

            if (!root.TryGetProperty("status", out JsonElement status) ||
                !string.Equals(status.GetString(), "success", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (!root.TryGetProperty("lat", out JsonElement lat) ||
                !root.TryGetProperty("lon", out JsonElement lon))
            {
                return null;
            }

            GeoPoint point = new(lat.GetDouble(), lon.GetDouble());
            return point.IsValid ? point : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_ownsClient)
        {
            _http.Dispose();
        }
    }
}
