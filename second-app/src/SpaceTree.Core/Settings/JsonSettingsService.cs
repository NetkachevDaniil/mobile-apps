using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceTree.Core.Settings;

public interface ISettingsService
{
    AppSettings Settings { get; }
    string SettingsPath { get; }
    event EventHandler<AppSettings>? Changed;
    AppSettings Load();
    void Save();
    void Replace(AppSettings settings);
    void NotifyChanged();
}

/// <summary>Хранение настроек в JSON-файле (%APPDATA%\SpaceTree\settings.json по умолчанию).</summary>
public sealed class JsonSettingsService : ISettingsService
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private AppSettings _settings = new();

    public JsonSettingsService(string? settingsPath = null)
    {
        SettingsPath = settingsPath ?? GetDefaultSettingsPath();
    }

    public AppSettings Settings => _settings;

    public string SettingsPath { get; }

    public event EventHandler<AppSettings>? Changed;

    public static string GetDefaultSettingsPath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SpaceTree",
            "settings.json");

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions);
                _settings = loaded ?? new AppSettings();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _settings = new AppSettings();
        }

        _settings.Normalize();
        return _settings;
    }

    public void Save()
    {
        var directory = Path.GetDirectoryName(SettingsPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(_settings, _jsonOptions);
        File.WriteAllText(SettingsPath, json);
    }

    public void NotifyChanged() => Changed?.Invoke(this, _settings);

    public void Replace(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings.Clone();
        _settings.Normalize();
        Changed?.Invoke(this, _settings);
    }
}
