using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceTree.Core.State;

public interface IStateStore
{
    string FileExtension { get; }
    void Save(string path, WorkspaceState state);
    WorkspaceState Load(string path);
}

/// <summary>Сохранение и загрузка состояния приложения в JSON.</summary>
public sealed class JsonStateStore : IStateStore
{
    public const string Extension = ".spacetree.json";

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public string FileExtension => Extension;

    public static string GetDefaultStatePath(string? rootPath = null)
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SpaceTree");

        var name = string.IsNullOrWhiteSpace(rootPath)
            ? "workspace"
            : Sanitize(Path.GetFileName(Path.TrimEndingDirectorySeparator(rootPath)));

        if (string.IsNullOrWhiteSpace(name))
        {
            name = "workspace";
        }

        return Path.Combine(directory, name + Extension);
    }

    public void Save(string path, WorkspaceState state)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(state);

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        state.SavedAt = DateTime.Now;
        state.FormatVersion = WorkspaceState.CurrentFormatVersion;
        var json = JsonSerializer.Serialize(state, _jsonOptions);
        File.WriteAllText(path, json);
    }

    public WorkspaceState Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Файл состояния не найден: {path}", path);
        }

        var json = File.ReadAllText(path);
        var state = JsonSerializer.Deserialize<WorkspaceState>(json, _jsonOptions)
                    ?? throw new InvalidDataException("Файл состояния пуст или повреждён.");

        if (state.FormatVersion > WorkspaceState.CurrentFormatVersion)
        {
            throw new InvalidDataException(
                $"Файл состояния создан более новой версией программы (формат {state.FormatVersion}).");
        }

        state.Settings.Normalize();
        return state;
    }

    private static string Sanitize(string value)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            value = value.Replace(invalid, '_');
        }

        return value;
    }
}
