using System.Text;
using TileMap.Cli.Commands;
using TileMap.Cli.Infrastructure;
using TileMap.Core.Storage;

Console.OutputEncoding = Encoding.UTF8;

IConsoleCommand[] commands =
[
    new SourcesCommand(),
    new TileCommand(),
    new PrefetchCommand(),
    new StateCommand(),
    new SelfTestCommand(),
];

if (args.Length == 0 || args[0] is "--help" or "-h" or "help")
{
    PrintHelp(commands);
    return 0;
}

IConsoleCommand? command = commands.FirstOrDefault(item => item.Name == args[0]);
if (command is null)
{
    Console.WriteLine($"Неизвестная команда «{args[0]}».");
    Console.WriteLine();
    PrintHelp(commands);
    return 2;
}

try
{
    return await command.RunAsync(Arguments.Parse(args.Skip(1)), CancellationToken.None);
}
catch (CommandLineException exception)
{
    Console.WriteLine($"Ошибка в параметрах: {exception.Message}");
    return 2;
}
catch (Exception exception)
{
    Console.WriteLine($"Не получилось: {exception.Message}");
    return 1;
}

/// <summary>Печатает справку по всем командам.</summary>
static void PrintHelp(IConsoleCommand[] commands)
{
    AppPaths paths = AppPaths.Default();

    Console.WriteLine("TileMap — карта из тайлов с локальным кешем");
    Console.WriteLine();
    Console.WriteLine("Использование: tilemap <команда> [параметры]");
    Console.WriteLine();
    Console.WriteLine("Команды:");

    foreach (IConsoleCommand command in commands)
    {
        Console.WriteLine($"  {command.Name,-10}{command.Description}");
        Console.WriteLine($"  {"",-10}{command.Usage}");
    }

    Console.WriteLine();
    Console.WriteLine("Данные приложения:");
    Console.WriteLine($"  настройки: {paths.SettingsFile}");
    Console.WriteLine($"  кеш:       {paths.CacheFolder}");
    Console.WriteLine($"  карты:     {paths.MapsFolder}");
    Console.WriteLine();
    Console.WriteLine("Ключи карт задаются в приложении (настройки) или в файле settings.json.");
}
