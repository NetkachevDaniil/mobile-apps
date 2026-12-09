using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace TileMap.Core.Geo;

/// <summary>
/// Определяет примерное местоположение по IP-адресу. Это запасной путь:
/// сеть знает, из какого города пришёл запрос, и этого достаточно, чтобы
/// показать пользователю его край карты. Точность — город, зато не нужны
/// разрешения Windows и служба геолокации.
/// </summary>
public sealed class IpLocationService : IDisposable
{
    private const string UserAgent = "TileMap/2 (+https://github.com/NetkachevDaniil/mobile-apps)";

    /// <summary>
    /// Сервисы по порядку надёжности. Один и тот же адрес отвечает по-разному,
    /// поэтому спрашиваем несколько: первый внятный ответ и берём.
    /// Все адреса — HTTPS: открытый HTTP по дороге подменяется.
    /// </summary>
    private static readonly (string Url, Func<JsonElement, GeoPoint?> Read)[] Providers =
    [
        ("https://get.geojs.io/v1/ip/geo.json", ReadGeoJs),
        ("https://ipwho.is/", ReadIpWhoIs),
        ("https://ipapi.co/json/", ReadIpApiCo),
    ];

    private readonly HttpClient _http;
    private readonly bool _ownsClient;

    /// <summary>Готовит сервис; свой <see cref="HttpClient"/> удобен в тестах.</summary>
    public IpLocationService(HttpClient? http = null)
    {
        _ownsClient = http is null;
        _http = http ?? CreateClient();
    }

    /// <summary>Адреса сервисов: по ним видно, что запрос идёт по HTTPS.</summary>
    public static IReadOnlyList<string> ProviderUrls => [.. Providers.Select(provider => provider.Url)];

    /// <summary>
    /// Спрашивает координаты у сервисов по очереди. Возвращает <c>null</c>,
    /// если сети нет, все сервисы молчат или ответ не разобрался:
    /// это не ошибка приложения.
    /// </summary>
    public async Task<GeoPoint?> TryLocateAsync(CancellationToken cancellationToken = default)
    {
        foreach ((string url, Func<JsonElement, GeoPoint?> read) in Providers)
        {
            GeoPoint? point = await TryQueryAsync(url, read, cancellationToken).ConfigureAwait(false);
            if (point is not null)
            {
                return point;
            }
        }

        return null;
    }

    private async Task<GeoPoint?> TryQueryAsync(
        string url,
        Func<JsonElement, GeoPoint?> read,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _http
                .GetAsync(url, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument document = JsonDocument.Parse(json);
            return read(document.RootElement);
        }
        catch (Exception)
        {
            // Нет сети или сервис молчит — пробуем следующий.
            return null;
        }
    }

    /// <summary>Разбирает ответ любого из сервисов: удобно проверять без сети.</summary>
    /// <param name="json">Тело ответа сервиса.</param>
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

            Func<JsonElement, GeoPoint?>[] readers = [ReadGeoJs, ReadIpWhoIs, ReadIpApiCo, ReadIpApi];
            foreach (Func<JsonElement, GeoPoint?> read in readers)
            {
                if (read(root) is { } point)
                {
                    return point;
                }
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // geojs.io: координаты приходят строками.
    private static GeoPoint? ReadGeoJs(JsonElement root) =>
        FromStrings(root, "latitude", "longitude");

    // ipwho.is: числа и флажок успеха.
    private static GeoPoint? ReadIpWhoIs(JsonElement root)
    {
        if (root.TryGetProperty("success", out JsonElement success) &&
            success.ValueKind == JsonValueKind.False)
        {
            return null;
        }

        return FromNumbers(root, "latitude", "longitude");
    }

    // ipapi.co: числа в корне; при ошибке приходит поле error.
    private static GeoPoint? ReadIpApiCo(JsonElement root)
    {
        if (root.TryGetProperty("error", out _))
        {
            return null;
        }

        return FromNumbers(root, "latitude", "longitude");
    }

    // ip-api.com: status = success и поля lat/lon.
    private static GeoPoint? ReadIpApi(JsonElement root)
    {
        if (!root.TryGetProperty("status", out JsonElement status) ||
            !string.Equals(status.GetString(), "success", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return FromNumbers(root, "lat", "lon");
    }

    private static GeoPoint? FromNumbers(JsonElement root, string latitudeName, string longitudeName)
    {
        if (!root.TryGetProperty(latitudeName, out JsonElement latitude) ||
            !root.TryGetProperty(longitudeName, out JsonElement longitude) ||
            latitude.ValueKind != JsonValueKind.Number ||
            longitude.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        GeoPoint point = new(latitude.GetDouble(), longitude.GetDouble());
        return point.IsValid ? point : null;
    }

    private static GeoPoint? FromStrings(JsonElement root, string latitudeName, string longitudeName)
    {
        if (!root.TryGetProperty(latitudeName, out JsonElement latitude) ||
            !root.TryGetProperty(longitudeName, out JsonElement longitude))
        {
            return null;
        }

        if (!double.TryParse(latitude.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) ||
            !double.TryParse(longitude.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double lon))
        {
            return null;
        }

        GeoPoint point = new(lat, lon);
        return point.IsValid ? point : null;
    }

    private static HttpClient CreateClient()
    {
        HttpClient client = new() { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return client;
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
