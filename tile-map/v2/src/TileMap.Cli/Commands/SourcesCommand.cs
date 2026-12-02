using TileMap.Cli.Infrastructure;
using TileMap.Core.Settings;
using TileMap.Core.Storage;
using TileMap.Core.Tiles;

namespace TileMap.Cli.Commands;

/// <summary>Показывает список карт из настроек и состояние ключей.</summary>
public sealed class SourcesCommand : IConsoleCommand
{
    /// <inheritdoc />
    public string Name => "sources";

    /// <inheritdoc />
    public string Description => "список карт, их уровни и наличие ключа";

    /// <inheritdoc />
    public string Usage => "tilemap sources";

    /// <inheritdoc />
    public async Task<int> RunAsync(Arguments arguments, CancellationToken cancellationToken)
    {
        AppPaths paths = AppPaths.Default();
        AppSettings settings;
        try
        {
            settings = await SettingsStore.LoadAsync(paths.SettingsFile, cancellationToken);
        }
        catch (InvalidDataException exception)
        {
            Console.WriteLine(exception.Message);
            Console.WriteLine("Взят список по умолчанию.");
            settings = new AppSettings();
        }

        Console.WriteLine($"Настройки: {paths.SettingsFile}");
        Console.WriteLine();
        Console.WriteLine($"{"код",-8}{"название",-22}{"уровни",-10}{"ключ",-10}адрес");
        Console.WriteLine(new string('-', 110));

        foreach (TileSource source in settings.Sources)
        {
            string key = source.NeedsKey ? (source.IsConfigured ? "есть" : "нет") : "не нужен";
            string levels = $"{source.MinZoom}..{source.MaxZoom}";
            Console.WriteLine($"{source.Id,-8}{source.Name,-22}{levels,-10}{key,-10}{Trim(source.UrlTemplate, 60)}");
        }

        Console.WriteLine();
        Console.WriteLine($"Активная карта: {settings.SourceId}");
        return 0;
    }

    private static string Trim(string text, int limit) =>
        text.Length <= limit ? text : text[..limit] + "…";
}
